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
    /// Phase 5b. Positions are Godot pixels. The shapes are built with the same vertex layout as the engine
    /// so a GPU rasterizes the same pixels; <c>parity/jobs/p5_draw_shapes.json</c> is the gate.
    /// Anti-aliased calls (the game passes <c>true</c> in about 42 of them) are not ported yet; they come in the
    /// next 5b slice. Thin (width -1) lines are drawn as 1 px quads, which differs from Godot's GPU lines on
    /// diagonals by single pixels (see docs/PHASE5_NOTES.md).
    /// </remarks>
    public sealed class GodotCanvas
    {
        /// <summary>Points on a filled circle, as in Godot's <c>canvas_item_add_circle</c>.</summary>
        public const int CirclePoints = 64;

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
            float cos = (float)Math.Cos(rotation), sin = (float)Math.Sin(rotation);
            _a = cos * scaleX; _b = sin * scaleX;
            _c = -sin * scaleY; _d = cos * scaleY;
            _tx = posX; _ty = posY;
        }

        private int V(float x, float y, CanvasColor col)
            => Mesh.AddVertex(new CanvasVertex(_a * x + _c * y + _tx, _b * x + _d * y + _ty, col.R, col.G, col.B, col.A));

        private void Quad(int p0, int p1, int p2, int p3)
        {
            Mesh.AddTriangle(p0, p1, p2);
            Mesh.AddTriangle(p0, p2, p3);
        }

        /// <summary>Godot <c>draw_rect(rect, color, true)</c>: a filled axis-aligned rectangle.</summary>
        public void DrawRect(float x, float y, float w, float h, CanvasColor color)
        {
            if (w < 0) { x += w; w = -w; }
            if (h < 0) { y += h; h = -h; }
            Quad(V(x, y, color), V(x + w, y, color), V(x + w, y + h, color), V(x, y + h, color));
        }

        /// <summary>
        /// Godot <c>draw_rect(rect, color, false, width)</c>: the outline as a closed polyline through the four corners.
        /// </summary>
        public void DrawRectOutline(float x, float y, float w, float h, CanvasColor color, float width = -1f)
        {
            if (w < 0) { x += w; w = -w; }
            if (h < 0) { y += h; h = -h; }
            var pts = new[] { x, y, x + w, y, x + w, y + h, x, y + h, x, y };
            DrawPolyline(pts, color, width);
        }

        /// <summary>
        /// Godot <c>draw_line(from, to, color, width)</c>. A negative width is a one pixel GPU line; otherwise
        /// a quad of that width centred on the line.
        /// </summary>
        public void DrawLine(float x0, float y0, float x1, float y1, CanvasColor color, float width = -1f)
        {
            if (width < 0) width = 1f; // a thin line covers the pixels of a 1 px wide quad
            float dx = x0 - x1, dy = y0 - y1;
            // orthogonal() of (dx, dy) is (dy, -dx); scaled to half the width.
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            float tx = 0, ty = 0;
            if (len > 0) { tx = dy / len * width * 0.5f; ty = -dx / len * width * 0.5f; }
            Quad(V(x0 + tx, y0 + ty, color), V(x0 - tx, y0 - ty, color), V(x1 - tx, y1 - ty, color), V(x1 + tx, y1 + ty, color));
        }

        /// <summary>Godot <c>draw_circle(center, radius, color)</c>: a filled 64-point polygon.</summary>
        public void DrawCircle(float cx, float cy, float radius, CanvasColor color)
        {
            var idx = new int[CirclePoints];
            for (int i = 0; i < CirclePoints; i++)
            {
                float angle = i / (float)CirclePoints * (float)(Math.PI * 2);
                idx[i] = V(cx + (float)Math.Cos(angle) * radius, cy + (float)Math.Sin(angle) * radius, color);
            }
            for (int i = 1; i < CirclePoints - 1; i++) Mesh.AddTriangle(idx[0], idx[i], idx[i + 1]);
        }

        /// <summary>
        /// Godot <c>draw_arc(center, radius, start, end, pointCount, color, width)</c>: a polyline of
        /// <paramref name="pointCount"/> points along the arc.
        /// </summary>
        public void DrawArc(float cx, float cy, float radius, float startAngle, float endAngle, int pointCount, CanvasColor color, float width = -1f)
        {
            var pts = new float[pointCount * 2];
            float delta = endAngle - startAngle;
            for (int i = 0; i < pointCount; i++)
            {
                float theta = i / (pointCount - 1.0f) * delta + startAngle;
                pts[i * 2] = cx + (float)Math.Cos(theta) * radius;
                pts[i * 2 + 1] = cy + (float)Math.Sin(theta) * radius;
            }
            DrawPolyline(pts, color, width);
        }

        /// <summary>
        /// Godot <c>draw_polyline(points, color, width)</c>. <paramref name="xy"/> holds x,y pairs. A negative
        /// width draws 1 px lines between the points; otherwise a strip of quads joined with a mitre.
        /// </summary>
        public void DrawPolyline(float[] xy, CanvasColor color, float width = -1f)
        {
            int n = xy.Length / 2;
            if (n < 2) return;
            if (width < 0)
            {
                // Thin polyline: each segment is a 1 px wide quad, so no joint is built.
                for (int i = 0; i < n - 1; i++)
                    DrawLine(xy[i * 2], xy[i * 2 + 1], xy[i * 2 + 2], xy[i * 2 + 3], color, 1f);
                return;
            }
            // Unit normal of each segment (orthogonal of its unit direction).
            var nx = new float[n - 1];
            var ny = new float[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                float dx = xy[i * 2 + 2] - xy[i * 2], dy = xy[i * 2 + 3] - xy[i * 2 + 1];
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len > 0) { dx /= len; dy /= len; }
                nx[i] = dy; ny[i] = -dx;
            }
            // A polyline whose last point equals its first is a closed loop and gets a joint at the seam.
            bool closed = n > 2 && xy[0] == xy[(n - 1) * 2] && xy[1] == xy[(n - 1) * 2 + 1];
            var left = new int[n];
            var right = new int[n];
            for (int i = 0; i < n; i++)
            {
                // The two segment normals that meet at point i (the end points reuse their only segment).
                int a = i == 0 ? (closed ? n - 2 : 0) : i - 1;
                int b = i == n - 1 ? (closed ? 0 : n - 2) : i;
                float sx = nx[a] + nx[b], sy = ny[a] + ny[b];
                float sl = (float)Math.Sqrt(sx * sx + sy * sy);
                if (sl > 0) { sx /= sl; sy /= sl; } else { sx = nx[b]; sy = ny[b]; }
                // Mitre: stretch the half-width so the strip keeps its full width across the corner.
                float cos = sx * nx[b] + sy * ny[b];
                float half = width * 0.5f / (cos > 0.1f ? cos : 0.1f);
                float px = xy[i * 2], py = xy[i * 2 + 1];
                left[i] = V(px + sx * half, py + sy * half, color);
                right[i] = V(px - sx * half, py - sy * half, color);
            }
            for (int i = 0; i < n - 1; i++)
            {
                Mesh.AddTriangle(left[i], right[i], left[i + 1]);
                Mesh.AddTriangle(right[i], right[i + 1], left[i + 1]);
            }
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
