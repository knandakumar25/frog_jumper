using System;

namespace AxiomForce.GodotCompat.Physics
{
    /// <summary>Receives contact pairs from the solver: a point on shape A and the matching point on shape B (Godot <c>CallbackResult</c>).</summary>
    public interface IGodotContactSink
    {
        /// <summary>One contact: <paramref name="a"/> on shape A, <paramref name="b"/> on shape B.</summary>
        void Contact(GVector2 a, GVector2 b);
    }

    /// <summary>Godot's in/out separating axis hint (<c>Vector2 *r_sep_axis</c>): a found axis is reused by the next call.</summary>
    public sealed class GodotSepAxis
    {
        /// <summary>The axis, or zero for none.</summary>
        public GVector2 Value;
    }

    /// <summary>
    /// Godot 4.7.2's 2D collision solver (<c>godot_collision_solver_2d.cpp</c> and <c>godot_collision_solver_2d_sat.cpp</c>)
    /// for segments, circles and rectangles: separating-axis tests with optional motion (cast) and margin, and Godot's
    /// contact generation from support points.
    /// </summary>
    /// <remarks>
    /// Phase 5c. Godot picks one of five template variants per call (with or without motion on each shape, with or
    /// without margin); here those are run-time flags with the same effect. The axis test order, the
    /// <c>best_axis</c> rule, the support thresholds and the contact clipping are Godot's, in single precision.
    /// </remarks>
    public static class GodotCollisionSolver2D
    {
        /// <summary>
        /// Godot <c>GodotCollisionSolver2D::solve</c>: true when shape A (moving by <paramref name="motionA"/>, grown by
        /// <paramref name="marginA"/>) touches shape B. Contacts go to <paramref name="sink"/> as (point on A, point on B).
        /// </summary>
        public static bool Solve(GodotShape2D shapeA, GTransform2D xfA, GVector2 motionA, GodotShape2D shapeB, GTransform2D xfB, GVector2 motionB,
            IGodotContactSink? sink, GodotSepAxis? sepAxis, float marginA = 0f, float marginB = 0f)
        {
            // solve() swaps so that the lower shape type comes first, and the SAT entry point swaps again the same way;
            // both swaps are on the same condition, so one swap here with the swap flag on the collector is equivalent.
            bool swap = false;
            if (shapeA.Type > shapeB.Type)
            {
                (shapeA, shapeB) = (shapeB, shapeA);
                (xfA, xfB) = (xfB, xfA);
                (motionA, motionB) = (motionB, motionA);
                (marginA, marginB) = (marginB, marginA);
                swap = true;
            }
            var collector = new Collector { Sink = sink, Swap = swap, SepAxis = sepAxis };
            bool withMargin = marginA != 0f || marginB != 0f;
            var sep = new Separator(shapeA, xfA, shapeB, xfB, collector, motionA, motionB, marginA, marginB,
                motionA != GVector2.Zero, motionB != GVector2.Zero, withMargin);
            switch (shapeA.Type, shapeB.Type)
            {
                case (GodotShapeType.Segment, GodotShapeType.Segment): SegmentSegment(sep); break;
                case (GodotShapeType.Segment, GodotShapeType.Circle): SegmentCircle(sep); break;
                case (GodotShapeType.Segment, GodotShapeType.Rectangle): SegmentRectangle(sep); break;
                case (GodotShapeType.Circle, GodotShapeType.Circle): CircleCircle(sep); break;
                case (GodotShapeType.Circle, GodotShapeType.Rectangle): CircleRectangle(sep); break;
                case (GodotShapeType.Rectangle, GodotShapeType.Rectangle): RectangleRectangle(sep); break;
            }
            return collector.Collided;
        }

        /// <summary>Godot <c>_CollectorCallback2D</c>.</summary>
        private sealed class Collector
        {
            public IGodotContactSink? Sink;
            public bool Swap, Collided;
            public GVector2 Normal;
            public GodotSepAxis? SepAxis;

            public void Call(GVector2 a, GVector2 b)
            {
                if (Swap) Sink!.Contact(b, a);
                else Sink!.Contact(a, b);
            }
        }

        /// <summary>Godot <c>SeparatorAxisTest2D</c>.</summary>
        private sealed class Separator
        {
            public readonly GodotShape2D A, B;
            public readonly GTransform2D XfA, XfB;
            public readonly GVector2 MotionA, MotionB;
            public readonly float MarginA, MarginB;
            public readonly bool CastA, CastB, WithMargin;
            private readonly Collector _cb;
            private float _bestDepth = 1e15f;
            private GVector2 _bestAxis;

            public Separator(GodotShape2D a, GTransform2D xfA, GodotShape2D b, GTransform2D xfB, Collector cb, GVector2 motionA, GVector2 motionB,
                float marginA, float marginB, bool castA, bool castB, bool withMargin)
            {
                A = a; B = b; XfA = xfA; XfB = xfB; _cb = cb; MotionA = motionA; MotionB = motionB;
                MarginA = marginA; MarginB = marginB; CastA = castA; CastB = castB; WithMargin = withMargin;
            }

            public bool TestPreviousAxis() =>
                _cb.SepAxis == null || _cb.SepAxis.Value == GVector2.Zero || TestAxis(_cb.SepAxis.Value);

            public bool TestCast()
            {
                if (CastA)
                {
                    GVector2 na = MotionA.Normalized();
                    if (!TestAxis(na) || !TestAxis(na.Orthogonal())) return false;
                }
                if (CastB)
                {
                    GVector2 nb = MotionB.Normalized();
                    if (!TestAxis(nb) || !TestAxis(nb.Orthogonal())) return false;
                }
                return true;
            }

            public bool TestAxis(GVector2 axis)
            {
                if (GMath.IsZeroApprox(axis.X) && GMath.IsZeroApprox(axis.Y)) axis = new GVector2(0f, 1f);
                float minA, maxA, minB, maxB;
                if (CastA) A.ProjectRangeCast(MotionA, axis, XfA, out minA, out maxA);
                else A.ProjectRange(axis, XfA, out minA, out maxA);
                if (CastB) B.ProjectRangeCast(MotionB, axis, XfB, out minB, out maxB);
                else B.ProjectRange(axis, XfB, out minB, out maxB);
                if (WithMargin)
                {
                    minA -= MarginA; maxA += MarginA;
                    minB -= MarginB; maxB += MarginB;
                }
                minB -= (float)((float)(maxA - minA) * 0.5f);
                maxB += (float)((float)(maxA - minA) * 0.5f);
                float dmin = (float)(minB - (float)((float)(minA + maxA) * 0.5f));
                float dmax = (float)(maxB - (float)((float)(minA + maxA) * 0.5f));
                if (dmin > 0f || dmax < 0f)
                {
                    if (_cb.SepAxis != null) _cb.SepAxis.Value = axis;
                    return false;   // separated on this axis
                }
                dmin = MathF.Abs(dmin);
                if (dmax < dmin)
                {
                    if (dmax < _bestDepth) { _bestDepth = dmax; _bestAxis = axis; }
                }
                else if (dmin < _bestDepth)
                {
                    _bestDepth = dmin;
                    _bestAxis = -axis;   // kept as A's axis
                }
                return true;
            }

            /// <summary>Godot's <c>TEST_POINT</c>: the axis between two points, with each combination of motions; false when separated.</summary>
            public bool TestPoint(GVector2 a, GVector2 b) =>
                TestAxis((a - b).Normalized()) &&
                (!CastA || TestAxis((a + MotionA - b).Normalized())) &&
                (!CastB || TestAxis((a - (b + MotionB)).Normalized())) &&
                (!(CastA && CastB) || TestAxis((a + MotionA - (b + MotionB)).Normalized()));

            public void GenerateContacts()
            {
                if (_bestAxis == GVector2.Zero) return;
                _cb.Collided = true;
                if (_cb.Sink == null) return;   // only "does it collide", no contacts wanted
                Span<GVector2> sa = stackalloc GVector2[2];
                Span<GVector2> sb = stackalloc GVector2[2];
                int na;
                if (CastA) na = A.GetSupportsTransformedCast(MotionA, -_bestAxis, XfA, sa);
                else
                {
                    na = A.GetSupports(XfA.BasisXformInv(-_bestAxis).Normalized(), sa);
                    for (int i = 0; i < na; i++) sa[i] = XfA.Xform(sa[i]);
                }
                if (WithMargin) for (int i = 0; i < na; i++) sa[i] = sa[i] + -_bestAxis * MarginA;
                int nb;
                if (CastB) nb = B.GetSupportsTransformedCast(MotionB, _bestAxis, XfB, sb);
                else
                {
                    nb = B.GetSupports(XfB.BasisXformInv(_bestAxis).Normalized(), sb);
                    for (int i = 0; i < nb; i++) sb[i] = XfB.Xform(sb[i]);
                }
                if (WithMargin) for (int i = 0; i < nb; i++) sb[i] = sb[i] + _bestAxis * MarginB;
                _cb.Normal = _bestAxis;
                GenerateFromSupports(sa, na, sb, nb, _cb);
                if (_cb.SepAxis != null && _cb.SepAxis.Value != GVector2.Zero) _cb.SepAxis.Value = GVector2.Zero;   // invalidate the hint
            }
        }

        /// <summary>Godot <c>_generate_contacts_from_supports</c>: point-point, point-edge or edge-edge, with the fewer-points side first.</summary>
        private static void GenerateFromSupports(Span<GVector2> pa, int na, Span<GVector2> pb, int nb, Collector c)
        {
            if (na > nb)
            {
                c.Swap = !c.Swap;
                c.Normal = -c.Normal;
                var t = pa; pa = pb; pb = t;
                (na, nb) = (nb, na);
            }
            if (na == 1 && nb == 1) c.Call(pa[0], pb[0]);
            else if (na == 1) c.Call(pa[0], GodotGeometry2D.ClosestPointToSegmentUncapped(pa[0], pb[0], pb[1]));
            else EdgeEdge(pa, pb, c);
        }

        /// <summary>Godot <c>_generate_contacts_edge_edge</c>: the two middle points along the edge, each projected onto the other edge.</summary>
        private static void EdgeEdge(Span<GVector2> pa, Span<GVector2> pb, Collector c)
        {
            GVector2 n = c.Normal, t = n.Orthogonal();
            float dA = n.Dot(pa[0]), dB = n.Dot(pb[0]);
            Span<(float d, bool a, int idx)> dvec = stackalloc (float, bool, int)[4];
            dvec[0] = (t.Dot(pa[0]), true, 0);
            dvec[1] = (t.Dot(pa[1]), true, 1);
            dvec[2] = (t.Dot(pb[0]), false, 0);
            dvec[3] = (t.Dot(pb[1]), false, 1);
            SortByD(dvec);
            for (int i = 1; i <= 2; i++)
            {
                if (dvec[i].a)
                {
                    GVector2 a = pa[dvec[i].idx], b = n.PlaneProject(dB, a);
                    if (n.Dot(a) > n.Dot(b) - 0.00001) continue;   // Godot: CMP_EPSILON is a double, so this compares in double
                    c.Call(a, b);
                }
                else
                {
                    GVector2 b = pb[dvec[i].idx], a = n.PlaneProject(dA, b);
                    if (n.Dot(a) > n.Dot(b) - 0.00001) continue;   // Godot: CMP_EPSILON is a double, so this compares in double
                    c.Call(a, b);
                }
            }
        }

        /// <summary>
        /// Sorts four entries by distance the way Godot's <c>SortArray</c> does for so few items (insertion sort, which
        /// keeps equal entries in their original order).
        /// </summary>
        private static void SortByD(Span<(float d, bool a, int idx)> v)
        {
            for (int i = 1; i < v.Length; i++)
            {
                var x = v[i];
                int j = i - 1;
                while (j >= 0 && x.d < v[j].d) { v[j + 1] = v[j]; j--; }
                v[j + 1] = x;
            }
        }

        private static void SegmentSegment(Separator s)
        {
            var a = (GodotSegmentShape2D)s.A;
            var b = (GodotSegmentShape2D)s.B;
            if (!s.TestPreviousAxis() || !s.TestCast()) return;
            if (!s.TestAxis(a.XformedNormal(s.XfA)) || !s.TestAxis(b.XformedNormal(s.XfB))) return;
            if (s.WithMargin)
            {
                GVector2 aa = s.XfA.Xform(a.A), ab = s.XfA.Xform(a.B), ba = s.XfB.Xform(b.A), bb = s.XfB.Xform(b.B);
                if (!s.TestPoint(aa, ba) || !s.TestPoint(aa, bb) || !s.TestPoint(ab, ba) || !s.TestPoint(ab, bb)) return;
            }
            s.GenerateContacts();
        }

        private static void SegmentCircle(Separator s)
        {
            var a = (GodotSegmentShape2D)s.A;
            if (!s.TestPreviousAxis() || !s.TestCast()) return;
            if (!s.TestAxis((s.XfA.Xform(a.B) - s.XfA.Xform(a.A)).Normalized().Orthogonal())) return;
            if (!s.TestPoint(s.XfA.Xform(a.A), s.XfB.Origin)) return;
            if (!s.TestPoint(s.XfA.Xform(a.B), s.XfB.Origin)) return;
            s.GenerateContacts();
        }

        private static void SegmentRectangle(Separator s)
        {
            var a = (GodotSegmentShape2D)s.A;
            var b = (GodotRectangleShape2D)s.B;
            if (!s.TestPreviousAxis() || !s.TestCast()) return;
            if (!s.TestAxis(a.XformedNormal(s.XfA))) return;
            if (!s.TestAxis(s.XfB.Col0.Normalized()) || !s.TestAxis(s.XfB.Col1.Normalized())) return;
            if (s.WithMargin)
            {
                GTransform2D inv = s.XfB.AffineInverse();
                GVector2 pa = s.XfA.Xform(a.A), pb = s.XfA.Xform(a.B);
                if (!s.TestAxis(b.CircleAxis(s.XfB, inv, pa)) || !s.TestAxis(b.CircleAxis(s.XfB, inv, pb))) return;
                if (s.CastA && (!s.TestAxis(b.CircleAxis(s.XfB, inv, pa + s.MotionA)) || !s.TestAxis(b.CircleAxis(s.XfB, inv, pb + s.MotionA)))) return;
                if (s.CastB && (!s.TestAxis(b.CircleAxis(s.XfB, inv, pa - s.MotionB)) || !s.TestAxis(b.CircleAxis(s.XfB, inv, pb - s.MotionB)))) return;
                if (s.CastA && s.CastB && (!s.TestAxis(b.CircleAxis(s.XfB, inv, pa - s.MotionB + s.MotionA)) || !s.TestAxis(b.CircleAxis(s.XfB, inv, pb - s.MotionB + s.MotionA)))) return;
            }
            s.GenerateContacts();
        }

        private static void CircleCircle(Separator s)
        {
            if (!s.TestPreviousAxis() || !s.TestCast()) return;
            if (!s.TestPoint(s.XfA.Origin, s.XfB.Origin)) return;
            s.GenerateContacts();
        }

        private static void CircleRectangle(Separator s)
        {
            var b = (GodotRectangleShape2D)s.B;
            if (!s.TestPreviousAxis() || !s.TestCast()) return;
            GVector2 sphere = s.XfA.Origin;
            if (!s.TestAxis(s.XfB.Col0.Normalized()) || !s.TestAxis(s.XfB.Col1.Normalized())) return;
            GTransform2D binv = s.XfB.AffineInverse();
            if (!s.TestAxis(b.CircleAxis(s.XfB, binv, sphere))) return;
            if (s.CastA && !s.TestAxis(b.CircleAxis(s.XfB, binv, sphere + s.MotionA))) return;
            if (s.CastB && !s.TestAxis(b.CircleAxis(s.XfB, binv, sphere - s.MotionB))) return;
            if (s.CastA && s.CastB && !s.TestAxis(b.CircleAxis(s.XfB, binv, sphere - s.MotionB + s.MotionA))) return;
            s.GenerateContacts();
        }

        private static void RectangleRectangle(Separator s)
        {
            var a = (GodotRectangleShape2D)s.A;
            var b = (GodotRectangleShape2D)s.B;
            if (!s.TestPreviousAxis() || !s.TestCast()) return;
            if (!s.TestAxis(s.XfA.Col0.Normalized()) || !s.TestAxis(s.XfA.Col1.Normalized())) return;
            if (!s.TestAxis(s.XfB.Col0.Normalized()) || !s.TestAxis(s.XfB.Col1.Normalized())) return;
            if (s.WithMargin)
            {
                GTransform2D invA = s.XfA.AffineInverse(), invB = s.XfB.AffineInverse();
                if (!s.TestAxis(a.BoxAxis(s.XfA, invA, b, s.XfB, invB))) return;
                if (s.CastA || s.CastB)
                {
                    GTransform2D aofs = s.XfA.WithOrigin(s.XfA.Origin + s.MotionA), bofs = s.XfB.WithOrigin(s.XfB.Origin + s.MotionB);
                    GTransform2D aofsinv = aofs.AffineInverse(), bofsinv = bofs.AffineInverse();
                    if (s.CastA && !s.TestAxis(a.BoxAxis(aofs, aofsinv, b, s.XfB, invB))) return;
                    if (s.CastB && !s.TestAxis(a.BoxAxis(s.XfA, invA, b, bofs, bofsinv))) return;
                    if (s.CastA && s.CastB && !s.TestAxis(a.BoxAxis(aofs, aofsinv, b, bofs, bofsinv))) return;
                }
            }
            s.GenerateContacts();
        }
    }
}
