using System;

namespace AxiomForce.GodotCompat
{
    /// <summary>
    /// Text measurement and glyph placement that follows Godot 4.7.2 <c>Font.get_string_size</c> and <c>draw_string</c>
    /// for one TrueType font, with no engine types. Width and pen positions come from the font's own advances and
    /// <c>GPOS</c> kerning (<see cref="GodotTrueType"/>), scaled to the requested pixel size.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 10. Rules measured against Godot (<c>p5_draw_text</c> log, Noto Sans at 11, 15 and 24 px):
    /// every advance and every kerning value is rounded to 1/64 px (FreeType's 26.6 format), they are summed, and the
    /// string width is the ceiling of the sum; the line height is <c>ceil(ascent) + ceil(descent)</c> from the hhea
    /// metrics. That reproduces 20 of 21 measured widths; <c>EXTRACTION</c> at 24 px is 1 px wider here than in Godot
    /// (cause not found, probably a hinted advance). Ligature substitution (<c>fi</c>, <c>ffi</c>) is not applied; the
    /// measured strings with those letters match without it. Complex scripts (Arabic joining, Thai, CJK fallback
    /// chains) need the text shaper and are not covered.
    /// </remarks>
    public sealed class GodotFont
    {
        private readonly GodotTrueType _ttf;

        /// <summary>Wraps a parsed font.</summary>
        public GodotFont(GodotTrueType ttf) { _ttf = ttf; }

        /// <summary>The underlying font tables.</summary>
        public GodotTrueType Face => _ttf;

        /// <summary>Godot <c>Font.get_ascent</c>: the hhea ascender scaled to the size, rounded up.</summary>
        public int Ascent(int size) => (int)Math.Ceiling(_ttf.Ascender * (double)size / _ttf.UnitsPerEm - 1e-9);

        /// <summary>Godot <c>Font.get_descent</c>: the hhea descender magnitude scaled to the size, rounded up.</summary>
        public int Descent(int size) => (int)Math.Ceiling(-_ttf.Descender * (double)size / _ttf.UnitsPerEm - 1e-9);

        /// <summary>Godot <c>Font.get_height</c>: ascent plus descent.</summary>
        public int Height(int size) => Ascent(size) + Descent(size);

        /// <summary>A value in font units scaled to pixels and rounded to the nearest 1/64 (FreeType 26.6).</summary>
        private double Px64(int units, int size) => Math.Round(units * (double)size / _ttf.UnitsPerEm * 64.0) / 64.0;

        /// <summary>
        /// The pen position before each character and the total, for a single-line string with no width limit:
        /// <c>offsets[i]</c> is where character <c>i</c> starts, <c>offsets[length]</c> the unrounded end.
        /// </summary>
        public double[] PenOffsets(string text, int size)
        {
            var off = new double[text.Length + 1];
            double pen = 0;
            int prev = -1;
            for (int i = 0; i < text.Length; i++)
            {
                int g = _ttf.GlyphIndex(text[i]);
                if (prev >= 0) pen += Px64(_ttf.KerningUnits(prev, g), size);
                off[i] = pen;
                pen += Px64(_ttf.AdvanceUnits(g), size);
                prev = g;
            }
            off[text.Length] = pen;
            return off;
        }

        /// <summary>Godot <c>Font.get_string_size(text, LEFT, -1, size)</c> for a single line: (width, height) in whole pixels.</summary>
        public (int width, int height) StringSize(string text, int size)
        {
            if (text.Length == 0) return (0, Height(size));
            double end = PenOffsets(text, size)[text.Length];
            return ((int)Math.Ceiling(end - 1e-9), Height(size));
        }
    }
}
