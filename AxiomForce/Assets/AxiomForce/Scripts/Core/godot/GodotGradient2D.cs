using System;

namespace AxiomForce.GodotCompat
{
    /// <summary>How a <see cref="GodotGradient2D"/> maps a pixel to a position on the gradient (Godot <c>GradientTexture2D.Fill</c>).</summary>
    public enum GodotGradientFill
    {
        /// <summary>Along the line from <c>fill_from</c> to <c>fill_to</c>.</summary>
        Linear,
        /// <summary>By distance from <c>fill_from</c>; <c>fill_to</c> sets the radius.</summary>
        Radial,
        /// <summary>By the larger of the horizontal and vertical distances (a square).</summary>
        Square,
    }

    /// <summary>
    /// Engine-free port of Godot's <c>Gradient</c> colour lookup and <c>GradientTexture2D</c> pixel generation: the
    /// 8-bit RGBA image Godot builds for a light texture or a gradient fill.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 8. Follows Godot 4.7.2 <c>gradient_texture.cpp</c> (<c>_update</c> and
    /// <c>_get_gradient_offset_at</c>): there is no half-pixel offset, so texel 0 is position 0 and the last texel is
    /// position 1; the offset is clamped (no repeat); each channel is rounded to 8 bits. Colours are straight RGBA floats
    /// (0 to 1). Not supported: conic fill, repeat modes and HDR textures (the game uses none).
    /// </remarks>
    public sealed class GodotGradient2D
    {
        private readonly float[] _offsets;
        private readonly float[][] _colors;

        /// <summary>Creates a gradient from points sorted by offset (Godot <c>Gradient.offsets</c> and <c>colors</c>).</summary>
        /// <param name="offsets">Point positions along the gradient, ascending.</param>
        /// <param name="colors">One RGBA colour (four floats, 0 to 1) per offset.</param>
        public GodotGradient2D(float[] offsets, float[][] colors)
        {
            if (offsets == null || colors == null || offsets.Length != colors.Length) throw new ArgumentException("offsets and colors must have the same length");
            _offsets = (float[])offsets.Clone();
            _colors = colors;
        }

        /// <summary>Godot <c>Gradient.get_color_at_offset</c> for linear interpolation: clamps outside the points, lerps between them.</summary>
        public float[] ColorAt(float offset)
        {
            int n = _offsets.Length;
            if (n == 0) return new float[] { 0f, 0f, 0f, 1f };
            if (offset <= _offsets[0]) return _colors[0];
            if (offset >= _offsets[n - 1]) return _colors[n - 1];
            int hi = 1;
            while (_offsets[hi] < offset) hi++;
            int lo = hi - 1;
            float span = _offsets[hi] - _offsets[lo];
            float t = span <= 0f ? 0f : (offset - _offsets[lo]) / span;
            var c = new float[4];
            for (int i = 0; i < 4; i++) c[i] = _colors[lo][i] + (_colors[hi][i] - _colors[lo][i]) * t;
            return c;
        }

        /// <summary>
        /// Godot <c>_get_gradient_offset_at</c>: the gradient position of texel (<paramref name="x"/>, <paramref name="y"/>) in
        /// an image of <paramref name="width"/> x <paramref name="height"/>, clamped to 0..1.
        /// </summary>
        public static float OffsetAt(int x, int y, int width, int height, GodotGradientFill fill, float fromX, float fromY, float toX, float toY)
        {
            if (fromX == toX && fromY == toY) return 0f;
            float px = width > 1 ? (float)x / (width - 1) : 0f;
            float py = height > 1 ? (float)y / (height - 1) : 0f;
            float dx = toX - fromX, dy = toY - fromY;
            float ofs;
            switch (fill)
            {
                case GodotGradientFill.Linear:
                {
                    // Closest point on the infinite line, measured from fill_from; negative behind it.
                    float len2 = dx * dx + dy * dy;
                    float t = ((px - fromX) * dx + (py - fromY) * dy) / len2;
                    ofs = t;   // |closest - from| / |to - from| with the sign of the projection
                    break;
                }
                case GodotGradientFill.Radial:
                    ofs = (float)Math.Sqrt((px - fromX) * (px - fromX) + (py - fromY) * (py - fromY)) / (float)Math.Sqrt(dx * dx + dy * dy);
                    break;
                default:
                    ofs = Math.Max(Math.Abs(px - fromX), Math.Abs(py - fromY)) / Math.Max(Math.Abs(dx), Math.Abs(dy));
                    break;
            }
            return Math.Min(Math.Max(ofs, 0f), 1f);
        }

        /// <summary>Rounds a 0..1 channel to 8 bits the way Godot's <c>Color.get_r8</c> does.</summary>
        private static byte To8(float v) => (byte)Math.Round(Math.Min(Math.Max(v, 0f), 1f) * 255f, MidpointRounding.AwayFromZero);

        /// <summary>Builds the image Godot makes for a <c>GradientTexture2D</c>: RGBA8, row 0 at the top, four bytes per texel.</summary>
        public byte[] RenderRgba8(int width, int height, GodotGradientFill fill, float fromX, float fromY, float toX, float toY)
        {
            var data = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float[] c = ColorAt(OffsetAt(x, y, width, height, fill, fromX, fromY, toX, toY));
                    int i = (x + y * width) * 4;
                    data[i] = To8(c[0]); data[i + 1] = To8(c[1]); data[i + 2] = To8(c[2]); data[i + 3] = To8(c[3]);
                }
            return data;
        }
    }
}
