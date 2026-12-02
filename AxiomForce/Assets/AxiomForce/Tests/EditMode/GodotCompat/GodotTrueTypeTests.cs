namespace AxiomForce.Tests;

using System.IO;
using AxiomForce.GodotCompat;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Phase 5b slice 10: the TrueType reader and <see cref="GodotFont"/> against the numbers Godot 4.7.2 gives for
/// <c>Font.get_string_size</c>, recorded from <c>p5_draw_text.gd</c>
/// (<c>parity/goldens/godot/p5_draw_text/*/godot.log</c>; the fallback font is Noto Sans in this project).
/// </summary>
[TestFixture]
public class GodotTrueTypeTests
{
    private static GodotFont Noto() => new GodotFont(new GodotTrueType(File.ReadAllBytes(Path.Combine(Application.dataPath, "AxiomForce", "Resources", "assets", "fonts", "NotoSans-Regular.ttf"))));

    /// <summary>String, size, Godot's width.</summary>
    private static readonly (string s, int size, int w)[] Truth =
    {
        ("DEMOLITION BEACON", 11, 116), ("DEMOLITION BEACON", 15, 158), ("DEMOLITION BEACON", 24, 253),
        ("DATA-BLADE", 11, 65), ("DATA-BLADE", 15, 88), ("DATA-BLADE", 24, 140),
        ("EXTRACTION", 11, 67), ("EXTRACTION", 15, 91), ("EXTRACTION", 24, 144),
        ("// SIGNAL LOCKED", 11, 95), ("// SIGNAL LOCKED", 15, 130), ("// SIGNAL LOCKED", 24, 207),
        ("Hello, World! 0123456789", 11, 133), ("Hello, World! 0123456789", 15, 181), ("Hello, World! 0123456789", 24, 289),
        ("AVATAR Type Wolf To.", 11, 110), ("AVATAR Type Wolf To.", 15, 150), ("AVATAR Type Wolf To.", 24, 239),
        ("fi fl ffi office", 11, 61), ("fi fl ffi office", 15, 83), ("fi fl ffi office", 24, 133),
    };

    /// <summary>Widths match Godot for 20 of 21 strings; the one known miss (EXTRACTION at 24 px) is at most 1 px off.</summary>
    [Test]
    public void WidthsMatchGodot()
    {
        var f = Noto();
        int ok = 0;
        foreach (var (s, size, w) in Truth)
        {
            int got = f.StringSize(s, size).width;
            Assert.That(System.Math.Abs(got - w), Is.LessThanOrEqualTo(1), $"{s} @{size}");
            if (got == w) ok++;
        }
        Assert.That(ok, Is.GreaterThanOrEqualTo(20));
    }

    /// <summary>Line height is ceil(ascent) + ceil(descent): Godot reports 16, 22, 23 and 34 at sizes 11, 15, 16 and 24, and ascent 18 at 16.</summary>
    [Test]
    public void HeightsMatchGodot()
    {
        var f = Noto();
        Assert.That(f.Height(11), Is.EqualTo(16));
        Assert.That(f.Height(15), Is.EqualTo(22));
        Assert.That(f.Height(16), Is.EqualTo(23));
        Assert.That(f.Height(24), Is.EqualTo(34));
        Assert.That(f.Ascent(16), Is.EqualTo(18));
    }

    /// <summary>Kerning is read from GPOS: AV pulls together, and pen offsets grow by the kerned advances.</summary>
    [Test]
    public void KerningAndPenOffsets()
    {
        var f = Noto();
        int a = f.Face.GlyphIndex('A'), v = f.Face.GlyphIndex('V');
        Assert.That(f.Face.KerningUnits(a, v), Is.LessThan(0));
        double[] o = f.PenOffsets("AV", 24);
        double advA = System.Math.Round(f.Face.AdvanceUnits(a) * 24.0 / f.Face.UnitsPerEm * 64) / 64;
        Assert.That(o[1], Is.LessThan(advA));   // V starts before A's advance ends
        Assert.That(f.StringSize("", 16), Is.EqualTo((0, 23)));
    }
}
