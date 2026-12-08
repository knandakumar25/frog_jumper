using System;
using System.Collections.Generic;

namespace AxiomForce.Compat
{
    /// <summary>How the two segments of a <c>Line2D</c> are joined at a point (<c>Line2D.LineJointMode</c>).</summary>
    public enum LineJointMode
    {
        /// <summary>Mitre joint; falls back to bevel when the mitre is longer than the sharp limit.</summary>
        Sharp = 0,
        /// <summary>Flat cut across the corner.</summary>
        Bevel = 1,
        /// <summary>Round corner made of <c>roundPrecision</c> steps per half turn.</summary>
        Round = 2,
    }

    /// <summary>How the ends of an open <c>Line2D</c> are finished (<c>Line2D.LineCapMode</c>).</summary>
    public enum LineCapMode
    {
        /// <summary>The line stops at its end point.</summary>
        None = 0,
        /// <summary>The line is extended by half its width.</summary>
        Box = 1,
        /// <summary>A half circle is added.</summary>
        Round = 2,
    }

    /// <summary>
    /// Engine-free port of the original engine <c>scene/2d/line_builder.cpp</c> (<c>LineBuilder::build</c>, <c>strip_*</c> and
    /// <c>new_arc</c>) for a solid-colour <c>Line2D</c>: points, width, joints, caps, round precision, sharp limit
    /// and closed lines. Gradient, width curve and texture modes are not ported (the game uses none of them).
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 4. The output is a flat triangle list in the line's own pixel space (the original: Y down). The
    /// triangle order and the joint, cap and arc maths follow the source line for line, so the same pixels are covered.
    /// </remarks>
    public sealed class AxLine2DBuilder
    {
        // The original Vector2 helpers, kept local so the builder has no dependency on the canvas.
        private readonly struct V
        {
            public readonly float X, Y;
            public V(float x, float y) { X = x; Y = y; }
            public static V operator +(V a, V b) => new V(a.X + b.X, a.Y + b.Y);
            public static V operator -(V a, V b) => new V(a.X - b.X, a.Y - b.Y);
            public static V operator -(V a) => new V(-a.X, -a.Y);
            public static V operator *(V a, float s) => new V(a.X * s, a.Y * s);
            public static V operator /(V a, float s) => new V(a.X / s, a.Y / s);
            public float Length() => MathF.Sqrt(X * X + Y * Y);
            public float LengthSquared() => X * X + Y * Y;
            public float Dot(V o) => X * o.X + Y * o.Y;
            public float Cross(V o) => X * o.Y - Y * o.X;
            public V Normalized() { float l = Length(); return l == 0f ? new V(0, 0) : new V(X / l, Y / l); }
            public V Orthogonal() => new V(Y, -X);
            public float DistanceTo(V o) => (this - o).Length();
            public float DistanceSquaredTo(V o) => (this - o).LengthSquared();
            public V Lerp(V to, float t) => new V(X + (to.X - X) * t, Y + (to.Y - Y) * t);
            /// <summary><c>Vector2::angle_to</c>: the signed angle from this vector to <paramref name="o"/>.</summary>
            public float AngleTo(V o) => MathF.Atan2(Cross(o), Dot(o));
        }

        private enum Orientation { Up = 0, Down = 1 }

        // Output (positions only; every vertex has the same colour).
        private readonly List<V> _vertices = new List<V>();
        private readonly List<int> _indices = new List<int>();
        private readonly int[] _lastIndex = new int[2];

        /// <summary>Line width in pixels (the original default 10).</summary>
        public float Width = 10f;
        /// <summary>Joint style (the original default Sharp).</summary>
        public LineJointMode JointMode = LineJointMode.Sharp;
        /// <summary>Cap at the first point (the original default None).</summary>
        public LineCapMode BeginCap = LineCapMode.None;
        /// <summary>Cap at the last point (the original default None).</summary>
        public LineCapMode EndCap = LineCapMode.None;
        /// <summary>Round joints and caps use this many steps per half turn (the original default 8).</summary>
        public int RoundPrecision = 8;
        /// <summary>Longest allowed mitre, in half widths (the original default 2).</summary>
        public float SharpLimit = 2f;
        /// <summary>True to join the last point back to the first (needs more than two points).</summary>
        public bool Closed;

        /// <summary>Vertex positions after <see cref="Build"/>, as x, y pairs.</summary>
        public float[] VertexXy { get; private set; } = Array.Empty<float>();
        /// <summary>Triangle indices (three per triangle) into <see cref="VertexXy"/> after <see cref="Build"/>.</summary>
        public int[] Indices { get; private set; } = Array.Empty<int>();

        /// <summary>Builds the line mesh for <paramref name="xy"/> (x, y pairs); fewer than two points give an empty mesh.</summary>
        public void Build(float[] xy)
        {
            _vertices.Clear();
            _indices.Clear();
            int pointCount = xy.Length / 2;
            if (pointCount >= 2) BuildCore(xy, pointCount);
            VertexXy = new float[_vertices.Count * 2];
            for (int i = 0; i < _vertices.Count; i++) { VertexXy[i * 2] = _vertices[i].X; VertexXy[i * 2 + 1] = _vertices[i].Y; }
            Indices = _indices.ToArray();
        }

        private void BuildCore(float[] xy, int pointCount)
        {
            V P(int i) => new V(xy[i * 2], xy[i * 2 + 1]);

            float hw = Width / 2f;
            float hwSq = hw * hw;
            float sharpLimitSq = SharpLimit * SharpLimit;
            bool wrapAround = Closed && pointCount > 2;

            V pos0 = P(0);
            V pos1 = P(1);
            V f0 = (pos1 - pos0).Normalized();
            V u0 = f0.Orthogonal();
            V posUp0 = pos0;
            V posDown0 = pos0;

            float modifiedHw = hw;
            posUp0 += u0 * modifiedHw;
            posDown0 -= u0 * modifiedHw;

            // Begin cap.
            if (!wrapAround)
            {
                if (BeginCap == LineCapMode.Box)
                {
                    posUp0 -= f0 * modifiedHw;
                    posDown0 -= f0 * modifiedHw;
                }
                else if (BeginCap == LineCapMode.Round)
                {
                    NewArc(pos0, posUp0 - pos0, -MathF.PI);
                }
                StripBegin(posUp0, posDown0);
            }

            int segmentsCount = wrapAround ? pointCount : (pointCount - 2);
            int firstPoint = wrapAround ? -1 : 1;

            for (int i = firstPoint; i <= segmentsCount; ++i)
            {
                pos1 = P(i == -1 ? pointCount - 1 : i % pointCount);
                V pos2 = P((i + 1) % pointCount);

                V f1 = (pos2 - pos1).Normalized();
                V u1 = f1.Orthogonal();

                // Joint orientation.
                float dp = u0.Dot(f1);
                Orientation orientation = dp > 0f ? Orientation.Up : Orientation.Down;

                V innerNormal0 = u0 * modifiedHw;
                V innerNormal1 = u1 * modifiedHw;
                if (orientation == Orientation.Down)
                {
                    innerNormal0 = -innerNormal0;
                    innerNormal1 = -innerNormal1;
                }

                // Inner intersection at the joint.
                bool isIntersecting = SegmentIntersectsSegment(
                    pos0 + innerNormal0, pos1 + innerNormal0,
                    pos1 + innerNormal1, pos2 + innerNormal1,
                    out V cornerPosIn);
                V cornerPosOut;
                if (isIntersecting)
                {
                    cornerPosOut = pos1 * 2f - cornerPosIn;
                }
                else
                {
                    cornerPosIn = pos1 + innerNormal0;
                    cornerPosOut = pos1 - innerNormal0;
                }

                V cornerPosUp, cornerPosDown;
                if (orientation == Orientation.Up) { cornerPosUp = cornerPosIn; cornerPosDown = cornerPosOut; }
                else { cornerPosUp = cornerPosOut; cornerPosDown = cornerPosIn; }

                LineJointMode currentJoint = JointMode;
                V posUp1, posDown1;
                if (isIntersecting)
                {
                    // Width factor is 1 without a width curve.
                    if (currentJoint == LineJointMode.Sharp && cornerPosOut.DistanceSquaredTo(pos1) / hwSq > sharpLimitSq)
                        currentJoint = LineJointMode.Bevel;
                    if (currentJoint == LineJointMode.Sharp)
                    {
                        posUp1 = cornerPosUp;
                        posDown1 = cornerPosDown;
                    }
                    else if (orientation == Orientation.Up)
                    {
                        posUp1 = cornerPosUp;
                        posDown1 = pos1 - u0 * modifiedHw;
                    }
                    else
                    {
                        posUp1 = pos1 + u0 * modifiedHw;
                        posDown1 = cornerPosDown;
                    }
                }
                else
                {
                    if (currentJoint == LineJointMode.Sharp) currentJoint = LineJointMode.Bevel;
                    posUp1 = cornerPosUp;
                    posDown1 = cornerPosDown;
                }

                // Swap for the next segment.
                u0 = u1;
                f0 = f1;
                pos0 = pos1;
                if (isIntersecting)
                {
                    if (currentJoint == LineJointMode.Sharp)
                    {
                        posUp0 = posUp1;
                        posDown0 = posDown1;
                    }
                    else if (orientation == Orientation.Up)
                    {
                        posUp0 = cornerPosUp;
                        posDown0 = pos1 - u1 * modifiedHw;
                    }
                    else
                    {
                        posUp0 = pos1 + u1 * modifiedHw;
                        posDown0 = cornerPosDown;
                    }
                }
                else
                {
                    posUp0 = pos1 + u1 * modifiedHw;
                    posDown0 = pos1 - u1 * modifiedHw;
                }

                // The "fake pass" of a closed line only sets up the first joint.
                if (i == -1) continue;

                StripAddQuad(posUp1, posDown1);

                // Joint geometry.
                if (currentJoint != LineJointMode.Sharp)
                {
                    V cbegin, cend;
                    if (orientation == Orientation.Up) { cbegin = posDown1; cend = posDown0; }
                    else { cbegin = posUp1; cend = posUp0; }

                    if (currentJoint == LineJointMode.Bevel && !(wrapAround && i == segmentsCount))
                    {
                        StripAddTri(cend, orientation);
                    }
                    else if (currentJoint == LineJointMode.Round && !(wrapAround && i == segmentsCount))
                    {
                        V vbegin = cbegin - pos1;
                        V vend = cend - pos1;
                        float cross = vbegin.Cross(vend);
                        float dot = vbegin.Dot(vend);
                        // The original turns a negative zero cross product into +0 so a straight reversal gives +PI, not -PI.
                        if (cross == 0f && float.IsNegative(cross)) cross = 0f;
                        float angleDelta = MathF.Atan2(cross, dot);
                        StripAddArc(pos1, angleDelta, orientation);
                    }

                    if (!isIntersecting)
                    {
                        // The joint is too broken to reuse: restart the strip with the fallback points.
                        StripBegin(posUp0, posDown0);
                    }
                }
            }

            // Last (or only) segment with its end cap.
            if (!wrapAround)
            {
                pos1 = P(pointCount - 1);
                V posUp1 = pos1 + u0 * modifiedHw;
                V posDown1 = pos1 - u0 * modifiedHw;

                if (EndCap == LineCapMode.Box)
                {
                    posUp1 += f0 * modifiedHw;
                    posDown1 += f0 * modifiedHw;
                }

                StripAddQuad(posUp1, posDown1);

                if (EndCap == LineCapMode.Round)
                    NewArc(pos1, posUp1 - pos1, MathF.PI);
            }
        }

        /// <summary><c>Geometry2D::segment_intersects_segment</c>: the crossing point of two segments, if any.</summary>
        private static bool SegmentIntersectsSegment(V fromA, V toA, V fromB, V toB, out V result)
        {
            result = default;
            V b = toA - fromA;
            V c = fromB - fromA;
            V d = toB - fromA;
            float abLen = b.Dot(b);
            if (abLen <= 0f) return false;
            V bn = b / abLen;
            c = new V(c.X * bn.X + c.Y * bn.Y, c.Y * bn.X - c.X * bn.Y);
            d = new V(d.X * bn.X + d.Y * bn.Y, d.Y * bn.X - d.X * bn.Y);
            // Both ends on the same side of the line: no crossing.
            if ((c.Y < 0f && d.Y < 0f) || (c.Y >= 0f && d.Y >= 0f)) return false;
            float abPos = d.X + (c.X - d.X) * d.Y / (d.Y - c.Y);
            if (abPos < 0f || abPos > 1f) return false;
            result = fromA + b * abPos;
            return true;
        }

        private void StripBegin(V up, V down)
        {
            int vi = _vertices.Count;
            _vertices.Add(up);
            _vertices.Add(down);
            _lastIndex[(int)Orientation.Up] = vi;
            _lastIndex[(int)Orientation.Down] = vi + 1;
        }

        private void StripAddQuad(V up, V down)
        {
            int vi = _vertices.Count;
            _vertices.Add(up);
            _vertices.Add(down);
            _indices.Add(_lastIndex[(int)Orientation.Up]);
            _indices.Add(vi + 1);
            _indices.Add(_lastIndex[(int)Orientation.Down]);
            _indices.Add(_lastIndex[(int)Orientation.Up]);
            _indices.Add(vi);
            _indices.Add(vi + 1);
            _lastIndex[(int)Orientation.Up] = vi;
            _lastIndex[(int)Orientation.Down] = vi + 1;
        }

        private void StripAddTri(V up, Orientation orientation)
        {
            int vi = _vertices.Count;
            _vertices.Add(up);
            Orientation opposite = orientation == Orientation.Up ? Orientation.Down : Orientation.Up;
            _indices.Add(_lastIndex[(int)opposite]);
            _indices.Add(vi);
            _indices.Add(_lastIndex[(int)orientation]);
            _lastIndex[(int)opposite] = vi;
        }

        private void StripAddArc(V center, float angleDelta, Orientation orientation)
        {
            // Extrude an arc of triangles that all share one of the two last vertices.
            Orientation opposite = orientation == Orientation.Up ? Orientation.Down : Orientation.Up;
            V vbegin = _vertices[_lastIndex[(int)opposite]] - center;
            float radius = vbegin.Length();
            float angleStep = MathF.PI / RoundPrecision;
            float steps = MathF.Abs(angleDelta) / angleStep;
            if (angleDelta < 0f) angleStep = -angleStep;

            float t = new V(1, 0).AngleTo(vbegin);
            float endAngle = t + angleDelta;
            for (int ti = 0; ti < steps; ++ti, t += angleStep)
                StripAddTri(center + new V(MathF.Cos(t), MathF.Sin(t)) * radius, orientation);
            StripAddTri(center + new V(MathF.Cos(endAngle), MathF.Sin(endAngle)) * radius, orientation);
        }

        private void NewArc(V center, V vbegin, float angleDelta)
        {
            // A standalone fan that does not share vertices with the strip.
            float radius = vbegin.Length();
            float angleStep = MathF.PI / RoundPrecision;
            float steps = MathF.Abs(angleDelta) / angleStep;
            if (angleDelta < 0f) angleStep = -angleStep;

            float t = new V(1, 0).AngleTo(vbegin);
            float endAngle = t + angleDelta;

            int vi = _vertices.Count;
            _vertices.Add(center);
            for (int ti = 0; ti < steps; ++ti, t += angleStep)
                _vertices.Add(center + new V(MathF.Cos(t), MathF.Sin(t)) * radius);
            _vertices.Add(center + new V(MathF.Cos(endAngle), MathF.Sin(endAngle)) * radius);

            int vi0 = vi;
            for (int ti = 0; ti < steps; ++ti)
            {
                _indices.Add(vi0);
                _indices.Add(++vi);
                _indices.Add(vi + 1);
            }
        }
    }
}
