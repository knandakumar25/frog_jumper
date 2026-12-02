using System;
using System.Collections.Generic;

namespace AxiomForce.GodotCompat
{
    /// <summary>A rendered glyph: 8-bit coverage and where it sits relative to the pen origin on the baseline.</summary>
    public sealed class GodotGlyphBitmap
    {
        /// <summary>Width in pixels (0 for a glyph with no outline).</summary>
        public int Width;
        /// <summary>Height in pixels.</summary>
        public int Height;
        /// <summary>Pixels from the pen origin to the bitmap's left edge (may be negative).</summary>
        public int Left;
        /// <summary>Pixels from the baseline up to the bitmap's top edge.</summary>
        public int Top;
        /// <summary>Coverage per pixel, row 0 at the top, 0 to 255.</summary>
        public byte[] Alpha = Array.Empty<byte>();
    }

    /// <summary>
    /// Engine-free glyph rasteriser: flattens a glyph's quadratic outline and computes exact-area coverage per pixel
    /// (signed-area accumulation), which is what an unhinted anti-aliased FreeType render produces up to rounding.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 10. Godot uses FreeType with light hinting, which also snaps horizontal edges to the pixel grid;
    /// that is not reproduced, so glyph edge pixels differ from Godot's (the plan allows this; positions and sizes match).
    /// Overlapping contours are handled by clamping the accumulated area to 1, which is exact for the non-overlapping
    /// outlines Noto Sans uses. The pen origin is at an integer pixel (Godot draws without subpixel positioning here).
    /// </remarks>
    public static class GodotGlyphRasterizer
    {
        /// <summary>Renders glyph <paramref name="glyph"/> of <paramref name="font"/> at <paramref name="size"/> pixels per em.</summary>
        public static GodotGlyphBitmap Render(GodotTrueType font, int glyph, int size)
        {
            var bmp = new GodotGlyphBitmap();
            var segs = Flatten(font, glyph, size, out float minX, out float minY, out float maxX, out float maxY);
            if (segs.Count == 0) return bmp;

            int left = (int)Math.Floor(minX), top = (int)Math.Ceiling(maxY);   // top is measured up from the baseline
            int right = (int)Math.Ceiling(maxX), bottom = (int)Math.Floor(minY);
            int w = Math.Max(1, right - left), h = Math.Max(1, top - bottom);
            int stride = w + 2;   // padded so edge writes at the right border never reach the next row
            var acc = new float[stride * h + 2];
            foreach (var s in segs)
                // Pixel space: x right, y down; a font y maps to (top - y).
                Line(acc, stride, h, s.x0 - left, top - s.y0, s.x1 - left, top - s.y1);

            bmp.Width = w; bmp.Height = h; bmp.Left = left; bmp.Top = top;
            bmp.Alpha = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                float sum = 0;
                for (int x = 0; x < w; x++)
                {
                    sum += acc[y * stride + x];
                    bmp.Alpha[y * w + x] = (byte)Math.Min(255, (int)Math.Round(Math.Min(1f, Math.Abs(sum)) * 255f));
                }
            }
            return bmp;
        }

        /// <summary>
        /// Renders the stroke of a glyph's outline: every point within <paramref name="radius"/> pixels of a contour,
        /// on either side. This is FreeType's <c>FT_Glyph_Stroke</c> with round joins, which Godot uses for text
        /// outlines (radius = <c>outline_size / 4</c>, measured by <c>p5_draw_outline</c>); the text drawn on top hides
        /// the inner half. Pixels well inside or outside the band are decided from the distance at the centre; the
        /// ones on its edges are supersampled 8 x 8.
        /// </summary>
        public static GodotGlyphBitmap RenderStroke(GodotTrueType font, int glyph, int size, float radius)
        {
            var bmp = new GodotGlyphBitmap();
            var segs = Flatten(font, glyph, size, out float minX, out float minY, out float maxX, out float maxY);
            if (segs.Count == 0 || radius <= 0f) return bmp;

            int left = (int)Math.Floor(minX - radius), top = (int)Math.Ceiling(maxY + radius);
            int right = (int)Math.Ceiling(maxX + radius), bottom = (int)Math.Floor(minY - radius);
            int w = Math.Max(1, right - left), h = Math.Max(1, top - bottom);
            bmp.Width = w; bmp.Height = h; bmp.Left = left; bmp.Top = top;
            bmp.Alpha = new byte[w * h];
            const float Half = 0.7072f;   // half a pixel diagonal: farther than this from the band edge, the whole pixel is on one side
            const int Sub = 8;
            for (int py = 0; py < h; py++)
            {
                for (int px = 0; px < w; px++)
                {
                    float cx = left + px + 0.5f, cy = top - py - 0.5f;   // pixel centre in font pixel space (y up)
                    float d = Distance(segs, cx, cy);
                    byte a;
                    if (d <= radius - Half) a = 255;
                    else if (d >= radius + Half) a = 0;
                    else
                    {
                        int inside = 0;
                        for (int sy = 0; sy < Sub; sy++)
                            for (int sx = 0; sx < Sub; sx++)
                                if (Distance(segs, left + px + (sx + 0.5f) / Sub, top - py - (sy + 0.5f) / Sub) <= radius) inside++;
                        a = (byte)Math.Round(inside * 255f / (Sub * Sub));
                    }
                    bmp.Alpha[py * w + px] = a;
                }
            }
            return bmp;
        }

        /// <summary>The distance from a point to the nearest of the line segments.</summary>
        private static float Distance(List<(float x0, float y0, float x1, float y1)> segs, float x, float y)
        {
            float best = float.MaxValue;
            foreach (var s in segs)
            {
                float dx = s.x1 - s.x0, dy = s.y1 - s.y0;
                float len2 = dx * dx + dy * dy;
                float t = len2 > 0f ? Math.Max(0f, Math.Min(1f, ((x - s.x0) * dx + (y - s.y0) * dy) / len2)) : 0f;
                float ex = s.x0 + t * dx - x, ey = s.y0 + t * dy - y;
                float d2 = ex * ex + ey * ey;
                if (d2 < best) best = d2;
            }
            return (float)Math.Sqrt(best);
        }

        /// <summary>
        /// Flattens every contour of a glyph into line segments in pixel units (x right, y up from the baseline) and
        /// returns their bounds. Empty for a glyph with no outline.
        /// </summary>
        private static List<(float x0, float y0, float x1, float y1)> Flatten(GodotTrueType font, int glyph, int size, out float minX, out float minY, out float maxX, out float maxY)
        {
            List<GodotTrueType.OutlinePoint[]> contours = font.GlyphOutline(glyph);
            float scale = size / (float)font.UnitsPerEm;
            var segs = new List<(float x0, float y0, float x1, float y1)>();
            minX = float.MaxValue; minY = float.MaxValue; maxX = float.MinValue; maxY = float.MinValue;
            foreach (var c in contours)
            {
                var pts = ExpandImplicit(c, scale);
                if (pts.Count < 3) continue;
                int i0 = pts[0].on ? 0 : -1;
                // Start at an on-curve point (ExpandImplicit guarantees one exists).
                int start = pts.FindIndex(p => p.on);
                var cur = pts[start];
                int n = pts.Count;
                var flat = new List<(float x, float y)> { (cur.x, cur.y) };
                for (int k = 1; k <= n; k++)
                {
                    var p = pts[(start + k) % n];
                    if (p.on) { flat.Add((p.x, p.y)); continue; }
                    var next = pts[(start + k + 1) % n];   // an on-curve point always follows a control point after expansion
                    var prev = flat[flat.Count - 1];
                    Quad(flat, prev.x, prev.y, p.x, p.y, next.x, next.y);
                    k++;
                }
                for (int k = 0; k + 1 < flat.Count; k++) segs.Add((flat[k].x, flat[k].y, flat[k + 1].x, flat[k + 1].y));
                _ = i0;
                foreach (var f in flat) { minX = Math.Min(minX, f.x); maxX = Math.Max(maxX, f.x); minY = Math.Min(minY, f.y); maxY = Math.Max(maxY, f.y); }
            }
            return segs;
        }

        /// <summary>Scales a contour to pixels and inserts the on-curve midpoints TrueType leaves implicit between consecutive control points.</summary>
        private static List<(float x, float y, bool on)> ExpandImplicit(GodotTrueType.OutlinePoint[] c, float scale)
        {
            var r = new List<(float x, float y, bool on)>();
            int n = c.Length;
            for (int i = 0; i < n; i++)
            {
                var a = c[i]; var b = c[(i + 1) % n];
                r.Add((a.X * scale, a.Y * scale, a.On));
                if (!a.On && !b.On) r.Add(((a.X + b.X) * 0.5f * scale, (a.Y + b.Y) * 0.5f * scale, true));
            }
            if (!r.Exists(p => p.on)) { /* all control points: start from a midpoint */ var m = r[0]; r.Insert(0, ((m.x + r[1].x) / 2, (m.y + r[1].y) / 2, true)); }
            return r;
        }

        /// <summary>Adds the end points of a flattened quadratic Bezier (the start is already in the list).</summary>
        private static void Quad(List<(float x, float y)> o, float x0, float y0, float cx, float cy, float x1, float y1)
        {
            float dd = Math.Abs(x0 - 2 * cx + x1) + Math.Abs(y0 - 2 * cy + y1);
            int steps = Math.Max(2, (int)Math.Ceiling(Math.Sqrt(dd * 4)));
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1 - t;
                o.Add((u * u * x0 + 2 * u * t * cx + t * t * x1, u * u * y0 + 2 * u * t * cy + t * t * y1));
            }
        }

        /// <summary>Accumulates a line's signed area contribution (the font-rs scheme): a prefix sum along each row gives coverage.</summary>
        private static void Line(float[] a, int w, int h, float x0, float y0, float x1, float y1)
        {
            if (y0 == y1) return;
            float dir = y0 < y1 ? 1f : -1f;
            if (y0 > y1) { (x0, x1) = (x1, x0); (y0, y1) = (y1, y0); }
            float dxdy = (x1 - x0) / (y1 - y0);
            float x = x0;
            if (y0 < 0) x -= y0 * dxdy;
            int yStart = Math.Max(0, (int)y0), yEnd = Math.Min(h, (int)Math.Ceiling(y1));
            for (int y = yStart; y < yEnd; y++)
            {
                int linestart = y * w;
                float dy = Math.Min(y + 1, y1) - Math.Max(y, y0);
                float xnext = x + dxdy * dy;
                float d = dy * dir;
                float xa = Math.Min(x, xnext), xb = Math.Max(x, xnext);
                float x0floor = (float)Math.Floor(xa);
                int x0i = (int)x0floor;
                float x1ceil = (float)Math.Ceiling(xb);
                int x1i = (int)x1ceil;
                if (x1i <= x0i + 1)
                {
                    float xmf = 0.5f * (x + xnext) - x0floor;
                    Add(a, linestart + x0i, w, d - d * xmf);
                    Add(a, linestart + x0i + 1, w, d * xmf);
                }
                else
                {
                    float s = 1f / (xb - xa);
                    float x0f = xa - x0floor;
                    float a0 = 0.5f * s * (1f - x0f) * (1f - x0f);
                    float x1f = xb - x1ceil + 1f;
                    float am = 0.5f * s * x1f * x1f;
                    Add(a, linestart + x0i, w, d * a0);
                    if (x1i == x0i + 2) Add(a, linestart + x0i + 1, w, d * (1f - a0 - am));
                    else
                    {
                        float a1 = s * (1.5f - x0f);
                        Add(a, linestart + x0i + 1, w, d * (a1 - a0));
                        for (int xi = x0i + 2; xi < x1i - 1; xi++) Add(a, linestart + xi, w, d * s);
                        float a2 = a1 + (x1i - x0i - 3) * s;
                        Add(a, linestart + x1i - 1, w, d * (1f - a2 - am));
                    }
                    Add(a, linestart + x1i, w, d * am);
                }
                x = xnext;
            }
        }

        private static void Add(float[] a, int i, int w, float v) { if (i >= 0 && i < a.Length) a[i] += v; }
    }
}
