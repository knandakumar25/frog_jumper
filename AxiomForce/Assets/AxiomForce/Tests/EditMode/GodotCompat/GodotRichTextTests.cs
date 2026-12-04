namespace AxiomForce.Tests;

using System.IO;
using AxiomForce.GodotCompat;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Phase 5b slice 12: <see cref="GodotBbcode"/> and <see cref="GodotRichTextLayout"/> against Godot's own
/// <c>RichTextLabel</c> numbers (the <c>RICH</c> lines of the p5_draw_rich.gd log). Pixels are gated by the p5_draw_rich job.
/// </summary>
[TestFixture]
public class GodotRichTextTests
{
    private const string Img = "res://assets/ui/input_prompts/xbox_series/";
    private const string Sentence = "Operative Wolf, the beacon is armed. Reach the extraction point before the grid locks down.";
    private static readonly string A = "[img height=22]" + Img + "face_south.png[/img]";
    private static readonly string B = "[img height=27]" + Img + "face_east.png[/img]";

    private static GodotFont Load(string file) => new GodotFont(new GodotTrueType(File.ReadAllBytes(Path.Combine(Application.dataPath, "AxiomForce", "Resources", "assets", "fonts", file + ".ttf"))));

    /// <summary>Lays out like InputGlyphText.CreateLabel (fit_content, WordSmart); every button image is 128 x 128.</summary>
    private static GodotRichTextLayoutResult Lay(string font, string text, int width, int size = 16, GodotHAlign h = GodotHAlign.Left) =>
        GodotRichTextLayout.Layout(Load(font), GodotBbcode.Parse(text), width, 0,
            new GodotRichTextSettings { FontSize = size, FitContent = true, HAlign = h }, _ => (128, 128));

    /// <summary>Line count, character count, content height and width, as Godot logs them.</summary>
    [TestCase("NotoSans-Regular", "plain", 400, 16, 1, 26, 23, 180)]
    [TestCase("NotoSans-Regular", "img_inline", 400, 16, 1, 15, 23, 130)]
    [TestCase("NotoSans-Regular", "img_wrap", 220, 20, 3, 49, 84, 206)]
    [TestCase("Orbitron-VariableFont", "center_img", 500, 20, 1, 16, 27, 236)]
    [TestCase("Rajdhani-Medium", "story", 600, 23, 4, 110, 120, 542)]
    [TestCase("NotoSans-Regular", "escapes", 400, 16, 1, 20, 23, 146)]
    [TestCase("Rajdhani-Medium", "typewriter", 500, 23, 2, 91, 60, 442)]
    [TestCase("NotoSans-Regular", "big_img", 600, 28, 1, 18, 39, 266)]
    [TestCase("NotoSans-Regular", "two_lines", 600, 18, 2, 34, 52, 182)]
    [TestCase("NotoSans-Regular", "help", 260, 16, 2, 30, 46, 214)]
    public void AgainstGodot(string font, string name, int width, int size, int lines, int chars, int ch, int cw)
    {
        string text = name switch
        {
            "plain" => "Plain rich text at sixteen",
            "img_inline" => "Press " + A + " to jump",
            "img_wrap" => "Hold [img height=27]" + Img + "trigger_left.png[/img] and press " + B + " to dash through the laser grid",
            "center_img" => "PRESS " + B + " TO START",
            "story" => "[center][color=#00FF00]LOS ANGELES, 2157[/color][/center]\n\n" + Sentence,
            "escapes" => "[lb]Q[rb] Quit  [lb]ESC[rb] Back",
            "typewriter" => Sentence,
            "big_img" => "Big [img height=38]" + Img + "face_north.png[/img] prompt at 28",
            "two_lines" => "First paragraph\nSecond paragraph " + A,
            _ => "Move [img height=22]" + Img + "stick_left_left.png[/img] Jump " + A + " Attack [img height=22]" + Img + "face_west.png[/img] Pause [img height=22]" + Img + "start.png[/img]",
        };
        var r = Lay(font, text, width, size);
        Assert.AreEqual(lines, r.LineCount, "lines");
        Assert.AreEqual(chars, r.CharacterCount, "chars");
        Assert.AreEqual(ch, r.ContentHeight, "content height");
        Assert.That(r.ContentWidth, Is.InRange(cw - 1, cw + 1), "content width");
        Assert.AreEqual(ch, r.Height, "fit_content height");
        Assert.AreEqual(1, r.MinWidth);
    }

    /// <summary>Parsed text: tags gone, escapes resolved, an image as a space, paragraphs joined by line breaks.</summary>
    [Test]
    public void ParsedText()
    {
        Assert.AreEqual("Press   to jump", GodotBbcode.ParsedText(GodotBbcode.Parse("Press " + A + " to jump")));
        Assert.AreEqual("[Q] Quit  [ESC] Back", GodotBbcode.ParsedText(GodotBbcode.Parse("[lb]Q[rb] Quit  [lb]ESC[rb] Back")));
        Assert.AreEqual("LOS\n\nNext", GodotBbcode.ParsedText(GodotBbcode.Parse("[center][color=#00FF00]LOS[/color][/center]\n\nNext")));
        Assert.AreEqual("[wave]x[/wave]", GodotBbcode.ParsedText(GodotBbcode.Parse("[wave]x[/wave]")), "unknown tags stay as text");
        Assert.AreEqual("[b]", GodotBbcode.ParsedText(GodotBbcode.Parse("[b]", bbcode: false)));
    }

    /// <summary>Colour and alignment tags reach the right paragraph and run; hex colours parse in all three lengths.</summary>
    [Test]
    public void ColourAndCenter()
    {
        var paras = GodotBbcode.Parse("[center][color=#00FF00]LOS[/color][/center]\n\nNext");
        Assert.AreEqual(3, paras.Count);
        Assert.AreEqual(GodotHAlign.Center, paras[0].Align);
        Assert.IsNull(paras[2].Align);
        // CanvasColor channels are 0..1 floats; a hex channel is its byte divided by 255, as Godot's Color does.
        Assert.AreEqual(1f, paras[0].Elements[0].Color!.Value.G);
        Assert.IsNull(paras[2].Elements[0].Color);
        Assert.IsTrue(GodotBbcode.TryHex("#0F0", out var c3) && c3.G == 1f && c3.R == 0f && c3.A == 1f);
        Assert.IsTrue(GodotBbcode.TryHex("11223380", out var c8) && c8.R == 0x11 / 255f && c8.A == 0x80 / 255f);
    }

    /// <summary>
    /// Images are centred on the text's middle and a line is as tall as its tallest item; a typewriter keeps the full
    /// layout (the run that holds "extraction" starts on line 2, where the whole word wraps).
    /// </summary>
    [Test]
    public void ImagesAndTypewriter()
    {
        var f = Load("NotoSans-Regular");
        var r = Lay("NotoSans-Regular", "Big [img height=38]" + Img + "face_north.png[/img] prompt at 28", 600, 28);
        var img = r.Images[0];
        double baseline = r.Runs[0].Baseline;
        Assert.AreEqual(38, img.Width);
        Assert.AreEqual(baseline + (f.Descent(28) - f.Ascent(28)) / 2.0 - 19, img.Y, 1e-9);
        Assert.AreEqual(4, img.Char);

        var t = Lay("Rajdhani-Medium", Sentence, 500, 23);
        var second = t.Runs[1];
        StringAssert.StartsWith("extraction", second.Text);
        Assert.AreEqual(t.Runs[0].Baseline + 30, second.Baseline, 1e-9);
    }
}
