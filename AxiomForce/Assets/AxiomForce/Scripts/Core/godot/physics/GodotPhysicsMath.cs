using System;

namespace AxiomForce.GodotCompat.Physics
{
    // Precision rule for the whole physics port: Unity's Mono JIT keeps float expressions in double precision until
    // the value is stored (ECMA allows it), while Godot and IL2CPP players round every operation to float. So every
    // expression with more than one operation casts each intermediate with (float), which always rounds; a single
    // operation stored to a local, field or argument is rounded by the store.
    /// <summary>
    /// Godot 4.7.2 <c>Vector2</c> as its physics uses it: single precision (<c>real_t</c> is <c>float</c> in the official
    /// builds), with every operation written in Godot's order so results round the same way.
    /// </summary>
    /// <remarks>Phase 5c. Engine-free; the Unity side converts to and from <c>UnityEngine.Vector2</c> at the node boundary.</remarks>
    public readonly struct GVector2 : IEquatable<GVector2>
    {
        /// <summary>Godot <c>CMP_EPSILON</c>.</summary>
        public const float CmpEpsilon = 0.00001f;

        /// <summary>Components, in Godot pixels (Y down).</summary>
        public readonly float X, Y;

        /// <summary>Creates a vector.</summary>
        public GVector2(float x, float y) { X = x; Y = y; }

        /// <summary>The zero vector.</summary>
        public static readonly GVector2 Zero = new GVector2(0f, 0f);

        public static GVector2 operator +(GVector2 a, GVector2 b) => new GVector2(a.X + b.X, a.Y + b.Y);
        public static GVector2 operator -(GVector2 a, GVector2 b) => new GVector2(a.X - b.X, a.Y - b.Y);
        public static GVector2 operator -(GVector2 a) => new GVector2(-a.X, -a.Y);
        public static GVector2 operator *(GVector2 a, float s) => new GVector2(a.X * s, a.Y * s);
        public static GVector2 operator *(float s, GVector2 a) => new GVector2(a.X * s, a.Y * s);
        public static GVector2 operator /(GVector2 a, float s) => new GVector2(a.X / s, a.Y / s);
        public static bool operator ==(GVector2 a, GVector2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(GVector2 a, GVector2 b) => !(a == b);

        /// <inheritdoc />
        public bool Equals(GVector2 o) => this == o;
        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is GVector2 v && this == v;
        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(X, Y);
        /// <inheritdoc />
        public override string ToString() => $"({X}, {Y})";

        /// <summary>Godot <c>dot</c>.</summary>
        public float Dot(GVector2 b) => (float)((float)(X * b.X) + (float)(Y * b.Y));
        /// <summary>Godot <c>length_squared</c>.</summary>
        public float LengthSquared() => (float)((float)(X * X) + (float)(Y * Y));
        /// <summary>Godot <c>length</c> (single-precision square root).</summary>
        public float Length() => MathF.Sqrt(LengthSquared());
        /// <summary>Godot <c>distance_squared_to</c>.</summary>
        public float DistanceSquaredTo(GVector2 b)
        {
            float dx = X - b.X, dy = Y - b.Y;
            return (float)((float)(dx * dx) + (float)(dy * dy));
        }

        /// <summary>Godot <c>normalized</c>: unchanged (zero) when the length is zero.</summary>
        public GVector2 Normalized()
        {
            float l = LengthSquared();
            if (l == 0f) return this;
            l = MathF.Sqrt(l);
            return new GVector2(X / l, Y / l);
        }

        /// <summary>Godot <c>orthogonal</c>: (y, -x).</summary>
        public GVector2 Orthogonal() => new GVector2(Y, -X);
        /// <summary>Godot <c>slide</c>: removes the part along the unit normal <paramref name="n"/>.</summary>
        public GVector2 Slide(GVector2 n) => this - n * Dot(n);
        /// <summary>Godot <c>plane_project</c> (this is the plane normal, <paramref name="d"/> its distance).</summary>
        public GVector2 PlaneProject(float d, GVector2 vec) => vec - this * (Dot(vec) - d);
        /// <summary>Godot <c>is_zero_approx</c>.</summary>
        public bool IsZeroApprox() => MathF.Abs(X) < CmpEpsilon && MathF.Abs(Y) < CmpEpsilon;

        /// <summary>Component by index (0 = x, 1 = y).</summary>
        public float this[int i] => i == 0 ? X : Y;

        /// <summary>A copy with one component replaced.</summary>
        public GVector2 With(int i, float v) => i == 0 ? new GVector2(v, Y) : new GVector2(X, v);
    }

    /// <summary>Godot float helpers used by the physics port.</summary>
    public static class GMath
    {
        /// <summary>Godot <c>Math::is_zero_approx</c>.</summary>
        public static bool IsZeroApprox(float x) => MathF.Abs(x) < GVector2.CmpEpsilon;

        /// <summary>Godot <c>Math::is_equal_approx</c>.</summary>
        public static bool IsEqualApprox(float a, float b)
        {
            if (a == b) return true;
            float tolerance = GVector2.CmpEpsilon * MathF.Abs(a);
            if (tolerance < GVector2.CmpEpsilon) tolerance = GVector2.CmpEpsilon;
            return MathF.Abs(a - b) < tolerance;
        }

        /// <summary>Godot <c>Math::acos</c>, clamped to the valid range.</summary>
        public static float Acos(float x) => x < -1f ? MathF.PI : x > 1f ? 0f : MathF.Acos(x);
    }

    /// <summary>Godot <c>Transform2D</c>: columns X and Y (the basis) and the origin, single precision.</summary>
    public readonly struct GTransform2D
    {
        /// <summary>Basis columns and origin.</summary>
        public readonly GVector2 Col0, Col1, Origin;

        /// <summary>Creates a transform from its columns.</summary>
        public GTransform2D(GVector2 x, GVector2 y, GVector2 origin) { Col0 = x; Col1 = y; Origin = origin; }

        /// <summary>A translation with an identity basis.</summary>
        public static GTransform2D Translation(GVector2 origin) => new GTransform2D(new GVector2(1f, 0f), new GVector2(0f, 1f), origin);

        /// <summary>Godot's <c>Transform2D(rotation, position)</c> with an optional scale.</summary>
        public static GTransform2D From(float rotation, GVector2 scale, GVector2 origin)
        {
            float c = MathF.Cos(rotation), s = MathF.Sin(rotation);
            return new GTransform2D(new GVector2(c * scale.X, s * scale.X), new GVector2(-s * scale.Y, c * scale.Y), origin);
        }

        /// <summary>The identity.</summary>
        public static readonly GTransform2D Identity = Translation(GVector2.Zero);

        /// <summary>Godot <c>basis_xform</c>.</summary>
        public GVector2 BasisXform(GVector2 v) =>
            new GVector2((float)((float)(Col0.X * v.X) + (float)(Col1.X * v.Y)), (float)((float)(Col0.Y * v.X) + (float)(Col1.Y * v.Y)));
        /// <summary>Godot <c>basis_xform_inv</c>.</summary>
        public GVector2 BasisXformInv(GVector2 v) => new GVector2(Col0.Dot(v), Col1.Dot(v));
        /// <summary>Godot <c>xform</c>.</summary>
        public GVector2 Xform(GVector2 v) => BasisXform(v) + Origin;

        /// <summary>A copy with another origin.</summary>
        public GTransform2D WithOrigin(GVector2 o) => new GTransform2D(Col0, Col1, o);

        /// <summary>Godot <c>affine_inverse</c>.</summary>
        public GTransform2D AffineInverse()
        {
            float det = (float)((float)(Col0.X * Col1.Y) - (float)(Col0.Y * Col1.X));
            float idet = 1f / det;
            // Swap [0][0] and [1][1], then scale the columns by (idet, -idet) and (-idet, idet).
            var c0 = new GVector2(Col1.Y * idet, Col0.Y * -idet);
            var c1 = new GVector2(Col1.X * -idet, Col0.X * idet);
            var inv = new GTransform2D(c0, c1, GVector2.Zero);
            return inv.WithOrigin(inv.BasisXform(-Origin));
        }

        /// <summary>Godot <c>operator*</c>: this applied after <paramref name="b"/>.</summary>
        public static GTransform2D operator *(GTransform2D a, GTransform2D b) =>
            new GTransform2D(a.BasisXform(b.Col0), a.BasisXform(b.Col1), a.Xform(b.Origin));

        /// <summary>Godot <c>xform</c> of a rectangle: the box around its four transformed corners.</summary>
        public GRect2 Xform(GRect2 r)
        {
            GVector2 x = Col0 * r.Size.X, y = Col1 * r.Size.Y, pos = Xform(r.Position);
            return new GRect2(pos, GVector2.Zero).ExpandTo(pos + x).ExpandTo(pos + y).ExpandTo(pos + x + y);
        }
    }

    /// <summary>Godot <c>Rect2</c>: position and size, single precision.</summary>
    public readonly struct GRect2
    {
        /// <summary>Top-left corner and size.</summary>
        public readonly GVector2 Position, Size;

        /// <summary>Creates a rectangle.</summary>
        public GRect2(GVector2 position, GVector2 size) { Position = position; Size = size; }

        /// <summary>The far corner.</summary>
        public GVector2 End => Position + Size;

        /// <summary>Godot <c>expand_to</c>.</summary>
        public GRect2 ExpandTo(GVector2 v)
        {
            GVector2 begin = Position, end = Position + Size;
            begin = new GVector2(MathF.Min(begin.X, v.X), MathF.Min(begin.Y, v.Y));
            end = new GVector2(MathF.Max(end.X, v.X), MathF.Max(end.Y, v.Y));
            return new GRect2(begin, end - begin);
        }

        /// <summary>Godot <c>merge</c>.</summary>
        public GRect2 Merge(GRect2 o)
        {
            var p = new GVector2(MathF.Min(o.Position.X, Position.X), MathF.Min(o.Position.Y, Position.Y));
            var e = new GVector2(MathF.Max(o.Position.X + o.Size.X, Position.X + Size.X), MathF.Max(o.Position.Y + o.Size.Y, Position.Y + Size.Y));
            return new GRect2(p, e - p);
        }

        /// <summary>Godot <c>grow</c>.</summary>
        public GRect2 Grow(float by) => new GRect2(new GVector2(Position.X - by, Position.Y - by), new GVector2((float)(Size.X + (float)(by * 2f)), (float)(Size.Y + (float)(by * 2f))));

        /// <summary>A copy moved by <paramref name="d"/>.</summary>
        public GRect2 Offset(GVector2 d) => new GRect2(Position + d, Size);

        /// <summary>Godot <c>intersects</c> (touching edges do not count).</summary>
        public bool Intersects(GRect2 o) =>
            !(Position.X >= (float)(o.Position.X + o.Size.X) || (float)(Position.X + Size.X) <= o.Position.X ||
              Position.Y >= (float)(o.Position.Y + o.Size.Y) || (float)(Position.Y + Size.Y) <= o.Position.Y);

        /// <summary>Godot <c>Rect2::intersects_segment</c>: the entry point and the face normal there.</summary>
        public bool IntersectsSegment(GVector2 from, GVector2 to, out GVector2 pos, out GVector2 normal)
        {
            pos = default; normal = default;
            float min = 0f, max = 1f;
            int axis = 0;
            float sign = 0f;
            for (int i = 0; i < 2; i++)
            {
                float segFrom = from[i], segTo = to[i], boxBegin = Position[i], boxEnd = boxBegin + Size[i];
                float cmin, cmax, csign;
                if (segFrom < segTo)
                {
                    if (segFrom > boxEnd || segTo < boxBegin) return false;
                    float length = segTo - segFrom;
                    cmin = segFrom < boxBegin ? (float)(boxBegin - segFrom) / length : 0f;
                    cmax = segTo > boxEnd ? (float)(boxEnd - segFrom) / length : 1f;
                    csign = -1f;
                }
                else
                {
                    if (segTo > boxEnd || segFrom < boxBegin) return false;
                    float length = segTo - segFrom;
                    cmin = segFrom > boxEnd ? (float)(boxEnd - segFrom) / length : 0f;
                    cmax = segTo < boxBegin ? (float)(boxBegin - segFrom) / length : 1f;
                    csign = 1f;
                }
                if (cmin > min) { min = cmin; axis = i; sign = csign; }
                if (cmax < max) max = cmax;
                if (max < min) return false;
            }
            GVector2 rel = to - from;
            normal = axis == 0 ? new GVector2(sign, 0f) : new GVector2(0f, sign);
            pos = from + rel * min;
            return true;
        }
    }
}
