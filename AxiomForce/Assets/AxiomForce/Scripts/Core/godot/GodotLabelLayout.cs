using System;
using System.Collections.Generic;
using AxiomForce.GodotCompat;

namespace AxiomForce
{
    /// <summary>Godot <c>HorizontalAlignment</c> for <c>draw_string</c> and <c>Label</c> (Fill is drawn as Left).</summary>
    public enum GodotHAlign { Left, Center, Right, Fill }

    /// <summary>Godot <c>VerticalAlignment</c> for <c>Label</c> (Fill is laid out as Top).</summary>
    public enum GodotVAlign { Top, Center, Bottom, Fill }

    /// <summary>Godot <c>TextServer.AutowrapMode</c>.</summary>
    public enum GodotAutowrap { Off, Arbitrary, Word, WordSmart }

    /// <summary>Godot <c>TextServer.OverrunBehavior</c> (only <see cref="NoTrimming"/>, <see cref="TrimChar"/> and <see cref="TrimEllipsis"/> are laid out; the word variants trim like their character variants).</summary>
    public enum GodotOverrun { NoTrimming, TrimChar, TrimWord, TrimEllipsis, TrimWordEllipsis }
}

namespace AxiomForce.GodotCompat
{
    /// <summary>One laid-out line of a label: its text and where its baseline starts, relative to the label's top-left corner.</summary>
    public readonly struct GodotLabelLine
    {
        /// <summary>The characters drawn on this line (wrapping spaces removed, ellipsis added).</summary>
        public readonly string Text;

        /// <summary>Left end of the baseline, in Godot pixels from the label's left edge.</summary>
        public readonly int X;

        /// <summary>Baseline, in Godot pixels from the label's top edge.</summary>
        public readonly int Baseline;

        /// <summary>The line's width in whole pixels (ceiling of the pen end, as <see cref="GodotFont.StringSize"/>).</summary>
        public readonly int Width;

        /// <summary>Creates a line.</summary>
        public GodotLabelLine(string text, int x, int baseline, int width) { Text = text; X = x; Baseline = baseline; Width = width; }
    }

    /// <summary>The settings a <c>Label</c> lays out with; the defaults are Godot's default theme and property defaults.</summary>
    public sealed class GodotLabelSettings
    {
        /// <summary>Theme <c>font_size</c> (default theme: 16).</summary>
        public int FontSize = 16;

        /// <summary>Theme constant <c>line_spacing</c>: extra pixels between lines (default theme: 3).</summary>
        public int LineSpacing = 3;

        /// <summary><c>horizontal_alignment</c>.</summary>
        public GodotHAlign HAlign = GodotHAlign.Left;

        /// <summary><c>vertical_alignment</c>.</summary>
        public GodotVAlign VAlign = GodotVAlign.Top;

        /// <summary><c>autowrap_mode</c>.</summary>
        public GodotAutowrap Autowrap = GodotAutowrap.Off;

        /// <summary><c>text_overrun_behavior</c>.</summary>
        public GodotOverrun Overrun = GodotOverrun.NoTrimming;

        /// <summary><c>uppercase</c>.</summary>
        public bool Uppercase;
    }

    /// <summary>The result of laying out a label: its lines and the size Godot reports for it.</summary>
    public sealed class GodotLabelLayoutResult
    {
        /// <summary>Lines in drawing order, top to bottom.</summary>
        public readonly List<GodotLabelLine> Lines = new List<GodotLabelLine>();

        /// <summary>Godot <c>get_minimum_size</c>: (1, content height) for wrapping or trimming labels, otherwise the widest line.</summary>
        public int MinWidth, MinHeight;

        /// <summary>The size the label ends up with: the size asked for, grown to the minimum size (Godot <c>Control.size</c>).</summary>
        public int Width, Height;

        /// <summary>Godot <c>get_line_count</c>.</summary>
        public int LineCount => Lines.Count;
    }

    /// <summary>
    /// Lays out the text of a Godot 4.7.2 <c>Label</c> with one TrueType font and no engine types: hard line breaks,
    /// autowrap, overrun trimming with an ellipsis, uppercase, minimum size, and horizontal and vertical alignment.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 11. Rules measured against Godot (<c>p5_draw_label</c> log and frames, Noto Sans, Rajdhani, Orbitron
    /// and Comic Neue): every line is <see cref="GodotFont.Height"/> tall and lines are <see cref="GodotLabelSettings.LineSpacing"/>
    /// apart (3 lines of Noto Sans 16 = 3 x 23 + 2 x 3 = 75); a label that wraps or trims reports a minimum width of 1;
    /// a size smaller than the minimum is grown to it. Wrapping is greedy: a line ends at the last break opportunity
    /// (after spaces, after a hyphen) whose text, including the spaces before it, still fits the width (the spaces are
    /// then dropped from the line); <see cref="GodotAutowrap.WordSmart"/>
    /// splits a word that does not fit on a line of its own at the last character that fits, <see cref="GodotAutowrap.Word"/>
    /// lets it overflow. Godot breaks lines with ICU, which has more break opportunities (for example after some
    /// punctuation in CJK text); the game's English and Latin-script strings only break at spaces and hyphens.
    /// Not covered: <c>max_lines_visible</c>, <c>lines_skipped</c>, <c>visible_characters</c>, justification (Fill),
    /// tab stops, the theme's <c>normal</c> stylebox margins (the default is empty) and right-to-left text.
    /// </remarks>
    public static class GodotLabelLayout
    {
        /// <summary>
        /// Lays out <paramref name="text"/> for a label of the requested <paramref name="width"/> and <paramref name="height"/>
        /// (0 = no size set, so the label takes its minimum size).
        /// </summary>
        public static GodotLabelLayoutResult Layout(GodotFont font, string text, int width, int height, GodotLabelSettings s)
        {
            int size = s.FontSize;
            if (s.Uppercase) text = text.ToUpperInvariant();
            bool wraps = s.Autowrap != GodotAutowrap.Off;

            // 1. Split into lines: hard breaks, then autowrap inside the width.
            var raw = new List<string>();
            foreach (string para in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (wraps && width > 0) raw.AddRange(Wrap(font, para, width, size, s.Autowrap));
                else raw.Add(para);
            }

            // 2. Overrun trimming only applies to a label that does not wrap, inside its width.
            if (!wraps && s.Overrun != GodotOverrun.NoTrimming && width > 0)
                for (int i = 0; i < raw.Count; i++) raw[i] = Trim(font, raw[i], width, size, s.Overrun);

            // 3. Sizes. Content height is every line's font height plus the spacing between lines.
            int fontH = font.Height(size), ascent = font.Ascent(size);
            int count = raw.Count;
            int contentH = count * fontH + (count - 1) * s.LineSpacing;
            var widths = new int[count];
            int widest = 0;
            for (int i = 0; i < count; i++) { widths[i] = font.StringSize(raw[i], size).width; widest = Math.Max(widest, widths[i]); }

            var r = new GodotLabelLayoutResult
            {
                MinWidth = wraps || s.Overrun != GodotOverrun.NoTrimming ? 1 : widest,
                MinHeight = contentH,
            };
            r.Width = Math.Max(width, r.MinWidth);
            r.Height = Math.Max(height, r.MinHeight);

            // 4. Placement. Godot divides in integers here, so a half pixel of slack goes below or to the right.
            int top = s.VAlign switch
            {
                GodotVAlign.Center => (r.Height - contentH) / 2,
                GodotVAlign.Bottom => r.Height - contentH,
                _ => 0,
            };
            for (int i = 0; i < count; i++)
            {
                int x = s.HAlign switch
                {
                    GodotHAlign.Center => (r.Width - widths[i]) / 2,
                    GodotHAlign.Right => r.Width - widths[i],
                    _ => 0,
                };
                r.Lines.Add(new GodotLabelLine(raw[i], x, top + i * (fontH + s.LineSpacing) + ascent, widths[i]));
            }
            return r;
        }

        /// <summary>
        /// Greedy line breaking of one paragraph inside <paramref name="width"/> pixels. Spaces at the end of a line count
        /// while deciding whether it fits, then are dropped (Godot's default <c>autowrap_trim_flags</c>), and spaces at the
        /// start of the next line are skipped.
        /// </summary>
        public static List<string> Wrap(GodotFont font, string para, int width, int size, GodotAutowrap mode)
        {
            var lines = new List<string>();
            foreach (var (start, end) in WrapRanges(para, font.PenOffsets(para, size), width, mode))
                lines.Add(para.Substring(start, end - start).TrimEnd(' '));
            return lines;
        }

        /// <summary>
        /// The line breaking behind <see cref="Wrap"/>, on any pen positions: <paramref name="pen"/>[i] is where item
        /// <c>i</c> of <paramref name="para"/> starts and <paramref name="pen"/>[n] where the paragraph ends. Returns each
        /// line as [start, end) item indices, trailing spaces included (callers trim them). RichTextLabel passes a string
        /// with one placeholder character per inline image, so an image is an unbreakable item of its own width.
        /// </summary>
        public static List<(int start, int end)> WrapRanges(string para, double[] pen, int width, GodotAutowrap mode)
        {
            var lines = new List<(int start, int end)>();
            int n = para.Length;
            int start = 0;
            while (start < n)
            {
                int end = start, lastFit = -1;
                if (mode == GodotAutowrap.Arbitrary)
                {
                    // Character by character: the longest run that fits, at least one character.
                    end = start + 1;
                    while (end < n && Fits(pen, para, start, end + 1, width)) end++;
                    lines.Add((start, end));
                    start = SkipSpaces(para, end);
                    continue;
                }
                // Walk the break opportunities; remember the last one whose line fits.
                for (int b = NextBreak(para, start); ; b = NextBreak(para, b))
                {
                    if (Fits(pen, para, start, b, width)) lastFit = b;
                    else break;
                    if (b >= n) break;
                }
                if (lastFit > start) end = lastFit;
                else
                {
                    // The first word alone is too wide for the line.
                    int wordEnd = NextBreak(para, start);
                    if (mode == GodotAutowrap.WordSmart)
                    {
                        end = start + 1;
                        while (end < wordEnd && Fits(pen, para, start, end + 1, width)) end++;
                    }
                    else end = wordEnd;   // Word: it overflows the width
                }
                lines.Add((start, end));
                start = SkipSpaces(para, end);
            }
            if (lines.Count == 0) lines.Add((0, 0));
            return lines;
        }

        /// <summary>
        /// Overrun trimming of one line to <paramref name="width"/>: text that fits is unchanged; otherwise the longest
        /// prefix that leaves room for the ellipsis (U+2026, or three full stops when the font has no such glyph) is kept.
        /// </summary>
        public static string Trim(GodotFont font, string line, int width, int size, GodotOverrun mode)
        {
            double[] pen = font.PenOffsets(line, size);
            if (pen[line.Length] <= width + 1e-6) return line;
            bool ellipsis = mode == GodotOverrun.TrimEllipsis || mode == GodotOverrun.TrimWordEllipsis;
            string ell = !ellipsis ? "" : font.Face.Has(0x2026) ? "…" : "...";
            double ellW = ell.Length == 0 ? 0 : font.PenOffsets(ell, size)[ell.Length];
            int k = line.Length;
            while (k > 0 && pen[k] + ellW > width + 1e-6) k--;
            return line.Substring(0, k) + ell;
        }

        /// <summary>
        /// True when characters [<paramref name="a"/>, <paramref name="b"/>) fit the width, counting the spaces at the
        /// end. Godot adds glyph by glyph, spaces included, and breaks as soon as the sum passes the width; the spaces
        /// are only trimmed from the finished line. Measured: Comic Neue Bold 18 in 330 px puts "grid" on the next line
        /// because "...before the grid " is 333 px wide, while "...before the grid" alone would fit at 328.8.
        /// </summary>
        private static bool Fits(double[] pen, string s, int a, int b, int width) => pen[b] - pen[a] <= width + 1e-6;

        /// <summary>The next break opportunity after <paramref name="from"/>: past a run of spaces, or just after a hyphen.</summary>
        private static int NextBreak(string s, int from)
        {
            int i = from;
            while (i < s.Length && s[i] == ' ') i++;   // leading spaces belong to the previous break
            while (i < s.Length && s[i] != ' ' && s[i] != '-') i++;
            if (i < s.Length && s[i] == '-') return i + 1;
            while (i < s.Length && s[i] == ' ') i++;
            return i;
        }

        /// <summary>The first index at or after <paramref name="i"/> that is not a space.</summary>
        private static int SkipSpaces(string s, int i)
        {
            while (i < s.Length && s[i] == ' ') i++;
            return i;
        }
    }
}
