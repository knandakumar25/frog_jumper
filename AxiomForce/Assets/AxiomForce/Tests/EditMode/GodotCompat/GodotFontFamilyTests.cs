namespace AxiomForce.Tests;

using System.IO;
using System.Text;
using AxiomForce.GodotCompat;
using NUnit.Framework;
using UnityEngine;

/// <summary>Phase 5b slice 10: metrics of the other fonts the game loads, against Godot's own <c>get_string_size</c>, <c>get_height</c> and <c>get_ascent</c> (p5_draw_text.gd log).</summary>
[TestFixture]
public class GodotFontFamilyTests
{
    private const string Text = "AXIOM FORCE: Wolf To 0123 Hello";

    private static GodotFont Load(string file) => new GodotFont(new GodotTrueType(File.ReadAllBytes(Path.Combine(Application.dataPath, "AxiomForce", "Resources", "assets", "fonts", file + ".ttf"))));

    /// <summary>File, then (size, width, height, ascent) at 12, 18 and 28 px as Godot reports them.</summary>
    private static readonly (string file, (int size, int w, int h, int a)[] rows)[] Truth =
    {
        ("Orbitron-VariableFont", new[] { (12, 225, 16, 13), (18, 337, 24, 19), (28, 524, 36, 29) }),
        ("Rajdhani-Bold", new[] { (12, 160, 17, 12), (18, 240, 24, 17), (28, 374, 37, 27) }),
        ("Rajdhani-Medium", new[] { (12, 159, 17, 12), (18, 238, 24, 17), (28, 368, 37, 27) }),
        ("Rajdhani-Regular", new[] { (12, 158, 17, 12), (18, 237, 24, 17), (28, 367, 37, 27) }),
        ("ComicNeue-Regular", new[] { (12, 181, 14, 11), (18, 271, 22, 17), (28, 420, 33, 26) }),
        ("ComicNeue-Bold", new[] { (12, 180, 14, 11), (18, 270, 22, 17), (28, 421, 33, 26) }),
    };

    /// <summary>Heights and ascents are exact for every font; widths are exact for at least 14 of 18 and never more than 1 px off.</summary>
    [Test]
    public void FontsAgainstGodot()
    {
        var sb = new StringBuilder();
        int exact = 0;
        foreach (var (file, rows) in Truth)
        {
            var f = Load(file);
            foreach (var (size, w, h, a) in rows)
            {
                var got = f.StringSize(Text, size);
                bool ok = got.width == w;
                Assert.That(got.height, Is.EqualTo(h), file + " height @" + size);
                Assert.That(f.Ascent(size), Is.EqualTo(a), file + " ascent @" + size);
                Assert.That(System.Math.Abs(got.width - w), Is.LessThanOrEqualTo(1), file + " width @" + size);
                if (ok) exact++;
                sb.AppendLine($"{file} @{size}: godot w{w} h{h} a{a}  ours w{got.width} h{got.height} a{f.Ascent(size)} {(ok ? "ok" : "DIFF")}");
            }
        }
        Assert.That(exact, Is.GreaterThanOrEqualTo(14), sb.ToString());
    }
}
