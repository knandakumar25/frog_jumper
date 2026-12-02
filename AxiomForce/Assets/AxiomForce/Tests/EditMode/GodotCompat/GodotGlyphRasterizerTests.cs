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
}
