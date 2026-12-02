namespace AxiomForce.Tests;

using System.Text.Json;
using AxiomForce.GodotCompat;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Phase 5a gate for <see cref="GodotEasing"/> and <see cref="GodotTween"/>.
/// The easing table is compared with Godot's own <c>Tween.interpolate_value</c>
/// (<c>parity/reference/tween_golden.json</c>); the step logic is checked against the behaviour
/// documented in Godot's <c>tween.cpp</c>.
/// </summary>
[TestFixture]
public class GodotTweenTests
{
    private static string RepoRoot => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", ".."));

    /// <summary>Every transition x ease sample must match Godot within float precision (2e-5 relative).</summary>
    [Test]
    public void EasingMatchesGodotInterpolateValueForAllTransitionsAndEases()
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(RepoRoot, "parity", "reference", "tween_golden.json")));
        int rows = 0;
        double worst = 0;
        foreach (JsonElement row in doc.RootElement.EnumerateArray())
        {
            var trans = (GodotTrans)row.GetProperty("trans").GetInt32();
            var ease = (GodotEase)row.GetProperty("ease").GetInt32();
            double initial = row.GetProperty("initial").GetDouble(), delta = row.GetProperty("delta").GetDouble();
            double dur = row.GetProperty("duration").GetDouble();
            int n = row.GetProperty("steps").GetInt32();
            int i = 0;
            foreach (JsonElement v in row.GetProperty("values").EnumerateArray())
            {
                double t = dur * i / n;
                double mine = GodotEasing.Run(trans, ease, t, initial, delta, dur);
                double diff = System.Math.Abs(mine - v.GetDouble());
                worst = System.Math.Max(worst, diff);
                Assert.That(diff, Is.LessThan(2e-5 * System.Math.Max(1.0, System.Math.Abs(v.GetDouble()))), $"{trans}/{ease} at step {i}: ours {mine}, Godot {v.GetDouble()}");
                i++;
            }
            rows++;
        }
        Assert.That(rows, Is.EqualTo(48), "12 transitions x 4 eases");
        TestContext.WriteLine($"worst difference {worst}");
    }

    /// <summary>A chained tween runs one step after another; delta left over in a frame carries on.</summary>
    [Test]
    public void ChainedStepsRunInOrderAndCarryLeftoverTime()
    {
        double a = 0, b = 0;
        var tw = new GodotTween();
        tw.TweenFloat(() => a, v => a = v, 10, 1.0);
        tw.TweenFloat(() => b, v => b = v, 10, 1.0);
        tw.Step(0.5);
        Assert.That(a, Is.EqualTo(5).Within(1e-9));
        Assert.That(b, Is.EqualTo(0));
        tw.Step(1.0); // 0.5 finishes a, 0.5 left over starts b.
        Assert.That(a, Is.EqualTo(10));
        Assert.That(b, Is.EqualTo(5).Within(1e-9));
        Assert.That(tw.Step(0.5), Is.False, "finished");
        Assert.That(b, Is.EqualTo(10));
        Assert.That(tw.IsValid, Is.False);
    }

    /// <summary>Parallel() puts the next tweener in the same step; the step ends with the longest one.</summary>
    [Test]
    public void ParallelTweenersShareAStep()
    {
        double a = 0, b = 0; int steps = 0;
        var tw = new GodotTween();
        tw.StepFinished += _ => steps++;
        tw.TweenFloat(() => a, v => a = v, 4, 1.0);
        tw.Parallel().TweenFloat(() => b, v => b = v, 4, 2.0);
        tw.Step(1.0);
        Assert.That(a, Is.EqualTo(4)); Assert.That(b, Is.EqualTo(2).Within(1e-9)); Assert.That(steps, Is.EqualTo(0));
        tw.Step(1.0);
        Assert.That(b, Is.EqualTo(4)); Assert.That(steps, Is.EqualTo(1));
    }

    /// <summary>SetParallel(true) makes every tweener parallel by default (Godot <c>set_parallel</c>).</summary>
    [Test]
    public void SetParallelAppliesToEveryTweener()
    {
        double a = 0, b = 0;
        var tw = new GodotTween().SetParallel(true);
        tw.TweenFloat(() => a, v => a = v, 1, 1.0);
        tw.TweenFloat(() => b, v => b = v, 1, 1.0);
        tw.Step(0.5);
        Assert.That(a, Is.EqualTo(0.5).Within(1e-9)); Assert.That(b, Is.EqualTo(0.5).Within(1e-9));
    }

    /// <summary>Default transition is Linear; SetTrans/SetEase on the tween and per tweener change the curve.</summary>
    [Test]
    public void DefaultsAndOverridesPickTheRightCurve()
    {
        double a = 0, b = 0;
        var tw = new GodotTween().SetParallel(true).SetTrans(GodotTrans.Quad).SetEase(GodotEase.Out);
        tw.TweenFloat(() => a, v => a = v, 1, 1.0);
        tw.TweenFloat(() => b, v => b = v, 1, 1.0).SetTrans(GodotTrans.Linear);
        tw.Step(0.5);
        Assert.That(a, Is.EqualTo(0.75).Within(1e-9), "quad out at half time");
        Assert.That(b, Is.EqualTo(0.5).Within(1e-9), "linear override");
    }

    /// <summary>A callback fires once when its step is reached, and a delayed one waits.</summary>
    [Test]
    public void CallbackAndIntervalFireAtTheRightTime()
    {
        int calls = 0;
        var tw = new GodotTween();
        tw.TweenInterval(1.0);
        tw.TweenCallback(() => calls++);
        tw.Step(0.9);
        Assert.That(calls, Is.EqualTo(0));
        tw.Step(0.2);
        Assert.That(calls, Is.EqualTo(1));
        Assert.That(tw.IsValid, Is.False);
    }

    /// <summary>SetLoops(2) runs the steps twice, re-reading the start value each pass.</summary>
    [Test]
    public void LoopsRepeatAndRereadTheStartValue()
    {
        double a = 0; int loops = 0;
        var tw = new GodotTween().SetLoops(2);
        tw.LoopFinished += n => loops = n;
        tw.TweenFloat(() => a, v => a = v, 10, 1.0).AsRelative();
        tw.Step(1.0);
        Assert.That(a, Is.EqualTo(10)); Assert.That(tw.IsValid, Is.True);
        tw.Step(1.0);
        Assert.That(a, Is.EqualTo(20)); Assert.That(loops, Is.EqualTo(2)); Assert.That(tw.IsValid, Is.False);
    }

    /// <summary>Vector-like tweens interpolate each component; Kill and Pause stop stepping.</summary>
    [Test]
    public void ComponentTweensKillAndPause()
    {
        double[] v = { 0, 10 };
        var tw = new GodotTween();
        tw.TweenProperty(() => (double[])v.Clone(), x => v = x, new double[] { 4, 0 }, 1.0);
        tw.Step(0.5);
        Assert.That(v[0], Is.EqualTo(2).Within(1e-9)); Assert.That(v[1], Is.EqualTo(5).Within(1e-9));
        tw.Pause(); tw.Step(0.5);
        Assert.That(v[0], Is.EqualTo(2).Within(1e-9));
        tw.Play(); tw.Kill();
        Assert.That(tw.Step(0.5), Is.False);
        Assert.That(v[0], Is.EqualTo(2).Within(1e-9));
    }
}
