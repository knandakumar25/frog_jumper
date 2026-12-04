using System;
using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Text drawing for the canvas, the Unity twin of Godot <c>CanvasItem.draw_string</c> with a TrueType font:
    /// <see cref="GodotFont"/> places glyphs, <see cref="GodotGlyphRasterizer"/> draws them, and each glyph is a small
    /// white-with-alpha texture that the canvas draws as an ordinary textured quad tinted by the text colour.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 10, part 2. Fonts come from <c>Resources/FontData/&lt;name&gt;.bytes</c>, byte-identical copies of the
    /// project's TTF files (Unity imports a .ttf as a Font that cannot give its bytes back); only Noto Sans, the
    /// project's default and fallback font, is there so far. Glyphs are rendered per font, size and glyph once and cached.
    /// </remarks>
    public static class GodotText
    {
        private static readonly Dictionary<string, GodotFont> Fonts = new Dictionary<string, GodotFont>();
        private static readonly Dictionary<(GodotFont, int, int, int), Glyph> Glyphs = new Dictionary<(GodotFont, int, int, int), Glyph>();   // font, size, glyph, outline size (0 = the filled glyph)

        private sealed class Glyph
        {
            public string? Key;       // registered texture key, null for glyphs with no pixels
            public int Left, Top, Width, Height;
        }

        /// <summary>The project's default and fallback font (Godot <c>ThemeDB.fallback_font</c>): Noto Sans Regular.</summary>
        public static GodotFont Fallback => Load("NotoSans-Regular");

        /// <summary>Loads (once) a font by file name without extension from <c>Resources/FontData</c>; throws when it is not there.</summary>
        public static GodotFont Load(string name)
        {
            if (Fonts.TryGetValue(name, out GodotFont? f)) return f;
            var asset = Resources.Load<TextAsset>("FontData/" + name);
            if (asset == null) throw new InvalidOperationException("Resources/FontData/" + name + ".bytes is missing");
            f = new GodotFont(new GodotTrueType(asset.bytes));
            Fonts[name] = f;
            return f;
        }

        /// <summary>
        /// Godot <c>draw_string(font, pos, text, alignment, width, font_size, modulate)</c>: <paramref name="x"/>,
        /// <paramref name="y"/> is the left end of the baseline. With a positive <paramref name="width"/> the line is
        /// aligned inside it and glyphs that do not fit are not drawn; with -1 it is left aligned and unlimited.
        /// </summary>
        public static void DrawString(this GodotCanvas canvas, GodotFont font, float x, float y, string text, GodotHAlign align, float width, int size, CanvasColor color)
            => DrawGlyphs(canvas, font, x, y, text, align, width, size, 0, color);

        /// <summary>
        /// Godot <c>draw_string_outline(font, pos, text, alignment, width, font_size, size, modulate)</c>: the stroke of every
        /// glyph, <paramref name="outlineSize"/> wide in Godot terms (FreeType stroker radius <c>outlineSize / 4</c> px),
        /// at the same positions as <see cref="DrawString"/>. A Label draws it under its text.
        /// </summary>
        public static void DrawStringOutline(this GodotCanvas canvas, GodotFont font, float x, float y, string text, GodotHAlign align, float width, int size, int outlineSize, CanvasColor color)
        {
            if (outlineSize > 0) DrawGlyphs(canvas, font, x, y, text, align, width, size, outlineSize, color);
        }

        /// <summary>Places and draws the glyphs of a line, filled (<paramref name="outline"/> 0) or stroked.</summary>
        private static void DrawGlyphs(GodotCanvas canvas, GodotFont font, float x, float y, string text, GodotHAlign align, float width, int size, int outline, CanvasColor color)
        {
            if (text.Length == 0) return;
            double[] pen = font.PenOffsets(text, size);
            int textWidth = (int)Math.Ceiling(pen[text.Length] - 1e-9);
            double origin = x;
            if (width > 0)
            {
                if (align == GodotHAlign.Center) origin += Math.Floor((width - textWidth) / 2.0);
                else if (align == GodotHAlign.Right) origin += width - textWidth;
            }
            for (int i = 0; i < text.Length; i++)
            {
                if (width > 0 && pen[i + 1] > width + 1e-6 && i > 0) break;   // glyph does not fit in the width
                Glyph g = GetGlyph(font, size, font.Face.GlyphIndex(text[i]), outline);
                if (g.Key == null) continue;
                float gx = (float)Math.Floor(origin + pen[i] + 0.5) + g.Left;
                // Godot's _font_draw_glyph floors the baseline's y to a whole pixel (measured in p5_campaign_art, where a
                // squad label sits at y 484.91 and Godot draws it on row 484); without it the quad is sampled between rows.
                float gy = (float)Math.Floor(y) - g.Top;
                canvas.DrawTextureRect(g.Key, gx, gy, g.Width, g.Height, color);
            }
        }

        /// <summary>Renders a glyph, or its stroke when <paramref name="outline"/> is above 0, (cached) into a texture whose alpha is the coverage.</summary>
        private static Glyph GetGlyph(GodotFont font, int size, int glyph, int outline)
        {
            if (Glyphs.TryGetValue((font, size, glyph, outline), out Glyph? cached) && (cached.Key == null || GodotCanvasItem.IsRegistered(cached.Key))) return cached;
            GodotGlyphBitmap bmp = outline > 0 ? GodotGlyphRasterizer.RenderStroke(font.Face, glyph, size, outline / 4f) : GodotGlyphRasterizer.Render(font.Face, glyph, size);
            var g = new Glyph { Left = bmp.Left, Top = bmp.Top, Width = bmp.Width, Height = bmp.Height };
            if (bmp.Width > 0 && bmp.Height > 0)
            {
                var tex = new Texture2D(bmp.Width, bmp.Height, TextureFormat.RGBA32, false, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "GodotGlyph " + glyph + "@" + size + (outline > 0 ? " outline " + outline : ""),
                    hideFlags = HideFlags.HideAndDontSave,
                };
                var px = new Color32[bmp.Width * bmp.Height];
                for (int row = 0; row < bmp.Height; row++)
                    for (int col = 0; col < bmp.Width; col++)
                        px[(bmp.Height - 1 - row) * bmp.Width + col] = new Color32(255, 255, 255, bmp.Alpha[row * bmp.Width + col]);   // Unity row 0 is the bottom
                tex.SetPixels32(px);
                tex.Apply(false, true);
                g.Key = GodotCanvasItem.RegisterTexture(tex);
            }
            Glyphs[(font, size, glyph, outline)] = g;
            return g;
        }
    }
}
