namespace AxiomForce.Tests;

using System.IO;
using AxiomForce.GodotCompat;
using NUnit.Framework;
using UnityEngine;

/// <summary>Phase 5b slice 10, part 2: outline reading and rasterising (pixels are gated by the p5_draw_text parity job).</summary>
[TestFixture]
public class GodotGlyphRasterizerTests
{
    private static GodotTrueType Noto() => new GodotTrueType(File.ReadAllBytes(Path.Combine(Application.dataPath, "AxiomForce", "Resources", "assets", "fonts", "NotoSans-Regular.ttf")));

    /// <summary>A space has no outline and no pixels.</summary>
    [Test]
    public void SpaceIsEmpty()
    {
        var f = Noto();
        Assert.That(GodotGlyphRasterizer.Render(f, f.GlyphIndex(' '), 16).Width, Is.EqualTo(0));
    }

    /// <summary>The capital I (serifed in this Noto Sans) sits on the baseline, is about cap-height tall, and has a solid stem in its middle rows.</summary>
    [Test]
    public void CapitalIHasAStem()
    {
        var f = Noto();
        var b = GodotGlyphRasterizer.Render(f, f.GlyphIndex('I'), 24);
        Assert.That(b.Width, Is.InRange(6, 10));
        Assert.That(b.Height, Is.InRange(16, 19));   // Noto Sans cap height is 714 / 1000 em
        Assert.That(b.Top, Is.InRange(16, 19));       // starts on the baseline, so the top equals the height
        int mid = (b.Height / 2) * b.Width;
        int max = 0;
        for (int x = 0; x < b.Width; x++) max = System.Math.Max(max, b.Alpha[mid + x]);
        Assert.That(max, Is.GreaterThan(200));
    }

    /// <summary>A composite glyph (an accented letter) produces more contours than its base letter.</summary>
    [Test]
    public void CompositeGlyphsHaveAccentContours()
    {
        var f = Noto();
        int plain = f.GlyphOutline(f.GlyphIndex('e')).Count, accented = f.GlyphOutline(f.GlyphIndex('é')).Count;
        Assert.That(accented, Is.GreaterThan(plain));
    }

    /// <summary>A counter (the hole of an O) stays clear: the centre pixel is empty and the left stroke is filled.</summary>
    [Test]
    public void OHasAHole()
    {
        var f = Noto();
        var b = GodotGlyphRasterizer.Render(f, f.GlyphIndex('O'), 32);
        int row = (b.Height / 2) * b.Width;
        Assert.That(b.Alpha[row + b.Width / 2], Is.EqualTo(0));
        int left = 0;
        for (int x = 0; x < b.Width / 3; x++) left = System.Math.Max(left, b.Alpha[row + x]);
        Assert.That(left, Is.GreaterThan(200));
    }

    /// <summary>Phase 5b slice 11 part 2: a space has no stroke either, and a zero radius draws nothing.</summary>
    [Test]
    public void StrokeOfSpaceIsEmpty()
    {
        var f = Noto();
        Assert.That(GodotGlyphRasterizer.RenderStroke(f, f.GlyphIndex(' '), 16, 2f).Width, Is.EqualTo(0));
        Assert.That(GodotGlyphRasterizer.RenderStroke(f, f.GlyphIndex('l'), 16, 0f).Width, Is.EqualTo(0));
    }

    /// <summary>The stroke reaches the radius beyond the glyph on every side.</summary>
    [Test]
    public void StrokeExtendsByTheRadius()
    {
        var f = Noto();
        int g = f.GlyphIndex('O');
        var fill = GodotGlyphRasterizer.Render(f, g, 48);
        var ring = GodotGlyphRasterizer.RenderStroke(f, g, 48, 2.5f);
        Assert.That(fill.Left - ring.Left, Is.InRange(2, 4));
        Assert.That(ring.Top - fill.Top, Is.InRange(2, 4));
        Assert.That(ring.Width - fill.Width, Is.InRange(5, 7));
        Assert.That(ring.Height - fill.Height, Is.InRange(5, 7));
    }

    /// <summary>
    /// Across the straight stem of an <c>l</c>, a row of the stroke holds two bands, each twice the radius wide
    /// (FreeType strokes both sides of a contour), so its coverage sums to about 4 x radius pixels.
    /// </summary>
    [Test]
    public void StrokeBandIsTwiceTheRadiusPerEdge()
    {
        var f = Noto();
        var ring = GodotGlyphRasterizer.RenderStroke(f, f.GlyphIndex('l'), 96, 2.5f);
        int row = ring.Height / 2;
        float sum = 0;
        for (int x = 0; x < ring.Width; x++) sum += ring.Alpha[row * ring.Width + x] / 255f;
        Assert.That(sum, Is.EqualTo(10f).Within(0.3f));
    }
}
