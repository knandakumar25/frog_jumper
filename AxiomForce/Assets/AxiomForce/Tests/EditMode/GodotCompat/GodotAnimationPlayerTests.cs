namespace AxiomForce.Tests;

using System.Collections.Generic;
using AxiomForce.GodotCompat;
using NUnit.Framework;

/// <summary>Phase 5b slice 6 checks for the engine-free port of Godot's AnimatedSprite2D timing (the pixel gate is the p5_draw_animated parity job).</summary>
[TestFixture]
public class GodotAnimationPlayerTests
{
    /// <summary>A tiny in-memory SpriteFrames: name, speed, loop mode and per-frame durations.</summary>
    private sealed class Data : IGodotAnimationSource
    {
        public readonly Dictionary<string, (double speed, GodotLoopMode loop, double[] durations)> Anims = new();
        public bool HasAnimation(string n) => Anims.ContainsKey(n);
        public int GetFrameCount(string n) => Anims.TryGetValue(n, out var a) ? a.durations.Length : 0;
        public double GetSpeed(string n) => Anims[n].speed;
        public GodotLoopMode GetLoopMode(string n) => Anims[n].loop;
        public double GetFrameDuration(string n, int f) => Anims.TryGetValue(n, out var a) && f >= 0 && f < a.durations.Length ? a.durations[f] : 1.0;
    }

    private static GodotAnimationPlayer Make(out Data d, GodotLoopMode loop = GodotLoopMode.Linear, double speed = 10, params double[] durations)
    {
        d = new Data();
        d.Anims["run"] = (speed, loop, durations.Length == 0 ? new[] { 1.0, 1.0, 1.0, 1.0 } : durations);
        d.Anims["idle"] = (5, GodotLoopMode.Linear, new[] { 1.0, 1.0 });
        var p = new GodotAnimationPlayer();
        p.SetSpriteFrames(d, "idle");
        return p;
    }

    /// <summary>At 10 fps each frame lasts 0.1 s; stepping at 1/60 s changes frame every 6 steps and loops after four frames.</summary>
    [Test]
    public void AdvancesAtTheAnimationSpeedAndLoops()
    {
        var p = Make(out _);
        p.Play("run");
        var seen = new List<int>();
        for (int i = 0; i < 60; i++) { p.Process(1.0 / 60); seen.Add(p.Frame); }
        Assert.That(seen[0], Is.EqualTo(0));
        Assert.That(seen[6], Is.EqualTo(1));
        Assert.That(seen[24], Is.EqualTo(0), "wrapped after four frames");
        Assert.That(p.IsPlaying, Is.True);
    }

    /// <summary>A non-looping animation stops on its last frame, reports finished once and no longer plays.</summary>
    [Test]
    public void OneShotFinishes()
    {
        var p = Make(out _, GodotLoopMode.None);
        int finished = 0; p.AnimationFinished += () => finished++;
        p.Play("run");
        for (int i = 0; i < 120; i++) p.Process(1.0 / 60);
        Assert.That(p.Frame, Is.EqualTo(3));
        Assert.That(finished, Is.EqualTo(1));
        Assert.That(p.IsPlaying, Is.False);
    }

    /// <summary>A frame with duration 2 is shown twice as long as one with duration 1.</summary>
    [Test]
    public void FrameDurationScalesTime()
    {
        var p = Make(out _, GodotLoopMode.Linear, 10, 2.0, 1.0, 1.0);
        p.Play("run");
        int stepsOnFrame0 = 0;
        for (int i = 0; i < 40 && p.Frame == 0; i++) { p.Process(1.0 / 60); if (p.Frame == 0) stepsOnFrame0++; }
        Assert.That(stepsOnFrame0, Is.InRange(11, 12), "0.2 s at 60 Hz");
    }

    /// <summary>play_backwards starts on the last frame and walks down.</summary>
    [Test]
    public void BackwardsStartsAtTheEnd()
    {
        var p = Make(out _);
        p.PlayBackwards("run");
        Assert.That(p.Frame, Is.EqualTo(3));
        for (int i = 0; i < 7; i++) p.Process(1.0 / 60);
        Assert.That(p.Frame, Is.EqualTo(2));
    }

    /// <summary>Setting the animation resets the frame but does not start playing; stop resets to frame 0.</summary>
    [Test]
    public void SetAnimationAndStop()
    {
        var p = Make(out _);
        p.Play("run");
        for (int i = 0; i < 20; i++) p.Process(1.0 / 60);
        p.Animation = "idle";
        Assert.That(p.Frame, Is.EqualTo(0));
        p.Stop();
        Assert.That(p.IsPlaying, Is.False);
        Assert.That(p.Frame, Is.EqualTo(0));
    }

    /// <summary>Playing the animation that is already playing keeps its frame; replaying a finished one-shot restarts it.</summary>
    [Test]
    public void ReplayKeepsFrameUnlessFinished()
    {
        var p = Make(out _, GodotLoopMode.None);
        p.Play("run");
        for (int i = 0; i < 8; i++) p.Process(1.0 / 60);
        int f = p.Frame; p.Play("run");
        Assert.That(p.Frame, Is.EqualTo(f));
        for (int i = 0; i < 120; i++) p.Process(1.0 / 60);
        p.Play("run");
        Assert.That(p.Frame, Is.EqualTo(0));
        Assert.That(p.IsPlaying, Is.True);
    }

    /// <summary>frame_changed fires on each change in order, and not when the frame is set to its current value.</summary>
    [Test]
    public void FrameChangedSignal()
    {
        var p = Make(out _);
        int n = 0; p.FrameChanged += () => n++;
        p.Play("run");
        for (int i = 0; i < 13; i++) p.Process(1.0 / 60);
        Assert.That(n, Is.EqualTo(2));
        int before = n; p.Frame = p.Frame;
        Assert.That(n, Is.EqualTo(before));
    }
}
