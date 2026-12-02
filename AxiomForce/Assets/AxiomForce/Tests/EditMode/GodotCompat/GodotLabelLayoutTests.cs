namespace AxiomForce.Tests;

using System.IO;
using AxiomForce.GodotCompat;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Phase 5b slice 11: <see cref="GodotLabelLayout"/> against Godot's own <c>Label.get_line_count</c> and
/// <c>get_minimum_size</c> (the <c>LABEL</c> lines of the p5_draw_label.gd log). Pixels are gated by the p5_draw_label job.
/// </summary>
[TestFixture]
public class GodotLabelLayoutTests
{
    private const string Sentence = "Operative Wolf, the beacon is armed. Reach the extraction point before the grid locks down.";

    private static GodotFont Load(string file) => new GodotFont(new GodotTrueType(File.ReadAllBytes(Path.Combine(Application.dataPath, "AxiomForce", "Resources", "assets", "fonts", file + ".ttf"))));

    private static GodotLabelLayoutResult Lay(string font, string text, int w, int h, int size = 16, GodotAutowrap wrap = GodotAutowrap.Off,
        GodotOverrun trim = GodotOverrun.NoTrimming, bool upper = false) =>
        GodotLabelLayout.Layout(Load(font), text, w, h, new GodotLabelSettings { FontSize = size, Autowrap = wrap, Overrun = trim, Uppercase = upper });

    /// <summary>Minimum sizes and line counts of the plain (non-wrapping) labels, as Godot reports them.</summary>
    [TestCase("NotoSans-Regular", "Plain label, default theme", 16, 192, 23)]
    [TestCase("NotoSans-Regular", "LEFT", 16, 35, 23)]
    [TestCase("NotoSans-Regular", "CENTER", 16, 59, 23)]
    [TestCase("NotoSans-Regular", "RIGHT", 16, 48, 23)]
    [TestCase("NotoSans-Regular", "V CENTER", 16, 73, 23)]
    [TestCase("NotoSans-Regular", "Size 28 amber", 28, 185, 39)]
    [TestCase("NotoSans-Regular", "Shadowed text", 22, 153, 31)]
    [TestCase("NotoSans-Regular", "Half transparent", 20, 154, 28)]
    [TestCase("NotoSans-Regular", "Small 11 px label text", 11, 110, 16)]
    [TestCase("Rajdhani-Bold", "RAJDHANI BOLD 28", 28, 217, 37)]
    [TestCase("Orbitron-VariableFont", "ORBITRON CENTER", 22, 242, 29)]
    [TestCase("Rajdhani-Medium", "Rajdhani Medium right aligned", 20, 248, 26)]
    public void PlainMinimumSize(string font, string text, int size, int w, int h)
    {
        var r = Lay(font, text, 0, 0, size);
        Assert.AreEqual(1, r.LineCount);
        Assert.AreEqual(w, r.MinWidth, "width");
        Assert.AreEqual(h, r.MinHeight, "height");
    }

    /// <summary>Hard line breaks add the font height plus 3 px of line spacing per line; uppercase is measured after the change.</summary>
    [Test]
    public void LineBreaksAndUppercase()
    {
        var multi = Lay("NotoSans-Regular", "First line\nSecond line here\nThird", 0, 0);
        Assert.AreEqual(3, multi.LineCount);
        Assert.AreEqual(125, multi.MinWidth);
        Assert.AreEqual(75, multi.MinHeight);
        Assert.AreEqual(84, Lay("NotoSans-Regular", "ONE\nTWO LINES\nTHREE", 260, 100).MinWidth);
        var up = Lay("NotoSans-Regular", "uppercase me, please", 0, 0, upper: true);
        Assert.AreEqual("UPPERCASE ME, PLEASE", up.Lines[0].Text);
        Assert.AreEqual(179, up.MinWidth);
    }

    /// <summary>Wrapping labels report width 1 and Godot's line counts; the lines are the ones seen in the golden frame.</summary>
    [Test]
    public void WrappingAgainstGodot()
    {
        var word = Lay("NotoSans-Regular", Sentence, 260, 0, wrap: GodotAutowrap.Word);
        Assert.AreEqual(3, word.LineCount);
        Assert.AreEqual(1, word.MinWidth);
        Assert.AreEqual(75, word.MinHeight);
        Assert.AreEqual("Operative Wolf, the beacon is", word.Lines[0].Text);
        Assert.AreEqual("armed. Reach the extraction point", word.Lines[1].Text);
        Assert.AreEqual("before the grid locks down.", word.Lines[2].Text);

        var smart = Lay("NotoSans-Regular", "Unbreakablesuperlongword and more", 120, 0, wrap: GodotAutowrap.WordSmart);
        CollectionAssert.AreEqual(new[] { "Unbreakablesu", "perlongword", "and more" }, smart.Lines.ConvertAll(l => l.Text));

        var comic = Lay("ComicNeue-Bold", Sentence, 330, 0, 18, GodotAutowrap.WordSmart);
        Assert.AreEqual(3, comic.LineCount);
        Assert.AreEqual(72, comic.MinHeight);
        Assert.AreEqual("Operative Wolf, the beacon is armed.", comic.Lines[0].Text);
        Assert.AreEqual("Reach the extraction point before the", comic.Lines[1].Text);   // the space after "grid" does not fit

        var small = Lay("NotoSans-Regular", Sentence, 200, 0, 12, GodotAutowrap.Word);
        Assert.AreEqual(3, small.LineCount);
        Assert.AreEqual(57, small.MinHeight);
        Assert.AreEqual("Operative Wolf, the beacon is", small.Lines[0].Text);
    }

    /// <summary>TrimEllipsis keeps the longest prefix that leaves room for the ellipsis; the label reports width 1.</summary>
    [Test]
    public void EllipsisAgainstGodot()
    {
        var r = Lay("NotoSans-Regular", "THIS TEXT IS TOO LONG TO FIT", 170, 30, trim: GodotOverrun.TrimEllipsis);
        Assert.AreEqual("THIS TEXT IS TOO LO…", r.Lines[0].Text);
        Assert.AreEqual(1, r.MinWidth);
        Assert.AreEqual(23, r.MinHeight);
        Assert.AreEqual("short", Lay("NotoSans-Regular", "short", 170, 30, trim: GodotOverrun.TrimEllipsis).Lines[0].Text);
    }

    /// <summary>Alignment: integer halves of the slack, baseline at top plus ascent.</summary>
    [Test]
    public void Alignment()
    {
        var f = Load("NotoSans-Regular");
        var r = GodotLabelLayout.Layout(f, "ONE\nTWO LINES\nTHREE", 260, 100, new GodotLabelSettings { HAlign = GodotHAlign.Center, VAlign = GodotVAlign.Center });
        int top = (100 - 75) / 2;
        Assert.AreEqual(top + f.Ascent(16), r.Lines[0].Baseline);
        Assert.AreEqual(top + 26 + f.Ascent(16), r.Lines[1].Baseline);
        Assert.AreEqual((260 - r.Lines[1].Width) / 2, r.Lines[1].X);
        var right = GodotLabelLayout.Layout(f, "RIGHT", 300, 40, new GodotLabelSettings { HAlign = GodotHAlign.Right });
        Assert.AreEqual(300 - 48, right.Lines[0].X);
        Assert.AreEqual(f.Ascent(16), right.Lines[0].Baseline);
    }
}
