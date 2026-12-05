using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AxiomForce.Tests.Parity
{
    /// <summary>One input step of a job's timeline: at tick <see cref="Frame"/>, press or release <see cref="Action"/>.</summary>
    public readonly struct ParityInputStep
    {
        /// <summary>The tick on which the step is applied (before that tick's game update).</summary>
        public readonly int Frame;

        /// <summary>The Godot input action name, for example <c>jump</c>.</summary>
        public readonly string Action;

        /// <summary>True to press, false to release.</summary>
        public readonly bool Pressed;

        /// <summary>Analog strength from 0 to 1 (1 for a key).</summary>
        public readonly float Strength;

        /// <summary>Creates a step.</summary>
        public ParityInputStep(int frame, string action, bool pressed, float strength)
        {
            Frame = frame;
            Action = action;
            Pressed = pressed;
            Strength = strength;
        }
    }

    /// <summary>
    /// A parity job file (<c>parity/jobs/*.json</c>): which Godot scene to record, for how many ticks,
    /// at which ticks to take screenshots and what input to send. The same file drives the Godot recorder
    /// (<c>ParityRecorder.gd</c>) and the Unity runner, so both record the same thing.
    /// </summary>
    /// <remarks>
    /// Only the keys the runner needs are read: <c>id</c>, <c>scene</c>, <c>frames</c>, <c>seed</c>,
    /// <c>screenshots</c>, <c>screenshot_every</c> (and the per-size overrides <c>frames_by_size</c> and
    /// <c>screenshot_every_by_size</c>) and <c>timeline_steps</c>. Comparison settings (masks, limits) are
    /// read by the Python compare tools, not here.
    /// </remarks>
    public sealed class ParityJob
    {
        /// <summary>Job id, also the name of the output folder.</summary>
        public string Id { get; private set; } = "";

        /// <summary>The Godot scene path the job records, for example <c>res://tools/parity/tests/p5_smoke.tscn</c>. The Unity twin reports this path in its scene event.</summary>
        public string Scene { get; private set; } = "";

        /// <summary>Number of ticks requested. Older jobs include an additional closing tick.</summary>
        public int Frames { get; private set; }
        /// <summary>Stop both recorders at the requested number of physics samples.</summary>
        public bool ExactTicks { get; private set; }

        /// <summary>Seed for the global random number generator (1157 for every job).</summary>
        public int Seed { get; private set; } = 1157;

        private readonly HashSet<int> _screenshots = new();
        private int _screenshotEvery;
        private readonly Dictionary<string, int> _framesBySize = new();
        private readonly Dictionary<string, int> _everyBySize = new();

        /// <summary>Input steps sorted by tick.</summary>
        public IReadOnlyList<ParityInputStep> Timeline { get; private set; } = Array.Empty<ParityInputStep>();

        /// <summary>Reads a job file. Throws when the file is missing or has no id or scene.</summary>
        public static ParityJob Load(string path)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var job = new ParityJob
            {
                Id = root.GetProperty("id").GetString() ?? "",
                Scene = root.GetProperty("scene").GetString() ?? "",
                Frames = root.TryGetProperty("frames", out var f) ? f.GetInt32() : 300,
                ExactTicks = root.TryGetProperty("exact_ticks", out var exactTicks) && exactTicks.GetBoolean(),
                Seed = root.TryGetProperty("seed", out var s) ? s.GetInt32() : 1157,
                _screenshotEvery = root.TryGetProperty("screenshot_every", out var e) ? e.GetInt32() : 0,
            };
            if (job.Id.Length == 0 || job.Scene.Length == 0) throw new InvalidDataException("Job needs an id and a scene: " + path);
            if (root.TryGetProperty("screenshots", out var shots))
                foreach (var n in shots.EnumerateArray()) job._screenshots.Add(n.GetInt32());
            if (root.TryGetProperty("frames_by_size", out var fbs))
                foreach (var p in fbs.EnumerateObject()) job._framesBySize[p.Name] = p.Value.GetInt32();
            if (root.TryGetProperty("screenshot_every_by_size", out var ebs))
                foreach (var p in ebs.EnumerateObject()) job._everyBySize[p.Name] = p.Value.GetInt32();
            if (root.TryGetProperty("timeline_steps", out var steps))
                job.Timeline = steps.EnumerateArray()
                    .Select(x => new ParityInputStep(
                        x.GetProperty("frame").GetInt32(),
                        x.GetProperty("action").GetString() ?? "",
                        !x.TryGetProperty("pressed", out var pr) || pr.GetBoolean(),
                        x.TryGetProperty("strength", out var st) ? st.GetSingle() : 1f))
                    .OrderBy(x => x.Frame).ToList();
            return job;
        }

        /// <summary>Ticks to record at <paramref name="size"/> (for example <c>1920x1080</c>), honouring <c>frames_by_size</c>.</summary>
        public int FramesFor(string size) => _framesBySize.TryGetValue(size, out int n) ? n : Frames;

        /// <summary>
        /// The ticks after which a screenshot is taken at <paramref name="size"/>: the listed ones, every
        /// Nth tick when <c>screenshot_every</c> is set, and always the last one in that case (the Godot recorder's rule).
        /// </summary>
        public IReadOnlyCollection<int> ScreenshotFrames(string size)
        {
            int frames = FramesFor(size);
            var result = new HashSet<int>(_screenshots.Where(f => f < frames));
            int every = _everyBySize.TryGetValue(size, out int e) ? e : _screenshotEvery;
            if (every > 0)
            {
                for (int f = 0; f < frames; f += every) result.Add(f);
                result.Add(frames - 1);
            }
            return result;
        }
    }
}
