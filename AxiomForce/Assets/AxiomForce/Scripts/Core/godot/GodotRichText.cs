using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AxiomForce.GodotCompat
{
    /// <summary>One item of rich text: a character, or an inline image that counts as one character.</summary>
    public readonly struct GodotRichElement
    {
        /// <summary>The character (unused for an image).</summary>
        public readonly char Char;

        /// <summary>The image's <c>res://</c> path, or null for a character.</summary>
        public readonly string? Image;

        /// <summary>The <c>[img]</c> tag's width and height in pixels (0 = not given).</summary>
        public readonly int ImageWidth, ImageHeight;

        /// <summary>The <c>[color]</c> in force, or null for the label's default colour.</summary>
        public readonly CanvasColor? Color;

        /// <summary>A character.</summary>
        public GodotRichElement(char c, CanvasColor? color) { Char = c; Image = null; ImageWidth = 0; ImageHeight = 0; Color = color; }

        /// <summary>An inline image.</summary>
        public GodotRichElement(string image, int width, int height, CanvasColor? color) { Char = '￼'; Image = image; ImageWidth = width; ImageHeight = height; Color = color; }
    }

    /// <summary>A paragraph of rich text (text between line breaks) and the alignment a tag gave it.</summary>
    public sealed class GodotRichParagraph
    {
        /// <summary>The paragraph's items in order.</summary>
        public readonly List<GodotRichElement> Elements = new List<GodotRichElement>();

        /// <summary>Alignment from <c>[center]</c>, <c>[left]</c> or <c>[right]</c>, or null for the label's own.</summary>
        public GodotHAlign? Align;
    }

    /// <summary>
    /// Parses the BBCode subset the game produces into paragraphs, as Godot 4.7.2's <c>RichTextLabel</c> does:
    /// <c>[img]</c> (with <c>width=</c> and <c>height=</c>), <c>[color=#hex]</c>, <c>[center]</c>, <c>[left]</c>, <c>[right]</c>
    /// and the <c>[lb]</c> and <c>[rb]</c> escapes. A tag it does not know is kept as literal text, as Godot shows it.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 12. The game's BBCode comes from <c>InputGlyphText.ToBbcode</c> (button images, escaped brackets)
    /// and the story intro (<c>[center][color=#00FF00]</c>); the translation files carry no tags. Effects
    /// (<c>[wave]</c> and others), tables, fonts and <c>[url]</c> are not used and not supported.
    /// </remarks>
    public static class GodotBbcode
    {
        /// <summary>Parses <paramref name="text"/>; with <paramref name="bbcode"/> false every character is literal.</summary>
        public static List<GodotRichParagraph> Parse(string text, bool bbcode = true)
        {
            var paras = new List<GodotRichParagraph> { new GodotRichParagraph() };
            var colors = new Stack<CanvasColor>();
            var aligns = new Stack<GodotHAlign>();
            CanvasColor? Color() => colors.Count > 0 ? colors.Peek() : (CanvasColor?)null;
            void Add(GodotRichElement e)
            {
                var p = paras[paras.Count - 1];
                if (p.Elements.Count == 0 && aligns.Count > 0) p.Align = aligns.Peek();   // a paragraph takes the alignment in force where it starts
                p.Elements.Add(e);
            }

            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '\n') { paras.Add(new GodotRichParagraph { Align = aligns.Count > 0 ? aligns.Peek() : (GodotHAlign?)null }); i++; continue; }
                if (c == '\r') { i++; continue; }
                int close = bbcode && c == '[' ? text.IndexOf(']', i + 1) : -1;
                if (close < 0) { Add(new GodotRichElement(c, Color())); i++; continue; }

                string tag = text.Substring(i + 1, close - i - 1);
                string name = tag.Split(' ', '=')[0];
                bool known = true;
                switch (name)
                {
                    case "lb": Add(new GodotRichElement('[', Color())); break;
                    case "rb": Add(new GodotRichElement(']', Color())); break;
                    case "center": aligns.Push(GodotHAlign.Center); break;
                    case "left": aligns.Push(GodotHAlign.Left); break;
                    case "right": aligns.Push(GodotHAlign.Right); break;
                    case "/center": case "/left": case "/right": if (aligns.Count > 0) aligns.Pop(); break;
                    case "color":
                        if (tag.Length > 6 && TryHex(tag.Substring(6), out CanvasColor col)) colors.Push(col);
                        else known = false;
                        break;
                    case "/color": if (colors.Count > 0) colors.Pop(); break;
                    case "img":
                    {
                        int end = text.IndexOf("[/img]", close + 1, StringComparison.Ordinal);
                        if (end < 0) { known = false; break; }
                        Add(new GodotRichElement(text.Substring(close + 1, end - close - 1), Param(tag, "width"), Param(tag, "height"), Color()));
                        i = end + 6;
                        continue;
                    }
                    default: known = false; break;
                }
                if (!known) { Add(new GodotRichElement('[', Color())); i++; continue; }   // shown as typed; the rest follows as text
                i = close + 1;
            }
            return paras;
        }

        /// <summary>Godot <c>get_parsed_text</c>: the text without tags, an image as a space, paragraphs joined by line breaks.</summary>
        public static string ParsedText(List<GodotRichParagraph> paras)
        {
            var sb = new StringBuilder();
            for (int p = 0; p < paras.Count; p++)
            {
                if (p > 0) sb.Append('\n');
                foreach (var e in paras[p].Elements) sb.Append(e.Image != null ? ' ' : e.Char);
            }
            return sb.ToString();
        }

        /// <summary>Godot <c>get_total_character_count</c>: one per character, image and line break.</summary>
        public static int CharacterCount(List<GodotRichParagraph> paras)
        {
            int n = paras.Count - 1;
            foreach (var p in paras) n += p.Elements.Count;
            return n;
        }

        /// <summary>An integer <c>key=value</c> parameter of a tag, or 0.</summary>
        private static int Param(string tag, string key)
        {
            foreach (string part in tag.Split(' '))
                if (part.StartsWith(key + "=", StringComparison.Ordinal) && int.TryParse(part.Substring(key.Length + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                    return v;
            return 0;
        }

        /// <summary>Reads <c>#RGB</c>, <c>#RRGGBB</c> or <c>#RRGGBBAA</c> (the <c>#</c> is optional).</summary>
        public static bool TryHex(string s, out CanvasColor color)
        {
            color = default;
            if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length == 3) s = new string(new[] { s[0], s[0], s[1], s[1], s[2], s[2] });
            if ((s.Length != 6 && s.Length != 8) || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v)) return false;
            if (s.Length == 6) v = (v << 8) | 0xFF;
            color = new CanvasColor((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
            return true;
        }
    }

    /// <summary>A run of characters on one line, drawn with one colour.</summary>
    public readonly struct GodotRichRun
    {
        /// <summary>The characters.</summary>
        public readonly string Text;
        /// <summary>Pen start relative to the label's left edge (fractional; glyphs round it as <c>draw_string</c> does).</summary>
        public readonly double X;
        /// <summary>Baseline relative to the label's top edge.</summary>
        public readonly double Baseline;
        /// <summary>The run's colour, or null for the label's default colour.</summary>
        public readonly CanvasColor? Color;
        /// <summary>Character index (as <c>visible_characters</c> counts) of the run's first character.</summary>
        public readonly int FirstChar;

        /// <summary>Creates a run.</summary>
        public GodotRichRun(string text, double x, double baseline, CanvasColor? color, int firstChar) { Text = text; X = x; Baseline = baseline; Color = color; FirstChar = firstChar; }
    }

    /// <summary>An inline image placed on a line.</summary>
    public readonly struct GodotRichImage
    {
        /// <summary>The image's <c>res://</c> path.</summary>
        public readonly string Path;
        /// <summary>Top-left corner relative to the label's top-left corner, and size, in pixels.</summary>
        public readonly double X, Y, Width, Height;
        /// <summary>The <c>[color]</c> in force (Godot modulates the image with it), or null.</summary>
        public readonly CanvasColor? Color;
        /// <summary>Character index of the image.</summary>
        public readonly int Char;

        /// <summary>Creates a placed image.</summary>
        public GodotRichImage(string path, double x, double y, double w, double h, CanvasColor? color, int ch) { Path = path; X = x; Y = y; Width = w; Height = h; Color = color; Char = ch; }
    }

    /// <summary>The settings a <c>RichTextLabel</c> lays out with (Godot's defaults unless set).</summary>
    public sealed class GodotRichTextSettings
    {
        /// <summary>Theme <c>normal_font_size</c> (default theme: 16).</summary>
        public int FontSize = 16;
        /// <summary><c>horizontal_alignment</c>, for paragraphs without an alignment tag.</summary>
        public GodotHAlign HAlign = GodotHAlign.Left;
        /// <summary><c>vertical_alignment</c> (matters only when the content is shorter than the label).</summary>
        public GodotVAlign VAlign = GodotVAlign.Top;
        /// <summary><c>autowrap_mode</c> (RichTextLabel's default is WordSmart).</summary>
        public GodotAutowrap Autowrap = GodotAutowrap.WordSmart;
        /// <summary><c>fit_content</c>: the label's height becomes the content height.</summary>
        public bool FitContent;
    }

    /// <summary>The laid-out label: text runs, images, and the numbers Godot reports.</summary>
    public sealed class GodotRichTextLayoutResult
    {
        /// <summary>Text runs in drawing order.</summary>
        public readonly List<GodotRichRun> Runs = new List<GodotRichRun>();
        /// <summary>Images in drawing order.</summary>
        public readonly List<GodotRichImage> Images = new List<GodotRichImage>();
        /// <summary>Godot <c>get_line_count</c>.</summary>
        public int LineCount;
        /// <summary>Godot <c>get_content_height</c> and <c>get_content_width</c>.</summary>
        public int ContentHeight, ContentWidth;
        /// <summary>Godot <c>get_total_character_count</c>.</summary>
        public int CharacterCount;
        /// <summary>Godot <c>get_parsed_text</c>.</summary>
        public string ParsedText = "";
        /// <summary>The label's size after <c>fit_content</c> and its minimum size are applied.</summary>
        public int Width, Height;
        /// <summary>Godot <c>get_minimum_size</c>: (1, content height) with <c>fit_content</c>, else (1, 0).</summary>
        public int MinWidth, MinHeight;
    }

    /// <summary>
    /// Lays out Godot 4.7.2 <c>RichTextLabel</c> content (from <see cref="GodotBbcode"/>) with one font and no engine types.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 12. Rules measured against Godot (<c>p5_draw_rich</c> log and frames): no space between lines (the
    /// theme's <c>line_separation</c> is 0, unlike Label's 3); an image is centred on the text's middle
    /// (<c>(descent - ascent) / 2</c> below the baseline), so a line is as tall as the font or as its tallest image,
    /// whichever is more; an image of the given height takes the width that keeps its aspect; images, characters and
    /// line breaks each count as one character; <c>visible_characters</c> hides characters but keeps the full layout (a
    /// half-typed word stays on the line the whole word wraps to). Wrapping is Label's (<see cref="GodotLabelLayout.WrapRanges"/>),
    /// with an image as an unbreakable item. Kerning is not applied across an image or a colour change.
    /// </remarks>
    public static class GodotRichTextLayout
    {
        /// <summary>
        /// Lays out <paramref name="paras"/> in a label of <paramref name="width"/> x <paramref name="height"/> pixels.
        /// <paramref name="imageSize"/> gives an image's pixel size from its path (0 x 0 when it is missing).
        /// </summary>
        public static GodotRichTextLayoutResult Layout(GodotFont font, List<GodotRichParagraph> paras, int width, int height, GodotRichTextSettings s, Func<string, (int w, int h)> imageSize)
        {
            int size = s.FontSize;
            double asc = font.Ascent(size), desc = font.Descent(size);
            var r = new GodotRichTextLayoutResult
            {
                CharacterCount = GodotBbcode.CharacterCount(paras),
                ParsedText = GodotBbcode.ParsedText(paras),
            };

            // 1. Break every paragraph into lines and measure them.
            var lines = new List<(GodotRichParagraph p, double[] pen, int[] chars, int start, int end, double w, double la, double ld)>();
            int charBase = 0;
            foreach (var p in paras)
            {
                int n = p.Elements.Count;
                var proxy = new StringBuilder(n);
                var pen = new double[n + 1];
                var chars = new int[n];
                int i = 0;
                double x = 0;
                while (i < n)
                {
                    var e = p.Elements[i];
                    if (e.Image != null)
                    {
                        pen[i] = x;
                        x += ImageBox(e, imageSize).w;
                        proxy.Append('￼');
                        chars[i] = charBase + i;
                        i++;
                        continue;
                    }
                    // A run of characters with one colour: kerning applies inside it.
                    int j = i;
                    var sb = new StringBuilder();
                    while (j < n && p.Elements[j].Image == null && Same(p.Elements[j].Color, e.Color)) sb.Append(p.Elements[j++].Char);
                    double[] off = font.PenOffsets(sb.ToString(), size);
                    for (int k = i; k < j; k++) { pen[k] = x + off[k - i]; chars[k] = charBase + k; }
                    x += off[j - i];
                    proxy.Append(sb);
                    i = j;
                }
                pen[n] = x;
                charBase += n + 1;   // the line break after the paragraph counts as a character

                var ranges = s.Autowrap != GodotAutowrap.Off && width > 0
                    ? GodotLabelLayout.WrapRanges(proxy.ToString(), pen, width, s.Autowrap)
                    : new List<(int, int)> { (0, n) };
                foreach (var (start, end0) in ranges)
                {
                    int end = end0;
                    while (end > start && p.Elements[end - 1].Image == null && p.Elements[end - 1].Char == ' ') end--;
                    double la = asc, ld = desc;
                    for (int k = start; k < end; k++)
                    {
                        if (p.Elements[k].Image == null) continue;
                        double h = ImageBox(p.Elements[k], imageSize).h;
                        la = Math.Max(la, h / 2 + (asc - desc) / 2);
                        ld = Math.Max(ld, h / 2 + (desc - asc) / 2);
                    }
                    lines.Add((p, pen, chars, start, end, pen[end] - pen[start], la, ld));
                }
            }

            // 2. Sizes.
            double contentH = 0, contentW = 0;
            foreach (var l in lines) { contentH += l.la + l.ld; contentW = Math.Max(contentW, l.w); }
            r.LineCount = lines.Count;
            r.ContentHeight = (int)Math.Ceiling(contentH - 1e-9);
            r.ContentWidth = (int)Math.Ceiling(contentW - 1e-9);
            r.MinWidth = 1;
            r.MinHeight = s.FitContent ? r.ContentHeight : 0;
            r.Width = Math.Max(width, r.MinWidth);
            r.Height = s.FitContent ? r.ContentHeight : Math.Max(height, r.MinHeight);

            // 3. Placement.
            double top = s.VAlign switch
            {
                GodotVAlign.Center => Math.Floor((r.Height - contentH) / 2),
                GodotVAlign.Bottom => r.Height - contentH,
                _ => 0,
            };
            foreach (var l in lines)
            {
                GodotHAlign align = l.p.Align ?? s.HAlign;
                int lw = (int)Math.Ceiling(l.w - 1e-9);
                double lx = align switch
                {
                    GodotHAlign.Center => Math.Floor((r.Width - lw) / 2.0),
                    GodotHAlign.Right => r.Width - lw,
                    _ => 0,
                };
                double baseline = top + l.la;
                int k = l.start;
                while (k < l.end)
                {
                    var e = l.p.Elements[k];
                    double x = lx + l.pen[k] - l.pen[l.start];
                    if (e.Image != null)
                    {
                        var (w, h) = ImageBox(e, imageSize);
                        r.Images.Add(new GodotRichImage(e.Image, x, baseline + (desc - asc) / 2 - h / 2, w, h, e.Color, l.chars[k]));
                        k++;
                        continue;
                    }
                    int j = k;
                    var sb = new StringBuilder();
                    while (j < l.end && l.p.Elements[j].Image == null && Same(l.p.Elements[j].Color, e.Color)) sb.Append(l.p.Elements[j++].Char);
                    r.Runs.Add(new GodotRichRun(sb.ToString(), x, baseline, e.Color, l.chars[k]));
                    k = j;
                }
                top += l.la + l.ld;
            }
            return r;
        }

        /// <summary>An image's drawn size: the tag's width and height, a missing one from the image's aspect, else the image's own size.</summary>
        private static (double w, double h) ImageBox(GodotRichElement e, Func<string, (int w, int h)> imageSize)
        {
            var (tw, th) = imageSize(e.Image!);
            double w = e.ImageWidth, h = e.ImageHeight;
            if (w <= 0 && h <= 0) { w = tw; h = th; }
            else if (w <= 0) w = th > 0 ? Math.Floor(tw * h / th) : h;
            else if (h <= 0) h = tw > 0 ? Math.Floor(th * w / tw) : w;
            return (w, h);
        }

        /// <summary>True when two optional colours are the same.</summary>
        private static bool Same(CanvasColor? a, CanvasColor? b) =>
            a.HasValue == b.HasValue && (!a.HasValue || (a.Value.R == b!.Value.R && a.Value.G == b.Value.G && a.Value.B == b.Value.B && a.Value.A == b.Value.A));
    }
}
