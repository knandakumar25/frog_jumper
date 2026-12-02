namespace AxiomForce.Tests;

using AxiomForce.GodotCompat;
using NUnit.Framework;

/// <summary>Phase 5b slice 8 checks for the engine-free GradientTexture2D port.</summary>
[TestFixture]
public class GodotGradient2DTests
{
    /// <summary>The game's light gradient: opaque white at 0, transparent white at 1.</summary>
    private static GodotGradient2D LightGradient() =>
        new GodotGradient2D(new[] { 0f, 1f }, new[] { new[] { 1f, 1f, 1f, 1f }, new[] { 1f, 1f, 1f, 0f } });

    /// <summary>Radial fill from the centre to the middle of the top edge: opaque at the centre, clear at and beyond the radius.</summary>
    [Test]
    public void RadialLightFalloff()
    {
        byte[] d = LightGradient().RenderRgba8(64, 64, GodotGradientFill.Radial, 0.5f, 0.5f, 0.5f, 0f);
        byte A(int x, int y) => d[(x + y * 64) * 4 + 3];
        // Texel 31 and 32 straddle the centre (positions 31/63 and 32/63): alpha is near 255.
        Assert.That(A(31, 31), Is.GreaterThan(240));
        Assert.That(A(0, 0), Is.EqualTo(0), "corner is beyond the radius");
        Assert.That(A(31, 0), Is.LessThan(10), "top edge middle is at the radius");
        Assert.That(d[(32 + 32 * 64) * 4], Is.EqualTo(255), "colour stays white");
    }

    /// <summary>There is no half-pixel shift: the first and last texel are positions 0 and 1.</summary>
    [Test]
    public void LinearEndsAreExact()
    {
        byte[] d = LightGradient().RenderRgba8(5, 1, GodotGradientFill.Linear, 0f, 0f, 1f, 0f);
        Assert.That(d[3], Is.EqualTo(255));             // x = 0 -> offset 0
        Assert.That(d[2 * 4 + 3], Is.EqualTo(128));     // x = 2 -> offset 0.5 -> 127.5 rounds to 128
        Assert.That(d[4 * 4 + 3], Is.EqualTo(0));       // x = 4 -> offset 1
    }

    /// <summary>A gradient with a single point is that colour everywhere; equal from and to gives offset 0.</summary>
    [Test]
    public void ColorAtClampsAndDegenerateFill()
    {
        var g = LightGradient();
        Assert.That(g.ColorAt(-1f)[3], Is.EqualTo(1f));
        Assert.That(g.ColorAt(2f)[3], Is.EqualTo(0f));
        Assert.That(GodotGradient2D.OffsetAt(3, 3, 8, 8, GodotGradientFill.Radial, 0.2f, 0.2f, 0.2f, 0.2f), Is.EqualTo(0f));
    }
}
