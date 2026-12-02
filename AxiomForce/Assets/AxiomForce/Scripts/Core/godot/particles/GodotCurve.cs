using System.Collections.Generic;

namespace AxiomForce.GodotCompat.Particles
{
    /// <summary>
    /// Godot 4.7.2 <c>Curve</c> as particles sample it (<c>Curve::sample</c>, not the baked cache): points with left and
    /// right tangents, joined by cubic Bézier segments whose control points sit a third of the way along.
    /// </summary>
    /// <remarks>Phase 5d. Single precision, in Godot's operation order. Points must be added in increasing X, as Godot
    /// keeps them sorted.</remarks>
    public sealed class GodotCurve
    {
        /// <summary>One curve point.</summary>
        public readonly struct Point
        {
            /// <summary>Offset (X) and value (Y).</summary>
            public readonly float X, Y;
            /// <summary>Slopes on either side of the point.</summary>
            public readonly float LeftTangent, RightTangent;

            /// <summary>Creates a point.</summary>
            public Point(float x, float y, float leftTangent = 0f, float rightTangent = 0f)
            {
                X = x; Y = y; LeftTangent = leftTangent; RightTangent = rightTangent;
            }
        }

        private readonly List<Point> _points = new List<Point>();

        /// <summary>The points, in increasing X.</summary>
        public IReadOnlyList<Point> Points => _points;

        /// <summary>Adds a point (Godot <c>add_point</c> with explicit tangents). Keep X increasing.</summary>
        public GodotCurve Add(float x, float y, float leftTangent = 0f, float rightTangent = 0f)
        {
            _points.Add(new Point(x, y, leftTangent, rightTangent));
            return this;
        }

        /// <summary>Godot <c>Curve::sample</c>: the value at <paramref name="offset"/>.</summary>
        public float Sample(float offset)
        {
            if (_points.Count == 0) return 0f;
            if (_points.Count == 1) return _points[0].Y;
            int i = GetIndex(offset);
            if (i == _points.Count - 1) return _points[i].Y;
            float local = offset - _points[i].X;
            if (i == 0 && local <= 0) return _points[0].Y;
            return SampleLocalNoCheck(i, local);
        }

        /// <summary>Godot <c>get_index</c>: a lower-bound binary search for the segment holding the offset.</summary>
        private int GetIndex(float offset)
        {
            int imin = 0, imax = _points.Count - 1;
            while (imax - imin > 1)
            {
                int m = (imin + imax) / 2;
                float a = _points[m].X, b = _points[m + 1].X;
                if (a < offset && b < offset) imin = m;
                else if (a > offset) imax = m;
                else return m;
            }
            if (offset > _points[imax].X) return imax;
            return imin;
        }

        /// <summary>Godot <c>sample_local_nocheck</c>: the Bézier segment after point <paramref name="index"/>.</summary>
        private float SampleLocalNoCheck(int index, float localOffset)
        {
            Point a = _points[index], b = _points[index + 1];
            float d = b.X - a.X;
            if (System.MathF.Abs(d) < 0.00001f) return b.Y;   // Math::is_zero_approx
            localOffset /= d;
            d = (float)(d / 3.0);   // real_t / double, stored as real_t
            float yac = (float)(a.Y + (float)(d * a.RightTangent));
            float ybc = (float)(b.Y - (float)(d * b.LeftTangent));
            return BezierInterpolate(a.Y, yac, ybc, b.Y, localOffset);
        }

        /// <summary>Godot's float <c>Math::bezier_interpolate</c>, each operation rounded to float.</summary>
        private static float BezierInterpolate(float start, float c1, float c2, float end, float t)
        {
            float omt = 1f - t;
            float omt2 = omt * omt;
            float omt3 = omt2 * omt;
            float t2 = t * t;
            float t3 = t2 * t;
            float s0 = start * omt3;
            float s1 = (float)((float)((float)(c1 * omt2) * t) * 3f);
            float s2 = (float)((float)((float)(c2 * omt) * t2) * 3f);
            float s3 = end * t3;
            return (float)((float)((float)(s0 + s1) + s2) + s3);
        }
    }
}
