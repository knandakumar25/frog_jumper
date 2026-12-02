namespace AxiomForce.Tests;

using System;
using AxiomForce.GodotCompat;
using NUnit.Framework;

/// <summary>Phase 5b slice 4 checks for <see cref="GodotLine2DBuilder"/> (the pixel gate is the p5_draw_nodes parity job).</summary>
[TestFixture]
public class GodotLine2DBuilderTests
{
    private static (float minX, float maxX, float minY, float maxY) Bounds(GodotLine2DBuilder b)
    {
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < b.VertexXy.Length; i += 2)
        {
            minX = Math.Min(minX, b.VertexXy[i]); maxX = Math.Max(maxX, b.VertexXy[i]);
            minY = Math.Min(minY, b.VertexXy[i + 1]); maxY = Math.Max(maxY, b.VertexXy[i + 1]);
        }
        return (minX, maxX, minY, maxY);
    }

    /// <summary>Fewer than two points draw nothing.</summary>
    [Test]
    public void OnePointIsEmpty()
    {
        var b = new GodotLine2DBuilder();
        b.Build(new float[] { 5, 5 });
        Assert.That(b.Indices, Is.Empty);
    }

    /// <summary>A plain two-point line is one quad of the given width centred on the segment.</summary>
    [Test]
    public void TwoPointLineIsOneCentredQuad()
    {
        var b = new GodotLine2DBuilder { Width = 6f };
        b.Build(new float[] { 0, 0, 100, 0 });
        Assert.That(b.Indices.Length, Is.EqualTo(6));
        var (minX, maxX, minY, maxY) = Bounds(b);
        Assert.That(minX, Is.EqualTo(0f).Within(1e-4)); Assert.That(maxX, Is.EqualTo(100f).Within(1e-4));
        Assert.That(minY, Is.EqualTo(-3f).Within(1e-4)); Assert.That(maxY, Is.EqualTo(3f).Within(1e-4));
    }

    /// <summary>A box cap extends the line by half its width at that end.</summary>
    [Test]
    public void BoxCapsExtendByHalfWidth()
    {
        var b = new GodotLine2DBuilder { Width = 10f, BeginCap = LineCapMode.Box, EndCap = LineCapMode.Box };
        b.Build(new float[] { 0, 0, 100, 0 });
        var (minX, maxX, _, _) = Bounds(b);
        Assert.That(minX, Is.EqualTo(-5f).Within(1e-4)); Assert.That(maxX, Is.EqualTo(105f).Within(1e-4));
    }

    /// <summary>A round cap adds a fan of 8 steps per half turn (9 outer vertices plus the centre) at each end.</summary>
    [Test]
    public void RoundCapIsAnEightStepFan()
    {
        var b = new GodotLine2DBuilder { Width = 10f, EndCap = LineCapMode.Round };
        b.Build(new float[] { 0, 0, 100, 0 });
        Assert.That(b.Indices.Length, Is.EqualTo(6 + 8 * 3));
        Assert.That(b.VertexXy.Length / 2, Is.EqualTo(2 + 2 + 1 + 9));
        Assert.That(Bounds(b).maxX, Is.EqualTo(105f).Within(1e-3));
    }

    /// <summary>A mitre longer than the sharp limit falls back to a bevel; a gentle corner keeps its mitre.</summary>
    [Test]
    public void SharpLimitFallsBackToBevel()
    {
        var gentle = new GodotLine2DBuilder { Width = 10f };
        gentle.Build(new float[] { 0, 0, 100, 0, 200, 40 });
        var tight = new GodotLine2DBuilder { Width = 10f };
        tight.Build(new float[] { 0, 0, 100, 10, 0, 24 });
        Assert.That(gentle.Indices.Length, Is.EqualTo(12));
        Assert.That(tight.Indices.Length, Is.EqualTo(15));   // two quads plus the bevel triangle
    }

    /// <summary>A closed line with more than two points joins its last point back to the first.</summary>
    [Test]
    public void ClosedSquareHasFourSegments()
    {
        var b = new GodotLine2DBuilder { Width = 10f, Closed = true };
        b.Build(new float[] { 0, 0, 90, 0, 90, 90, 0, 90 });
        // Godot's wrap-around loop emits five quads for four points: the first one starts from an unset strip
        // (both start indices are 0), so it only adds degenerate triangles and covers no pixels.
        Assert.That(b.Indices.Length, Is.EqualTo(5 * 6));
        var (minX, maxX, minY, maxY) = Bounds(b);
        Assert.That(minX, Is.EqualTo(-5f).Within(1e-3)); Assert.That(maxX, Is.EqualTo(95f).Within(1e-3));
        Assert.That(minY, Is.EqualTo(-5f).Within(1e-3)); Assert.That(maxY, Is.EqualTo(95f).Within(1e-3));
    }
}
