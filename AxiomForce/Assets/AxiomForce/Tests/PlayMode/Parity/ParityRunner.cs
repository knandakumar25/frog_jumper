using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>What one run produced, for the test that checks it.</summary>
    public sealed class ParityRunResult
    {
        /// <summary>The folder the four outputs were written to.</summary>
        public string OutDir = "";

        /// <summary>Number of recorded physics samples.</summary>
        public int TraceLines;

        /// <summary>Screenshot ticks that were saved.</summary>
        public List<int> Screenshots = new();

        /// <summary>Problems found; empty means the run is ok.</summary>
        public List<string> Errors = new();
    }

    /// <summary>
    /// Records a Unity twin scene exactly the way the Godot recorder records its scene, so the two folders
    /// can be compared by <c>parity/tools/Compare-ParityRuns.ps1</c>.
    /// </summary>
    /// <remarks>
    /// <para>Output per run, in <c>&lt;out&gt;/&lt;job id&gt;/&lt;width&gt;x&lt;height&gt;/</c>: <c>trace.jsonl</c> (one line per tick, ticks 0 to
    /// frames), <c>events.jsonl</c> (scene, input, ...), <c>frames/NNNNNN.png</c> and <c>meta.json</c>.</para>
    /// <para>Time is stepped by hand: the runner calls the scene's tick exactly once per tick and never depends on
    /// Unity's frame timing, so no tick can be skipped or doubled. Screenshots render the scene camera into an
    /// exact-size <see cref="RenderTexture"/>, so the image size does not depend on the Editor's Game view.</para>
    /// <para>The camera follows Godot's <c>expand</c> stretch: the 1920 x 1080 base is kept as a minimum, so a wider
    /// window shows more width at 1080 px of height, and a taller window shows more height at 1920 px of width.</para>
    /// </remarks>
    public static class ParityRunner
    {
        /// <summary>Godot's base viewport (<c>project.godot</c> display settings).</summary>
        private const float BaseWidth = 1920f, BaseHeight = 1080f;

        /// <summary>Records <paramref name="job"/> at <paramref name="width"/> x <paramref name="height"/> into <paramref name="outRoot"/>.</summary>
        public static ParityRunResult Run(ParityJob job, int width, int height, string outRoot)
        {
            string size = $"{width}x{height}";
            var result = new ParityRunResult { OutDir = Path.Combine(outRoot, job.Id, size) };
            if (Directory.Exists(result.OutDir)) Directory.Delete(result.OutDir, true);
            Directory.CreateDirectory(Path.Combine(result.OutDir, "frames"));

            var traceLines = new List<string>();
            var eventLines = new List<string>();
            var audioState = new Dictionary<AxiomForce.GodotAudioStreamPlayerBase, (bool playing, double pos)>();   // the recorder's _audio_state
            var shots = new HashSet<int>(job.ScreenshotFrames(size));
            int traceLength = job.FramesFor(size) + (job.ExactTicks ? 0 : 1);

            // Seed the global generator before the scene is built, as the Godot recorder does.
            UnityEngine.Random.InitState(job.Seed);
            // A fresh Godot viewport sized like the recorded window, so cameras built with the scene see the right size.
            AxiomForce.GodotViewport.Reset();
            AxiomForce.GodotViewport.PixelSize = new Vector2Int(width, height);
            var scene = ParitySceneRegistry.Create(job.Id);
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default) { antiAliasing = 1 };
            try
            {
                ConfigureCamera(scene.Camera, rt, width, height);
                var steps = new Queue<ParityInputStep>(job.Timeline);

                for (int tick = 0; tick < traceLength; tick++)
                {
                    // 1. Input due on this tick, then the scene's own update.
                    var inputLines = new List<string>();
                    while (steps.Count > 0 && steps.Peek().Frame <= tick)
                    {
                        var s = steps.Dequeue();
                        scene.Input(s.Action, s.Pressed, s.Strength);
                        inputLines.Add($"{{\"type\":\"input\",\"action\":\"{ParityTraceWriter.Escape(s.Action)}\",\"pressed\":{(s.Pressed ? "true" : "false")},\"f\":{tick}}}");
                    }
                    scene.Tick(tick);

                    // 2. Events in Godot's order: what the scene script logged during the tick (scene_event: signals,
                    //    queries), then the recorder's own events, which it writes last in the tick (input, audio and
                    //    the other recorded types, then the scene at tick 0). Particle seeds count as scene-time: the recorder logs
                    //    them from its node_added hook, while the scene code adds the emitter.
                    var drained = scene.DrainEvents();
                    foreach (var e in drained) if (IsSceneTime(e)) eventLines.Add(EventLine(e, tick));
                    eventLines.AddRange(inputLines);
                    foreach (var e in drained) if (!IsSceneTime(e)) eventLines.Add(EventLine(e, tick));
                    RecordAudio(scene.Root.transform, audioState, eventLines, tick);
                    if (tick == 0) eventLines.Add($"{{\"type\":\"scene\",\"scene\":\"{ParityTraceWriter.Escape(job.Scene)}\",\"f\":0}}");

                    // 3. The tick's trace, after all game logic (the Godot recorder runs last).
                    traceLines.Add(ParityTraceWriter.Line(tick, Collect(scene.Root.transform)));

                    // 3b. Godot's idle step (cameras) runs after the recorder's trace and before the frame is drawn.
                    if (scene is IParityPostTrace post) post.AfterTrace(tick);

                    // 4. Screenshot of the finished tick.
                    if (shots.Contains(tick))
                    {
                        SaveFrame(scene.Camera, rt, Path.Combine(result.OutDir, "frames", $"{tick:D6}.png"), scene as IParityOverlay);
                        result.Screenshots.Add(tick);
                    }
                }
            }
            catch (Exception ex)
            {
                result.Errors.Add(ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                scene.Camera.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(scene.Root);
                AxiomForce.GodotViewport.Reset();
            }

            result.TraceLines = traceLines.Count;
            File.WriteAllText(Path.Combine(result.OutDir, "trace.jsonl"), string.Join("\n", traceLines) + "\n");
            File.WriteAllText(Path.Combine(result.OutDir, "events.jsonl"), eventLines.Count > 0 ? string.Join("\n", eventLines) + "\n" : "");
            WriteMeta(job, width, height, traceLength, traceLines.Count, result);
            return result;
        }

        /// <summary>Makes the scene camera orthographic, black, rendering into <paramref name="rt"/> with Godot's <c>expand</c> sizing.</summary>
        public static void ConfigureCamera(Camera cam, RenderTexture rt, int width, int height)
        {
            float aspect = (float)width / height;
            // Visible height in Godot pixels: 1080 when the window is at least as wide as 16:9, else 1920 / aspect.
            float visibleHeight = aspect >= BaseWidth / BaseHeight ? BaseHeight : BaseWidth / aspect;
            cam.orthographic = true;
            cam.orthographicSize = visibleHeight / (2f * AxiomForce.Parity.GodotSpace.PixelsPerUnit);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;   // project.godot default_clear_color (0, 0, 0)
            cam.targetTexture = rt;
            cam.enabled = false;                 // rendered by hand, once per screenshot
        }

        /// <summary>
        /// Renders the camera into the render texture and saves it as a PNG. When the scene has an
        /// <see cref="IParityOverlay"/>, the base pass excludes the overlay and a second camera then draws only the
        /// overlay over the finished base image (after the base camera's post effects), as the production overlay does.
        /// </summary>
        private static void SaveFrame(Camera cam, RenderTexture rt, string path, IParityOverlay overlay = null)
        {
            // Unity draws into a render texture upside down relative to the screen, which flips which pixel wins when an
            // edge passes exactly through a pixel centre (Godot, and Unity on screen, give it to the top and left edges).
            // Rendering with a mirrored projection and flipping the saved image back reproduces the screen's rule.
            cam.ResetProjectionMatrix();
            cam.projectionMatrix = cam.projectionMatrix * Matrix4x4.Scale(new Vector3(1f, -1f, 1f));
            if (overlay == null) cam.Render();
            else
            {
                try
                {
                    overlay.HideOverlay();
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    overlay.RenderOverlay(cam, rt);
                }
                finally
                {
                    overlay.ShowAll();
                }
            }
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            FlipVertically(tex);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            RenderTexture.active = previous;
        }

        /// <summary>Reverses the row order of <paramref name="tex"/> in place.</summary>
        private static void FlipVertically(Texture2D tex)
        {
            Color32[] px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            for (int y = 0; y < h / 2; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 t = px[y * w + x]; px[y * w + x] = px[(h - 1 - y) * w + x]; px[(h - 1 - y) * w + x] = t;
                }
            tex.SetPixels32(px);
        }

        /// <summary>Every <see cref="IParityTrackable"/> under <paramref name="root"/>, depth first in sibling order (Godot's child order), including inactive objects.</summary>
        public static List<ParityTraceNode> Collect(Transform root)
        {
            var nodes = new List<ParityTraceNode>();
            Walk(root, nodes);
            return nodes;
        }

        /// <summary>Recursive helper for <see cref="Collect"/>.</summary>
        private static void Walk(Transform t, List<ParityTraceNode> nodes)
        {
            foreach (var trackable in t.GetComponents<IParityTrackable>())
            {
                var n = new ParityTraceNode();
                trackable.Describe(n);
                nodes.Add(n);
            }
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), nodes);
        }

        /// <summary>One events line: type, fields, tick.</summary>
        /// <summary>Events Godot logs during the scene's own code in a tick (before the recorder's input and audio).</summary>
        private static bool IsSceneTime(ParityEvent e) =>
            e.Type == "signal" || e.Type == "query" || e.Type == "particle_seed" || e.Type == "audio_tick" || e.Type == "audio_finished";

        /// <summary>
        /// The recorder's <c>_record_audio</c>: for every Godot audio player under the root (tree order), an audio_start
        /// when it starts or jumps back more than 0.05 s while playing, and an audio_stop when it stops.
        /// </summary>
        private static void RecordAudio(Transform root, Dictionary<AxiomForce.GodotAudioStreamPlayerBase, (bool playing, double pos)> state, List<string> lines, int tick)
        {
            var seen = new HashSet<AxiomForce.GodotAudioStreamPlayerBase>();
            foreach (var p in root.GetComponentsInChildren<AxiomForce.GodotAudioStreamPlayerBase>(true))
            {
                var id = p;
                seen.Add(id);
                bool playing = p.Playing;
                double pos = playing ? p.GetPlaybackPosition() : 0.0;
                (bool playing, double pos) prev = state.TryGetValue(id, out var s) ? s : (false, 0.0);
                bool restarted = playing && prev.playing && pos + 0.05 < prev.pos;
                string path = AudioPath(root, p.transform);
                if ((playing && !prev.playing) || restarted)
                {
                    var e = new ParityEvent { Type = "audio_start" };
                    e.Fields["path"] = path;
                    e.Fields["clip"] = p.Stream?.ResourcePath ?? "";
                    e.Fields["bus"] = p.Bus;
                    e.Fields["db"] = (float)Snapped(p.VolumeDb, 0.01);
                    e.Fields["pitch"] = (float)Snapped(p.PitchScale, 0.0001);
                    lines.Add(EventLine(e, tick));
                }
                else if (!playing && prev.playing)
                {
                    var e = new ParityEvent { Type = "audio_stop" };
                    e.Fields["path"] = path;
                    lines.Add(EventLine(e, tick));
                }
                state[id] = (playing, pos);
            }
            foreach (var id in state.Keys.Where(k => !seen.Contains(k)).ToList()) state.Remove(id);
        }

        /// <summary>Godot's <c>snappedf</c>: <c>floor(v / step + 0.5) * step</c>.</summary>
        private static double Snapped(double v, double step) => Math.Floor(v / step + 0.5) * step;

        /// <summary>The player's path from the Godot root: the scene root's name, then each node below it.</summary>
        private static string AudioPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var c = t; c != null; c = c.parent)
            {
                parts.Add(c.name);
                if (c == root || c.GetComponent<UISoundManager>() != null) break;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string EventLine(ParityEvent e, int tick)
        {
            var sb = new StringBuilder("{\"type\":\"").Append(ParityTraceWriter.Escape(e.Type)).Append('"');
            foreach (var kv in e.Fields)
            {
                sb.Append(",\"").Append(kv.Key).Append("\":");
                switch (kv.Value)
                {
                    case bool b: sb.Append(b ? "true" : "false"); break;
                    case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                    case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)); break;
                    default: sb.Append('"').Append(ParityTraceWriter.Escape(Convert.ToString(kv.Value, CultureInfo.InvariantCulture) ?? "")).Append('"'); break;
                }
            }
            return sb.Append(",\"f\":").Append(e.Frame ?? tick).Append('}').ToString();
        }

        /// <summary>Writes <c>meta.json</c>: what ran, how, and whether anything went wrong.</summary>
        private static void WriteMeta(ParityJob job, int width, int height, int traceLength, int traceLines, ParityRunResult result)
        {
            var sb = new StringBuilder("{\n");
            sb.Append("  \"engine\": \"Unity ").Append(Application.unityVersion).Append("\",\n");
            sb.Append("  \"errors\": [").Append(string.Join(", ", result.Errors.Select(e => "\"" + ParityTraceWriter.Escape(e) + "\""))).Append("],\n");
            sb.Append("  \"frames_recorded\": ").Append(traceLines).Append(",\n");
            sb.Append("  \"job\": \"").Append(job.Id).Append("\",\n");
            sb.Append("  \"mode\": \"scene\",\n");
            sb.Append("  \"physics_ticks_per_second\": 60,\n");
            sb.Append("  \"requested_size\": [").Append(width).Append(", ").Append(height).Append("],\n");
            sb.Append("  \"result\": \"").Append(result.Errors.Count == 0 && traceLines == traceLength ? "ok" : "failed").Append("\",\n");
            sb.Append("  \"scene\": \"").Append(ParityTraceWriter.Escape(job.Scene)).Append("\",\n");
            sb.Append("  \"seed\": ").Append(job.Seed).Append('\n');
            sb.Append('}');
            File.WriteAllText(Path.Combine(result.OutDir, "meta.json"), sb.ToString());
        }
    }
}
