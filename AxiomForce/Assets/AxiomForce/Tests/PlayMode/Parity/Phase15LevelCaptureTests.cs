#nullable enable
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Phase 15 whole-scene captures for Godot jobs <c>level1_arrival</c>, <c>level4_arrival</c> and
    /// <c>neo_kyoto_arrival</c>. Unlike the Phase 5 to 14 twins, each builds the real production scene (a mission or the
    /// open world), runs it on the "rest" timeline (no input) for 600 physics ticks, and saves a 1920 x 1080 picture every
    /// 60 ticks to <c>parity/runs/p15/&lt;job&gt;/unity/frames</c>, the same ticks and size as the Godot goldens. The
    /// capture camera carries the same glow as the gameplay camera (<see cref="FrontEndGlow"/>).
    /// </summary>
    /// <remarks>
    /// Pictures only: per-node traces are not recorded, and screen-space overlays (HUD, dialogue, title card) do not draw
    /// into a render texture, so they are absent from these frames. Compare with <c>parity/tools/compare_frames.py</c>.
    /// </remarks>
    public sealed class Phase15LevelCaptureTests
    {
        private const int Width = 1920, Height = 1080, Ticks = 600, Every = 60;

        [TearDown]
        public void TearDown()
        {
            GodotPhysicsWorld.Reset();
            GodotViewport.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Level1ArrivalRecordsFramesEverySixtyTicks() =>
            Capture("level1_arrival", "level1", 1, root => root.AddComponent<PalaceMission>());

        [UnityTest, Timeout(300000)]
        public IEnumerator Level4ArrivalRecordsFramesEverySixtyTicks() =>
            Capture("level4_arrival", "level4", 4, root => root.AddComponent<ShatteredAegisMission>());

        [UnityTest, Timeout(300000)]
        public IEnumerator NeoKyotoArrivalRecordsFramesEverySixtyTicks() =>
            Capture("neo_kyoto_arrival", "neo_kyoto", 1, root => root.AddComponent<NeoKyotoWorld>());

        /// <summary>
        /// Level 4's arrival intro, captured from the real screen so overlay canvases (the intro, HUD, title card) are
        /// included. Uses the mission's own <see cref="GameplayCamera"/>; saves the Game view as-is, so the size is the
        /// Game view's (see the comparison script, which resizes both sides to 1920 x 1080).
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Level4IntroScreenCapture()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string frames = Path.Combine(repo, "parity", "runs", "p15", "level4_screen", "unity", "frames");
            if (Directory.Exists(frames)) Directory.Delete(frames, true);
            Directory.CreateDirectory(frames);
            bool sized = GameViewSizer.Set(Width, Height);
            for (int i = 0; i < 5; i++) yield return null;   // let the Game view resize
            GodotViewport.Reset();
            CampaignProgress.PrepareMission(4, "Cyber Shogun");
            Time.timeScale = 1f;
            var root = new GameObject("level4");
            var mission = root.AddComponent<ShatteredAegisMission>();
            for (int i = 0; i < 3; i++) yield return null;
            var intro = root.GetComponentInChildren<ShatteredAegisIntro>(true);
            Assert.That(intro, Is.Not.Null, "the arrival intro is playing");
            // The intro runs on real time and speech position. Godot's job steps it by physics ticks, so each frame is
            // placed at tick / 60 seconds before it is drawn.
            for (int tick = 0; tick <= Ticks; tick += Every)
            {
                intro!.Seek(tick / 60.0);
                yield return null;
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(frames, $"{tick:D6}.png"), shot.EncodeToPNG());
                File.AppendAllText(Path.Combine(frames, "size.txt"), $"{tick} {shot.width}x{shot.height} sized={sized}" + System.Environment.NewLine);
                Object.Destroy(shot);
            }
            Object.Destroy(root);
            Time.timeScale = 1f;
        }

        /// <summary>
        /// Level 1 from the real screen (HUD, title card and dialogue included) at the golden's ticks. Runs the mission
        /// through its own <see cref="GameplayCamera"/> on the "rest" timeline.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Level1ScreenCapture()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string frames = Path.Combine(repo, "parity", "runs", "p15", "level1_screen", "unity", "frames");
            if (Directory.Exists(frames)) Directory.Delete(frames, true);
            Directory.CreateDirectory(frames);
            GameViewSizer.Set(Width, Height);
            for (int i = 0; i < 5; i++) yield return null;
            GodotViewport.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            Time.timeScale = 1f;
            var root = new GameObject("level1");
            root.AddComponent<PalaceMission>();
            yield return null;
            for (int tick = 0; tick <= Ticks; tick++)
            {
                if (tick % Every == 0)
                {
                    yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(frames, $"{tick:D6}.png"), shot.EncodeToPNG());
                    Object.Destroy(shot);
                }
                yield return new WaitForFixedUpdate();
            }
            Object.Destroy(root);
        }

        /// <summary>Builds the scene with <paramref name="build"/> and saves a frame every <see cref="Every"/> ticks.</summary>
        private static IEnumerator Capture(string job, string rootName, int mission, Action<GameObject> build)
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string frames = Path.Combine(repo, "parity", "runs", "p15", job, "unity", "frames");
            if (Directory.Exists(frames)) Directory.Delete(frames, true);
            Directory.CreateDirectory(frames);

            GodotViewport.Reset();
            GodotViewport.PixelSize = new Vector2Int(Width, Height);
            CampaignProgress.PrepareMission(mission, "Cyber Shogun");
            Time.timeScale = 1f;
            // The scene's Camera2D rig drives whatever Unity camera the viewport is linked to; give it one.
            var camGo = new GameObject("CaptureCamera");
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var camera = camGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = false;
            if (rootName != "neo_kyoto") camGo.AddComponent<FrontEndGlow>();   // missions glow (Godot cyber_glow.tres); the open world scene has none
            GodotViewport.UnityCamera = camera;
            var root = new GameObject(rootName);
            build(root);
            yield return null; // scenes build their world in Start, on the next frame

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            int saved = 0;
            for (int tick = 0; tick <= Ticks; tick++)
            {
                if (tick % Every == 0)
                {
                    yield return new WaitForEndOfFrame(); // let this frame's deferred draws (sprites, canvas meshes) be built
                    camera.targetTexture = rt;
                    camera.Render();
                    camera.targetTexture = null;
                    var active = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = active;
                    File.WriteAllBytes(Path.Combine(frames, $"{tick:D6}.png"), tex.EncodeToPNG());
                    saved++;
                }
                yield return new WaitForFixedUpdate();
            }
            Assert.That(saved, Is.EqualTo(Ticks / Every + 1));
            Object.Destroy(root);
            Object.Destroy(camGo);
            Object.Destroy(rt);
            Object.Destroy(tex);
            yield return null;
        }
    }
}
