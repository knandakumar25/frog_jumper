namespace AxiomForce.Tests;

using AxiomForce.GodotCompat;
using NUnit.Framework;

/// <summary>Phase 5a checks for <see cref="GodotDeferredQueue"/> (Godot <c>call_deferred</c> ordering).</summary>
[TestFixture]
public class GodotDeferredQueueTests
{
    /// <summary>Calls run in queue order, and only at Flush.</summary>
    [Test]
    public void CallsRunInOrderAtFlush()
    {
        var q = new GodotDeferredQueue();
        var log = new List<int>();
        q.Call(() => log.Add(1)); q.Call(() => log.Add(2));
        Assert.That(log, Is.Empty);
        q.Flush();
        Assert.That(log, Is.EqualTo(new[] { 1, 2 }));
        Assert.That(q.Count, Is.EqualTo(0));
    }

    /// <summary>A call queued during a flush runs in the same flush, after the ones already waiting.</summary>
    [Test]
    public void CallsQueuedDuringFlushRunInTheSameFlush()
    {
        var q = new GodotDeferredQueue();
        var log = new List<string>();
        q.Call(() => { log.Add("a"); q.Call(() => log.Add("c")); });
        q.Call(() => log.Add("b"));
        q.Flush();
        Assert.That(log, Is.EqualTo(new[] { "a", "b", "c" }));
    }

    /// <summary>An exception does not stop later calls; without a handler it is rethrown after the flush.</summary>
    [Test]
    public void ErrorsDoNotStopTheQueue()
    {
        var q = new GodotDeferredQueue();
        int ran = 0;
        q.Call(() => throw new System.InvalidOperationException("boom"));
        q.Call(() => ran++);
        Assert.Throws<System.InvalidOperationException>(() => q.Flush());
        Assert.That(ran, Is.EqualTo(1));

        var seen = new List<string>();
        q.OnError = e => seen.Add(e.Message);
        q.Call(() => throw new System.InvalidOperationException("again"));
        q.Flush();
        Assert.That(seen, Is.EqualTo(new[] { "again" }));
    }

    /// <summary>The runner steps tweens in creation order and drops finished ones.</summary>
    [Test]
    public void RunnerStepsInCreationOrderAndDropsFinished()
    {
        {
            var order = new List<int>();
            GodotTween t1 = GodotTweenRunner.CreateTween(), t2 = GodotTweenRunner.CreateTween();
            t1.TweenCallback(() => order.Add(1));
            t2.TweenCallback(() => order.Add(2));
            int before = GodotTweenRunner.ActiveCount;
            GodotTweenRunner.StepNow(1f / 60f);
            Assert.That(order, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(GodotTweenRunner.ActiveCount, Is.LessThan(before));
        }
    }
}
