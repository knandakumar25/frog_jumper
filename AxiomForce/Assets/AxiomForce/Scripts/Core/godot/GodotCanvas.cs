using System;
using System.Collections.Generic;

namespace AxiomForce.GodotCompat
{
    /// <summary>
    /// Engine-free twin of Godot's <c>CanvasItem._draw</c> shape functions. Each call turns a Godot draw call
    /// (<c>draw_rect</c>, <c>draw_line</c>, <c>draw_circle</c>, <c>draw_arc</c>, <c>draw_polyline</c>,
    /// <c>draw_colored_polygon</c>, <c>draw_polygon</c>) into triangles and lines in <see cref="Mesh"/>,
    /// using the transform set by <see cref="SetTransform"/> (<c>draw_set_transform</c>).
    /// </summary>
    /// <remarks>
    /// Phase 5b. Ported from Godot 4.7.2 <c>RendererCanvasCull</c> (<c>canvas_item_add_line</c>,
    /// <c>canvas_item_add_polyline</c>, <c>canvas_item_get_compensated_antialiasing_width</c>) and
    /// <c>CanvasItem::draw_*</c>: the same vertices, the same triangle layout and the same feather
    /// (anti-aliasing) strips, so a GPU rasterizes the same pixels. Positions are Godot pixels and all
    /// arithmetic is 32-bit float, as in the engine. The pixel gates are the <c>p5_draw_shapes</c> and
    /// <c>p5_draw_aa</c> parity jobs. Thin (width -1) lines are drawn as 1 px quads. Godot draws GPU lines; Unity's
    /// D3D11 lines come out 2 px wide (multisampled rectangle rule), so they cannot stand in. The quads match exactly at
    /// scale 1, but a quad is 1 Godot pixel wide, so on a down-scaled window a line on a pixel boundary can miss every
    /// pixel centre (docs/PHASE5_NOTES.md, 5j).
    /// </remarks>
    public sealed class GodotCanvas
    {
        /// <summary>Points on a filled circle, as in Godot's <c>canvas_item_add_circle</c>.</summary>
        public const int CirclePoints = 64;

        /// <summary>Width, in pixels, of the transparent border added around anti-aliased shapes (Godot <c>FEATHER_SIZE</c>).</summary>
        public const float FeatherSize = 1.25f;

        private const float CmpEpsilon = 0.00001f;
        private const float Tau = (float)(Math.PI * 2);

        private float _a = 1, _b, _c, _d = 1, _tx, _ty; // x' = a*x + c*y + tx; y' = b*x + d*y + ty

        /// <summary>The geometry drawn so far.</summary>
        public GodotCanvasMesh Mesh { get; } = new GodotCanvasMesh();

        /// <summary>Starts a new frame of drawing: clears the mesh and resets the transform.</summary>
        public void Begin() { Mesh.Clear(); SetTransform(0, 0, 0, 1, 1); }

        /// <summary>
        /// Godot <c>draw_set_transform(position, rotation, scale)</c>: later shapes are scaled, then rotated
        /// (radians, clockwise on screen), then moved.
        /// </summary>
        public void SetTransform(float posX, float posY, float rotation, float scaleX, float scaleY)
        {
            float cos = MathF.Cos(rotation), sin = MathF.Sin(rotation);
            _a = cos * scaleX; _b = sin * scaleX;
            _c = -sin * scaleY; _d = cos * scaleY;
            _tx = posX; _ty = posY;
        }

        // ---- small float vector helpers (Godot Vector2 semantics) ----

        private struct P
        {
            public float X, Y;
            public P(float x, float y) { X = x; Y = y; }
            public static P operator +(P a, P b) => new P(a.X + b.X, a.Y + b.Y);
            public static P operator -(P a, P b) => new P(a.X - b.X, a.Y - b.Y);
            public static P operator -(P a) => new P(-a.X, -a.Y);
            public static P operator *(P a, float s) => new P(a.X * s, a.Y * s);
            public float Length() => MathF.Sqrt(X * X + Y * Y);
            /// <summary>Unit vector, or zero for a zero vector (Godot <c>normalized</c>).</summary>
            public P Normalized() { float l = Length(); return l == 0 ? new P(0, 0) : new P(X / l, Y / l); }
            /// <summary>Godot <c>orthogonal()</c>: (y, -x).</summary>
            public P Orthogonal() => new P(Y, -X);
            public float Dot(P o) => X * o.X + Y * o.Y;
            public float Cross(P o) => X * o.Y - Y * o.X;
            public bool IsZeroApprox() => MathF.Abs(X) < CmpEpsilon && MathF.Abs(Y) < CmpEpsilon;
            public bool IsEqualApprox(P o) => Approx(X, o.X) && Approx(Y, o.Y);
        }

        private static bool Approx(float a, float b)
        {
            if (a == b) return true;
            float tol = CmpEpsilon * MathF.Abs(a);
            if (tol < CmpEpsilon) tol = CmpEpsilon;
            return MathF.Abs(a - b) < tol;
        }

        private int V(P p, CanvasColor col) => V(p.X, p.Y, col);

        private int V(float x, float y, CanvasColor col)
            => Mesh.AddVertex(new CanvasVertex(_a * x + _c * y + _tx, _b * x + _d * y + _ty, col.R, col.G, col.B, col.A));

        private int VT(float x, float y, float u, float v, CanvasColor col)
            => Mesh.AddVertex(new CanvasVertex(_a * x + _c * y + _tx, _b * x + _d * y + _ty, col.R, col.G, col.B, col.A, u, v));

        /// <summary>
        /// Godot <c>draw_texture_rect(texture, rect, false, modulate)</c>: the whole texture stretched over the rectangle.
        /// A negative width or height mirrors the image and keeps the rectangle's position, as in Godot.
        /// </summary>
        public void DrawTextureRect(string texture, float x, float y, float w, float h, CanvasColor modulate)
            => DrawTextureRectRegion(texture, x, y, w, h, 0f, 0f, 1f, 1f, modulate);

        /// <summary>
        /// Godot <c>draw_texture_rect_region</c>: the source region (as 0..1 fractions of the texture, so
        /// <c>region / textureSize</c>) stretched over the destination rectangle.
        /// </summary>
        public void DrawTextureRectRegion(string texture, float x, float y, float w, float h, float u0, float v0, float u1, float v1, CanvasColor modulate)
        {
            // Measured against Godot 4.7.2 (p5_draw_textures): a negative size flips the image but keeps the
            // rectangle's position, so the rectangle covers [x, x + |w|], not [x + w, x].
            if (w < 0) { w = -w; (u0, u1) = (u1, u0); }
            if (h < 0) { h = -h; (v0, v1) = (v1, v0); }
            string? prev = Mesh.CurrentTexture;
            Mesh.CurrentTexture = texture;
            Quad(VT(x, y, u0, v0, modulate), VT(x + w, y, u1, v0, modulate), VT(x + w, y + h, u1, v1, modulate), VT(x, y + h, u0, v1, modulate));
            Mesh.CurrentTexture = prev;
        }

        /// <summary>
        /// A Godot <c>Line2D</c> node's mesh: the points joined and capped by <see cref="GodotLine2DBuilder"/>, drawn in one
        /// colour. Not anti-aliased (the node's <c>antialiased</c> is off by default and the game never turns it on).
        /// </summary>
        public void DrawLine2D(float[] xy, CanvasColor color, GodotLine2DBuilder builder)
        {
            builder.Build(xy);
            float[] v = builder.VertexXy;
            int[] idx = builder.Indices;
            if (idx.Length == 0) return;
            var map = new int[v.Length / 2];
            for (int i = 0; i < map.Length; i++) map[i] = V(v[i * 2], v[i * 2 + 1], color);
            for (int i = 0; i + 2 < idx.Length; i += 3) Mesh.AddTriangle(map[idx[i]], map[idx[i + 1]], map[idx[i + 2]]);
        }

        private static CanvasColor Transparent(CanvasColor c) => c.WithAlpha(0f);

        /// <summary>Godot renders a 4-point primitive as two triangles: (0, 1, 2) and (0, 2, 3).</summary>
        private void Quad(int p0, int p1, int p2, int p3)
        {
            Mesh.AddTriangle(p0, p1, p2);
            Mesh.AddTriangle(p0, p2, p3);
        }

        /// <summary>A triangle strip: each vertex after the second makes a triangle with the previous two.</summary>
        private void Strip(List<int> v)
        {
            for (int i = 0; i + 2 < v.Count; i++) Mesh.AddTriangle(v[i], v[i + 1], v[i + 2]);
        }

        /// <summary>Godot <c>draw_rect(rect, color, true)</c>: a filled axis-aligned rectangle.</summary>
        public void DrawRect(float x, float y, float w, float h, CanvasColor color)
        {
            if (w < 0) { x += w; w = -w; }
            if (h < 0) { y += h; h = -h; }
            Quad(V(x, y, color), V(x + w, y, color), V(x + w, y + h, color), V(x, y + h, color));
        }

        /// <summary>
        /// Godot <c>draw_rect(rect, color, false, width)</c>: the outline as a closed polyline through the four
        /// corners, or a filled rectangle grown by half the width when the width covers the whole rectangle.
        /// </summary>
        public void DrawRectOutline(float x, float y, float w, float h, CanvasColor color, float width = -1f, bool antialiased = false)
        {
            if (w < 0) { x += w; w = -w; }
            if (h < 0) { y += h; h = -h; }
            if (width >= w || width >= h)
            {
                float g = 0.5f * width;
                DrawRect(x - g, y - g, w + 2 * g, h + 2 * g, color);
                return;
            }
            DrawPolyline(new[] { x, y, x + w, y, x + w, y + h, x, y + h, x, y }, color, width, antialiased);
        }

        /// <summary>Godot <c>canvas_item_get_compensated_antialiasing_width</c>: thins an anti-aliased line so the feather does not widen it.</summary>
        public static float CompensatedAntialiasingWidth(float width)
        {
            if (width > 0f)
            {
                if (width <= FeatherSize * 2f + CmpEpsilon) return width * 0.5f;
                if (width <= FeatherSize * 4f + CmpEpsilon)
                {
                    // Math::remap(width, F*2, F*4, width*0.5, width - F*0.5)
                    float lo = FeatherSize * 2f, hi = FeatherSize * 4f;
                    float outLo = width * 0.5f, outHi = width - FeatherSize * 0.5f;
                    return outLo + (outHi - outLo) * ((width - lo) / (hi - lo));
                }
                return width - FeatherSize * 0.5f;
            }
            return width;
        }

        /// <summary>
        /// Godot <c>draw_line(from, to, color, width, antialiased)</c> (<c>canvas_item_add_line</c>). A negative width is
        /// a thin line; otherwise a quad of that width centred on the line. Anti-aliased lines add eight feather
        /// pieces (four sides, four corners) that fade to transparent.
        /// </summary>
        public void DrawLine(float x0, float y0, float x1, float y1, CanvasColor color, float width = -1f, bool antialiased = false)
        {
            var from = new P(x0, y0);
            var to = new P(x1, y1);
            P diff = from - to;
            P dir = diff.Orthogonal().Normalized();

            if (antialiased) width = CompensatedAntialiasingWidth(width);

            if (width < 0f)
            {
                // Thin line: drawn as a 1 px quad (see the class remarks); Godot adds no feather for width < 0 either.
                width = 1f;
                antialiased = false;
            }
            P t = dir * width * 0.5f;
            P beginLeft = from + t, beginRight = from - t, endLeft = to + t, endRight = to - t;
            Quad(V(beginLeft, color), V(beginRight, color), V(endRight, color), V(endLeft, color));

            if (!antialiased) return;

            float borderSize = FeatherSize;
            if (0f <= width && width < 1f) borderSize *= width;
            P dir2 = diff.Normalized();
            P border = dir * borderSize;
            P border2 = dir2 * borderSize;
            CanvasColor clear = Transparent(color);

            Quad(V(beginLeft, color), V(beginLeft + border, clear), V(endLeft + border, clear), V(endLeft, color));
            Quad(V(beginRight, color), V(beginRight - border, clear), V(endRight - border, clear), V(endRight, color));
            Quad(V(beginLeft, color), V(beginLeft + border2, clear), V(beginRight + border2, clear), V(beginRight, color));
            Quad(V(endLeft, color), V(endLeft - border2, clear), V(endRight - border2, clear), V(endRight, color));
            Quad(V(beginLeft, color), V(beginLeft + border2, clear), V(beginLeft + border + border2, clear), V(beginLeft + border, clear));
            Quad(V(beginRight, color), V(beginRight + border2, clear), V(beginRight - border + border2, clear), V(beginRight - border, clear));
            Quad(V(endLeft, color), V(endLeft - border2, clear), V(endLeft + border - border2, clear), V(endLeft + border, clear));
            Quad(V(endRight, color), V(endRight - border2, clear), V(endRight - border - border2, clear), V(endRight - border, clear));
        }

        /// <summary>Godot <c>draw_circle(center, radius, color)</c>: a filled 64-point polygon.</summary>
        public void DrawCircle(float cx, float cy, float radius, CanvasColor color)
        {
            var idx = new int[CirclePoints];
            for (int i = 0; i < CirclePoints; i++)
            {
                float angle = i / (float)CirclePoints * Tau;
                idx[i] = V(cx + MathF.Cos(angle) * radius, cy + MathF.Sin(angle) * radius, color);
            }
            for (int i = 1; i < CirclePoints - 1; i++) Mesh.AddTriangle(idx[0], idx[i], idx[i + 1]);
        }

        /// <summary>
        /// Godot <c>draw_arc(center, radius, start, end, pointCount, color, width, antialiased)</c>
        /// (<c>draw_ellipse_arc</c>): a polyline of <paramref name="pointCount"/> points; the angle span is
        /// clamped to one full turn so the arc cannot overlap itself.
        /// </summary>
        public void DrawArc(float cx, float cy, float radius, float startAngle, float endAngle, int pointCount, CanvasColor color, float width = -1f, bool antialiased = false)
        {
            var pts = new float[pointCount * 2];
            float delta = Math.Max(-Tau, Math.Min(Tau, endAngle - startAngle));
            for (int i = 0; i < pointCount; i++)
            {
                float theta = i / (pointCount - 1.0f) * delta + startAngle;
                pts[i * 2] = cx + radius * MathF.Cos(theta);
                pts[i * 2 + 1] = cy + radius * MathF.Sin(theta);
            }
            DrawPolyline(pts, color, width, antialiased);
        }

        /// <summary>Godot <c>compute_polyline_segment_dir</c>.</summary>
        private static P SegmentDir(float[] xy, int i, int n, P prev)
        {
            if (i == n - 1) return prev;
            P d = (new P(xy[i * 2 + 2], xy[i * 2 + 3]) - new P(xy[i * 2], xy[i * 2 + 1])).Normalized();
            return d.IsZeroApprox() ? prev : d;
        }

        /// <summary>
        /// Godot <c>compute_polyline_edge_offset_clamped</c>: the bisector at a joint, stretched by 1 / sin(angle)
        /// so the strip keeps its width, limited to 3 times.
        /// </summary>
        private static P EdgeOffsetClamped(P seg, P prev)
        {
            float length = 1f;
            P bisector = (prev * seg.Length() - seg * prev.Length()).Normalized();
            float angle = MathF.Atan2(bisector.Cross(prev), bisector.Dot(prev));
            float sinAngle = MathF.Sin(angle);
            if (!(MathF.Abs(sinAngle) < CmpEpsilon) && !seg.IsEqualApprox(prev))
            {
                length = 1f / sinAngle;
                length = Math.Max(-3f, Math.Min(3f, length));
            }
            else
            {
                bisector = seg.Orthogonal();
            }
            if (bisector.IsZeroApprox()) bisector = seg.Orthogonal();
            return bisector * length;
        }

        /// <summary>A vertex before it is transformed and added to the mesh.</summary>
        private readonly struct VertexData
        {
            public readonly P Pos;
            public readonly CanvasColor Color;
            public VertexData(P pos, CanvasColor color) { Pos = pos; Color = color; }
        }

        /// <summary>
        /// Godot <c>draw_polyline(points, color, width, antialiased)</c> (<c>canvas_item_add_polyline</c>).
        /// <paramref name="xy"/> holds x,y pairs. A negative width draws thin lines between the points; otherwise
        /// a triangle strip with mitred joints (and, when anti-aliased, two feather strips and end borders).
        /// A polyline whose last point equals its first is a closed loop.
        /// </summary>
        public void DrawPolyline(float[] xy, CanvasColor color, float width = -1f, bool antialiased = false)
        {
            int n = xy.Length / 2;
            if (n < 2) return;
            if (antialiased) width = CompensatedAntialiasingWidth(width);

            if (width < 0)
            {
                // Thin polyline: each segment is a 1 px wide quad, so no joint is built (class remarks).
                for (int i = 0; i < n - 1; i++)
                    DrawLine(xy[i * 2], xy[i * 2 + 1], xy[i * 2 + 2], xy[i * 2 + 3], color, 1f);
                return;
            }

            var first = new P(xy[0], xy[1]);
            var last = new P(xy[(n - 1) * 2], xy[(n - 1) * 2 + 1]);
            bool loop = first.IsEqualApprox(last);
            P firstDir = default, lastDir = default;
            for (int i = 1; i < n; i++)
            {
                firstDir = (new P(xy[i * 2], xy[i * 2 + 1]) - new P(xy[i * 2 - 2], xy[i * 2 - 1])).Normalized();
                if (!firstDir.IsZeroApprox()) break;
            }
            for (int i = n - 1; i >= 1; i--)
            {
                lastDir = (new P(xy[i * 2], xy[i * 2 + 1]) - new P(xy[i * 2 - 2], xy[i * 2 - 1])).Normalized();
                if (!lastDir.IsZeroApprox()) break;
            }

            int pc = n * 2;
            bool extra = antialiased && !loop;
            // Vertices of the middle strip and of the left and right feather strips.
            var mid = new VertexData[pc + (extra ? 4 : 0)];
            var left = new VertexData[pc + (loop ? 0 : 5)];
            var right = new VertexData[pc + (loop ? 0 : 5)];

            float borderSize = FeatherSize;
            if (width < 1f) borderSize *= width;
            CanvasColor clear = Transparent(color);

            P prevDir = default;
            for (int i = 0; i < n; i++)
            {
                bool isFirst = i == 0, isLast = i == n - 1;
                P segDir = SegmentDir(xy, i, n, prevDir);
                if (isFirst && loop) prevDir = lastDir;
                else if (isLast && loop) prevDir = firstDir;

                P baseOffset;
                if (isFirst && !loop) baseOffset = firstDir.Orthogonal();
                else if (isLast && !loop) baseOffset = lastDir.Orthogonal();
                else baseOffset = EdgeOffsetClamped(segDir, prevDir);

                P edge = baseOffset * (width * 0.5f);
                P border = baseOffset * borderSize;
                P pos = new P(xy[i * 2], xy[i * 2 + 1]);
                int j = i * 2 + (extra ? 2 : 0);   // middle strip index
                int k = i * 2 + (loop ? 0 : 2);    // feather strip index

                if (antialiased)
                {
                    mid[j] = new VertexData(pos + edge, color);
                    mid[j + 1] = new VertexData(pos - edge, color);
                    left[k] = new VertexData(pos + edge, color);
                    left[k + 1] = new VertexData(pos + edge + border, clear);
                    right[k] = new VertexData(pos - edge, color);
                    right[k + 1] = new VertexData(pos - edge - border, clear);

                    if (isFirst && !loop)
                    {
                        P beginBorder = -segDir * borderSize;
                        mid[0] = new VertexData(pos + edge + beginBorder, clear);
                        mid[1] = new VertexData(pos - edge + beginBorder, clear);
                        left[0] = new VertexData(pos + edge + beginBorder, clear);
                        left[1] = new VertexData(pos + edge + beginBorder + border, clear);
                        right[0] = new VertexData(pos - edge + beginBorder, clear);
                        right[1] = new VertexData(pos - edge + beginBorder - border, clear);
                    }
                    if (isLast && !loop)
                    {
                        P endBorder = prevDir * borderSize;
                        int e = pc + 2;
                        mid[e] = new VertexData(pos + edge + endBorder, clear);
                        mid[e + 1] = new VertexData(pos - edge + endBorder, clear);
                        left[e] = new VertexData(pos + edge, color);
                        left[e + 1] = new VertexData(pos + edge + endBorder + border, clear);
                        left[e + 2] = new VertexData(pos + edge + endBorder, clear);
                        right[e] = new VertexData(pos - edge, color);
                        right[e + 1] = new VertexData(pos - edge + endBorder - border, clear);
                        right[e + 2] = new VertexData(pos - edge + endBorder, clear);
                    }
                }
                else
                {
                    mid[i * 2] = new VertexData(pos + edge, color);
                    mid[i * 2 + 1] = new VertexData(pos - edge, color);
                }
                prevDir = segDir;
            }

            // Godot allocates the feather strips before the main strip, so they are drawn first.
            if (antialiased)
            {
                EmitStrip(left);
                EmitStrip(right);
            }
            EmitStrip(mid);
        }

        private void EmitStrip(VertexData[] verts)
        {
            var idx = new List<int>(verts.Length);
            foreach (VertexData v in verts) idx.Add(V(v.Pos, v.Color));
            Strip(idx);
        }

        /// <summary>Godot <c>draw_colored_polygon(points, color)</c>: a filled simple polygon (ear clipping).</summary>
        public void DrawColoredPolygon(float[] xy, CanvasColor color)
        {
            int n = xy.Length / 2;
            if (n < 3) return;
            int[]? tri = GodotTriangulator.Triangulate(xy);
            if (tri == null) return; // Godot draws nothing for a polygon it cannot triangulate.
            var idx = new int[n];
            for (int i = 0; i < n; i++) idx[i] = V(xy[i * 2], xy[i * 2 + 1], color);
            for (int i = 0; i < tri.Length; i += 3) Mesh.AddTriangle(idx[tri[i]], idx[tri[i + 1]], idx[tri[i + 2]]);
        }

        /// <summary>
        /// A flat-coloured quad given by its four corners (x, y pairs), split as Godot's particle mesh is: triangles
        /// (0, 1, 2) and (2, 3, 0). Used for CPUParticles2D, whose corners are already in final pixel space.
        /// </summary>
        public void DrawQuad(float[] xy, CanvasColor color)
        {
            int a = V(xy[0], xy[1], color), b = V(xy[2], xy[3], color), c = V(xy[4], xy[5], color), d = V(xy[6], xy[7], color);
            Mesh.AddTriangle(a, b, c);
            Mesh.AddTriangle(c, d, a);
        }

        /// <summary>Godot <c>draw_polygon(points, colors)</c>: a filled polygon with one colour per vertex.</summary>
        public void DrawPolygon(float[] xy, CanvasColor[] colors)
        {
            int n = xy.Length / 2;
            if (n < 3) return;
            int[]? tri = GodotTriangulator.Triangulate(xy);
            if (tri == null) return;
            var idx = new int[n];
            for (int i = 0; i < n; i++) idx[i] = V(xy[i * 2], xy[i * 2 + 1], colors[colors.Length == 1 ? 0 : i]);
            for (int i = 0; i < tri.Length; i += 3) Mesh.AddTriangle(idx[tri[i]], idx[tri[i + 1]], idx[tri[i + 2]]);
        }
    }

    /// <summary>Ear-clipping triangulation of a simple polygon, in the manner of Godot's <c>Geometry2D.triangulate_polygon</c>.</summary>
    public static class GodotTriangulator
    {
        /// <summary>
        /// Returns triangle corner indices (three per triangle) into the point list, or null when the polygon is
        /// degenerate or self-intersecting so no ear can be found.
        /// </summary>
        public static int[]? Triangulate(float[] xy)
        {
            int n = xy.Length / 2;
            var idx = new List<int>(n);
            for (int i = 0; i < n; i++) idx.Add(i);
            // Orientation: signed area decides which turn direction is convex.
            double area = 0;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                area += (double)xy[i * 2] * xy[j * 2 + 1] - (double)xy[j * 2] * xy[i * 2 + 1];
            }
            if (area == 0) return null;
            double sign = area > 0 ? 1 : -1;
            var result = new List<int>();
            int guard = 0;
            while (idx.Count > 3)
            {
                bool clipped = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int ia = idx[(k + idx.Count - 1) % idx.Count], ib = idx[k], ic = idx[(k + 1) % idx.Count];
                    if (Cross(xy, ia, ib, ic) * sign <= 0) continue; // reflex or flat corner
                    bool inside = false;
                    foreach (int p in idx)
                    {
                        if (p == ia || p == ib || p == ic) continue;
                        if (PointInTriangle(xy, p, ia, ib, ic)) { inside = true; break; }
                    }
                    if (inside) continue;
                    result.Add(ia); result.Add(ib); result.Add(ic);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (!clipped || ++guard > 100000) return null;
            }
            if (Cross(xy, idx[0], idx[1], idx[2]) * sign <= 0) return null;
            result.Add(idx[0]); result.Add(idx[1]); result.Add(idx[2]);
            return result.ToArray();
        }

        private static double Cross(float[] p, int a, int b, int c)
            => ((double)p[b * 2] - p[a * 2]) * ((double)p[c * 2 + 1] - p[a * 2 + 1])
             - ((double)p[b * 2 + 1] - p[a * 2 + 1]) * ((double)p[c * 2] - p[a * 2]);

        private static bool PointInTriangle(float[] p, int q, int a, int b, int c)
        {
            double d1 = Cross(p, a, b, q), d2 = Cross(p, b, c, q), d3 = Cross(p, c, a, q);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
    }
}
