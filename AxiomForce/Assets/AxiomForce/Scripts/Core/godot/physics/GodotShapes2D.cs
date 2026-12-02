using System;

namespace AxiomForce.GodotCompat.Physics
{
    /// <summary>The shape kinds the game uses, numbered as Godot's <c>PhysicsServer2D::ShapeType</c> (the solver orders pairs by it).</summary>
    public enum GodotShapeType
    {
        /// <summary><c>SegmentShape2D</c> (the laser grid's beam).</summary>
        Segment = 2,
        /// <summary><c>CircleShape2D</c>.</summary>
        Circle = 3,
        /// <summary><c>RectangleShape2D</c>.</summary>
        Rectangle = 4,
    }

    /// <summary>
    /// A Godot 4.7.2 convex 2D shape (<c>GodotShape2D</c> in <c>modules/godot_physics_2d</c>): the projections, support
    /// points and ray test the SAT solver and the space queries call, ported line by line in single precision.
    /// </summary>
    /// <remarks>Phase 5c. Only the three shapes the game builds exist; capsules, convex and concave polygons and world
    /// boundaries are not used by the game and are not ported.</remarks>
    public abstract class GodotShape2D
    {
        /// <summary>Godot's support threshold: a face counts as a support when its normal is this close to the query (a double in Godot, so compared in double).</summary>
        public const double SegmentIsValidSupportThreshold = 0.99998;

        /// <summary><c>segment_is_valid_support_threshold_lower</c> = sqrt(1 - threshold^2), computed in double as Godot does.</summary>
        public static readonly double SegmentIsValidSupportThresholdLower = Math.Sqrt(1.0 - 0.99998 * 0.99998);

        /// <summary>The shape kind.</summary>
        public abstract GodotShapeType Type { get; }

        /// <summary>The shape's bounding box in its own space.</summary>
        public abstract GRect2 Aabb { get; }

        /// <summary>Godot <c>project_range</c>: the shape's extent along <paramref name="normal"/> after <paramref name="xf"/>.</summary>
        public abstract void ProjectRange(GVector2 normal, GTransform2D xf, out float min, out float max);

        /// <summary>Godot <c>get_supports</c>: the farthest point or edge along a normal given in the shape's space.</summary>
        public abstract int GetSupports(GVector2 normal, Span<GVector2> supports);

        /// <summary>Godot <c>intersect_segment</c> in the shape's space: the first hit and the surface normal there.</summary>
        public abstract bool IntersectSegment(GVector2 begin, GVector2 end, out GVector2 point, out GVector2 normal);

        /// <summary>Godot <c>contains_point</c> in the shape's space.</summary>
        public abstract bool ContainsPoint(GVector2 p);

        /// <summary>Godot <c>project_range_cast</c>: the range swept while moving by <paramref name="cast"/>.</summary>
        public void ProjectRangeCast(GVector2 cast, GVector2 normal, GTransform2D xf, out float min, out float max)
        {
            ProjectRange(normal, xf, out float mina, out float maxa);
            ProjectRange(normal, xf.WithOrigin(xf.Origin + cast), out float minb, out float maxb);
            min = MathF.Min(mina, minb);
            max = MathF.Max(maxa, maxb);
        }

        /// <summary>Godot <c>get_supports_transformed_cast</c>: supports in world space, stretched by the motion.</summary>
        public int GetSupportsTransformedCast(GVector2 cast, GVector2 normal, GTransform2D xf, Span<GVector2> s)
        {
            int amount = GetSupports(xf.BasisXformInv(normal).Normalized(), s);
            for (int i = 0; i < amount; i++) s[i] = xf.Xform(s[i]);
            if (amount == 1)
            {
                if (MathF.Abs(normal.Dot(cast.Normalized())) < SegmentIsValidSupportThresholdLower)
                {
                    amount = 2;   // parallel: the support becomes a line along the cast
                    s[1] = s[0] + cast;
                }
                else if (cast.Dot(normal) > 0) s[0] = s[0] + cast;
            }
            else
            {
                if (MathF.Abs(normal.Dot(cast.Normalized())) < SegmentIsValidSupportThresholdLower)
                {
                    if ((s[1] - s[0]).Dot(cast) > 0) s[1] = s[1] + cast;
                    else s[0] = s[0] + cast;
                }
                else if (cast.Dot(normal) > 0)
                {
                    s[0] = s[0] + cast;
                    s[1] = s[1] + cast;
                }
            }
            return amount;
        }
    }

    /// <summary>Godot <c>SegmentShape2D</c> (points A and B; normal = (B - A) orthogonal, not normalised, as Godot keeps it).</summary>
    public sealed class GodotSegmentShape2D : GodotShape2D
    {
        /// <summary>End points and Godot's stored normal.</summary>
        public readonly GVector2 A, B, N;
        private readonly GRect2 _aabb;

        /// <summary>Creates the segment from A to B.</summary>
        public GodotSegmentShape2D(GVector2 a, GVector2 b)
        {
            A = a; B = b; N = (b - a).Orthogonal();
            var r = new GRect2(a, GVector2.Zero).ExpandTo(b);
            // Godot gives a flat segment a 0.001 thickness so its box is never empty.
            _aabb = new GRect2(r.Position, new GVector2(r.Size.X == 0 ? 0.001f : r.Size.X, r.Size.Y == 0 ? 0.001f : r.Size.Y));
        }

        /// <inheritdoc />
        public override GodotShapeType Type => GodotShapeType.Segment;
        /// <inheritdoc />
        public override GRect2 Aabb => _aabb;

        /// <summary>Godot <c>get_xformed_normal</c>.</summary>
        public GVector2 XformedNormal(GTransform2D xf) => (xf.Xform(B) - xf.Xform(A)).Normalized().Orthogonal();

        /// <inheritdoc />
        public override void ProjectRange(GVector2 normal, GTransform2D xf, out float min, out float max)
        {
            max = normal.Dot(xf.Xform(A));
            min = normal.Dot(xf.Xform(B));
            if (max < min) (max, min) = (min, max);
        }

        /// <inheritdoc />
        public override int GetSupports(GVector2 normal, Span<GVector2> s)
        {
            if (MathF.Abs(normal.Dot(N)) > SegmentIsValidSupportThreshold) { s[0] = A; s[1] = B; return 2; }
            s[0] = normal.Dot(B - A) > 0 ? B : A;
            return 1;
        }

        /// <inheritdoc />
        public override bool ContainsPoint(GVector2 p) => false;

        /// <inheritdoc />
        public override bool IntersectSegment(GVector2 begin, GVector2 end, out GVector2 point, out GVector2 normal)
        {
            normal = default;
            if (!GodotGeometry2D.SegmentIntersectsSegment(begin, end, A, B, out point)) return false;
            normal = N.Dot(begin) > N.Dot(A) ? N : -N;
            return true;
        }
    }

    /// <summary>Godot <c>CircleShape2D</c>.</summary>
    public sealed class GodotCircleShape2D : GodotShape2D
    {
        /// <summary>The radius in pixels.</summary>
        public readonly float Radius;

        /// <summary>Creates a circle.</summary>
        public GodotCircleShape2D(float radius) { Radius = radius; }

        /// <inheritdoc />
        public override GodotShapeType Type => GodotShapeType.Circle;
        /// <inheritdoc />
        public override GRect2 Aabb => new GRect2(new GVector2(-Radius, -Radius), new GVector2(Radius * 2, Radius * 2));

        /// <inheritdoc />
        public override void ProjectRange(GVector2 normal, GTransform2D xf, out float min, out float max)
        {
            float d = normal.Dot(xf.Origin);
            float scale = xf.BasisXformInv(normal).Length();   // the circle's scale along this direction
            min = (float)(d - (float)(Radius * scale));
            max = (float)(d + (float)(Radius * scale));
        }

        /// <inheritdoc />
        public override int GetSupports(GVector2 normal, Span<GVector2> s) { s[0] = normal * Radius; return 1; }

        /// <inheritdoc />
        public override bool ContainsPoint(GVector2 p) => p.LengthSquared() < (float)(Radius * Radius);

        /// <inheritdoc />
        public override bool IntersectSegment(GVector2 begin, GVector2 end, out GVector2 point, out GVector2 normal)
        {
            point = default; normal = default;
            GVector2 lineVec = end - begin;
            float a = lineVec.Dot(lineVec);
            float b = 2 * begin.Dot(lineVec);
            float c = (float)(begin.Dot(begin) - (float)(Radius * Radius));
            float sqrtterm = (float)((float)(b * b) - (float)((float)(4 * a) * c));
            if (sqrtterm < 0) return false;
            sqrtterm = MathF.Sqrt(sqrtterm);
            float res = (float)(-b - sqrtterm) / (float)(2 * a);
            if (res < 0 || res > 1.0 + 0.00001) return false;   // Godot: real_t against 1 + CMP_EPSILON in double
            point = begin + lineVec * res;
            normal = point.Normalized();
            return true;
        }
    }

    /// <summary>Godot <c>RectangleShape2D</c> (stored as half extents, centred on its origin).</summary>
    public sealed class GodotRectangleShape2D : GodotShape2D
    {
        /// <summary>Half the size.</summary>
        public readonly GVector2 HalfExtents;

        /// <summary>Creates a rectangle from its full <paramref name="size"/>, as <c>RectangleShape2D.size</c> is set.</summary>
        public GodotRectangleShape2D(GVector2 size) { HalfExtents = size * 0.5f; }

        /// <inheritdoc />
        public override GodotShapeType Type => GodotShapeType.Rectangle;
        /// <inheritdoc />
        public override GRect2 Aabb => new GRect2(-HalfExtents, HalfExtents * 2f);

        /// <inheritdoc />
        public override void ProjectRange(GVector2 normal, GTransform2D xf, out float min, out float max)
        {
            max = -1e20f;
            min = 1e20f;
            for (int i = 0; i < 4; i++)
            {
                float d = normal.Dot(xf.Xform(new GVector2(((i & 1) * 2 - 1) * HalfExtents.X, ((i >> 1) * 2 - 1) * HalfExtents.Y)));
                if (d > max) max = d;
                if (d < min) min = d;
            }
        }

        /// <inheritdoc />
        public override int GetSupports(GVector2 normal, Span<GVector2> s)
        {
            for (int i = 0; i < 2; i++)
            {
                float dp = normal[i];   // the axis (1, 0) or (0, 1) dotted with the normal
                if (MathF.Abs(dp) <= SegmentIsValidSupportThreshold) continue;
                float sgn = dp > 0 ? 1f : -1f;
                s[0] = GVector2.Zero.With(i, HalfExtents[i] * sgn).With(i ^ 1, HalfExtents[i ^ 1]);
                s[1] = GVector2.Zero.With(i, HalfExtents[i] * sgn).With(i ^ 1, -HalfExtents[i ^ 1]);
                return 2;
            }
            s[0] = new GVector2(normal.X < 0 ? -HalfExtents.X : HalfExtents.X, normal.Y < 0 ? -HalfExtents.Y : HalfExtents.Y);
            return 1;
        }

        /// <inheritdoc />
        public override bool ContainsPoint(GVector2 p) =>
            p.X >= -HalfExtents.X && p.X < HalfExtents.X && p.Y >= -HalfExtents.Y && p.Y < HalfExtents.Y;

        /// <inheritdoc />
        public override bool IntersectSegment(GVector2 begin, GVector2 end, out GVector2 point, out GVector2 normal) =>
            Aabb.IntersectsSegment(begin, end, out point, out normal);

        /// <summary>Godot <c>get_circle_axis</c>: from the circle centre towards the nearest corner region.</summary>
        public GVector2 CircleAxis(GTransform2D xf, GTransform2D xfInv, GVector2 circle)
        {
            GVector2 local = xfInv.Xform(circle);
            var he = new GVector2(local.X < 0 ? -HalfExtents.X : HalfExtents.X, local.Y < 0 ? -HalfExtents.Y : HalfExtents.Y);
            return (xf.Xform(he) - circle).Normalized();
        }

        /// <summary>Godot <c>get_box_axis</c>: between the two boxes' facing corners.</summary>
        public GVector2 BoxAxis(GTransform2D xf, GTransform2D xfInv, GodotRectangleShape2D b, GTransform2D bXf, GTransform2D bXfInv)
        {
            GVector2 lv = xfInv.Xform(bXf.Origin);
            GVector2 a = xf.Xform(new GVector2(lv.X < 0 ? -HalfExtents.X : HalfExtents.X, lv.Y < 0 ? -HalfExtents.Y : HalfExtents.Y));
            GVector2 lb = bXfInv.Xform(xf.Origin);
            GVector2 bb = bXf.Xform(new GVector2(lb.X < 0 ? -b.HalfExtents.X : b.HalfExtents.X, lb.Y < 0 ? -b.HalfExtents.Y : b.HalfExtents.Y));
            return (a - bb).Normalized();
        }
    }

    /// <summary>The Godot <c>Geometry2D</c> helpers the physics port needs.</summary>
    public static class GodotGeometry2D
    {
        /// <summary>Godot <c>get_closest_point_to_segment_uncapped</c>.</summary>
        public static GVector2 ClosestPointToSegmentUncapped(GVector2 point, GVector2 a, GVector2 b)
        {
            GVector2 p = point - a, n = b - a;
            float l2 = n.LengthSquared();
            if (l2 < 1e-20f) return a;
            float d = n.Dot(p) / l2;
            return a + n * d;
        }

        /// <summary>Godot <c>segment_intersects_segment</c>.</summary>
        public static bool SegmentIntersectsSegment(GVector2 fromA, GVector2 toA, GVector2 fromB, GVector2 toB, out GVector2 result)
        {
            result = default;
            GVector2 b = toA - fromA, c = fromB - fromA, d = toB - fromA;
            float abLen = b.Dot(b);
            if (abLen <= 0) return false;
            GVector2 bn = b / abLen;
            c = new GVector2((float)((float)(c.X * bn.X) + (float)(c.Y * bn.Y)), (float)((float)(c.Y * bn.X) - (float)(c.X * bn.Y)));
            d = new GVector2((float)((float)(d.X * bn.X) + (float)(d.Y * bn.Y)), (float)((float)(d.Y * bn.X) - (float)(d.X * bn.Y)));
            float eps = GVector2.CmpEpsilon;
            if ((c.Y < -eps && d.Y < -eps) || (c.Y > eps && d.Y > eps)) return false;
            if (GMath.IsEqualApprox(c.Y, d.Y)) return false;
            float abPos = (float)(d.X + (float)((float)((float)(c.X - d.X) * d.Y) / (float)(d.Y - c.Y)));
            if (abPos < 0 || abPos > 1) return false;
            result = fromA + b * abPos;
            return true;
        }
    }
}
