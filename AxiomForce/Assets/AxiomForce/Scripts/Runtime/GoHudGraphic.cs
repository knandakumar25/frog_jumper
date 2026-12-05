using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Draws the reference GoHUD joystick, touch button, or cut-corner banner in a uGUI canvas.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GoHudGraphic : MaskableGraphic
    {
        /// <summary>Reference code-drawn appearances supported by this component.</summary>
        public enum Shape { Panel, Joystick, ActionButton }

        [SerializeField] private Shape _shape;
        private bool _held;
        private Vector2 _centre;
        private Vector2 _knob;
        private float _radius;

        /// <summary>The reference ring and idle button label color.</summary>
        public static readonly Color Cyan = new Color32(0, 240, 255, 255);

        /// <summary>Chooses this prefab graphics component's drawing rules.</summary>
        public Shape Widget { get => _shape; set { _shape = value; SetVerticesDirty(); } }

        /// <summary>Updates the held appearance of a circular action button.</summary>
        public void SetHeld(bool held)
        {
            _held = held;
            SetVerticesDirty();
        }

        /// <summary>Updates the following joystick's centre and knob in local top-left logical coordinates.</summary>
        public void SetStick(Vector2 centre, Vector2 knob, float radius, bool held)
        {
            _centre = centre;
            _knob = knob;
            _radius = radius;
            SetHeld(held);
        }

        /// <summary>Builds the appropriate GoHUD mesh without relying on substitute sprites.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            switch (_shape)
            {
                case Shape.Panel:
                    Panel(mesh, rect);
                    break;
                case Shape.Joystick:
                    if (_radius <= 0) return;
                    Vector2 topLeft = new(rect.xMin, rect.yMax);
                    Vector2 centre = topLeft + new Vector2(_centre.x, -_centre.y);
                    Vector2 knob = topLeft + new Vector2(_knob.x, -_knob.y);
                    Circle(mesh, centre, _radius, new Color(.109804f, .133333f, .176471f, .42f));
                    Circle(mesh, knob, _radius * .42f, Alpha(Cyan, _held ? .85f : .55f));
                    Stroke(mesh, Ring(centre, _radius), 2, Alpha(Cyan, .45f), true);
                    break;
                case Shape.ActionButton:
                    float radius = Mathf.Min(rect.width, rect.height) * .5f - 2;
                    if (radius <= 0) return;
                    Circle(mesh, rect.center, radius, _held ? new Color(0, .94f, 1, .45f) : new Color(.02f, .05f, .09f, .55f));
                    Stroke(mesh, Ring(rect.center, radius), _held ? 4 : 2.5f, Cyan, true);
                    break;
            }
        }

        /// <summary>Draws GoStyleBoxCut's two glow bands, diagonal fill, border and emphasized top edge.</summary>
        private static void Panel(VertexHelper mesh, Rect rect)
        {
            Fill(mesh, Cut(rect, 5), new Color(0, .88f, 1, .055f));
            Fill(mesh, Cut(rect, 2.5f), new Color(0, .88f, 1, .22f));
            var outline = Cut(rect, 0);
            Fill(mesh, outline, new Color(.02f, .055f, .12f, .88f));
            Stroke(mesh, outline, 1.5f, new Color(0, .78f, .96f, .72f), true);
            Stroke(mesh, new[] { outline[0] - Vector2.up * 1.25f, outline[1] - Vector2.up * 1.25f },
                2.5f, new Color(0, .95f, 1, .95f), false);
        }

        /// <summary>Constructs the diagonal cut outline clockwise from the top-left cut.</summary>
        private static Vector2[] Cut(Rect rect, float spread)
        {
            float l = rect.xMin - spread, r = rect.xMax + spread, t = rect.yMax + spread, b = rect.yMin - spread;
            float c = Mathf.Min(10, Mathf.Min(r - l, t - b) * .5f);
            return new Vector2[] { new(l + c, t), new(r, t), new(r, b + c), new(r - c, b), new(l, b), new(l, t - c) };
        }

        /// <summary>Samples a circular contour using GoHUD's 48 segments.</summary>
        private static Vector2[] Ring(Vector2 centre, float radius)
        {
            var points = new Vector2[48];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * 2 * Mathf.PI / points.Length;
                points[i] = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            return points;
        }

        /// <summary>Draws a circle with an alpha fringe around its polygonal edge.</summary>
        private static void Circle(VertexHelper mesh, Vector2 centre, float radius, Color tint)
        {
            var points = Ring(centre, radius);
            Fill(mesh, points, tint);
            Band(mesh, points, Ring(centre, radius + .75f), tint, Alpha(tint, 0), true);
        }

        /// <summary>Triangulates a convex polygon with a fan.</summary>
        private static void Fill(VertexHelper mesh, Vector2[] points, Color tint)
        {
            int start = mesh.currentVertCount;
            foreach (var point in points) mesh.AddVert(point, tint, Vector2.zero);
            for (int i = 2; i < points.Length; i++) mesh.AddTriangle(start, start + i - 1, start + i);
        }

        /// <summary>Draws a connected stroke with mitred joints and a one-pixel alpha fringe.</summary>
        private static void Stroke(VertexHelper mesh, Vector2[] points, float width, Color tint, bool loop)
        {
            var inner = new Vector2[points.Length];
            var outer = new Vector2[points.Length];
            var innerFade = new Vector2[points.Length];
            var outerFade = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                int previous = i == 0 ? (loop ? points.Length - 1 : 0) : i - 1;
                int next = i == points.Length - 1 ? (loop ? 0 : i) : i + 1;
                Vector2 p = points[i];
                Vector2 before = Vector2.Perpendicular((p - points[previous]).normalized);
                Vector2 after = Vector2.Perpendicular((points[next] - p).normalized);
                Vector2 bisector = (before + after).normalized;
                float projection = Mathf.Max(.5f, Mathf.Max(Vector2.Dot(bisector, after), Vector2.Dot(bisector, before)));
                Vector2 offset = bisector * (width * .5f / projection);
                inner[i] = p - offset;
                outer[i] = p + offset;
                innerFade[i] = inner[i] - bisector * .75f;
                outerFade[i] = outer[i] + bisector * .75f;
            }
            Band(mesh, inner, outer, tint, tint, loop);
            Band(mesh, innerFade, inner, Alpha(tint, 0), tint, loop);
            Band(mesh, outer, outerFade, tint, Alpha(tint, 0), loop);
        }

        /// <summary>Joins two corresponding polyline edges as a colored strip.</summary>
        private static void Band(VertexHelper mesh, Vector2[] a, Vector2[] b, Color aColor, Color bColor, bool loop)
        {
            int start = mesh.currentVertCount;
            int n = a.Length;
            for (int i = 0; i < n; i++)
            {
                mesh.AddVert(a[i], aColor, Vector2.zero);
                mesh.AddVert(b[i], bColor, Vector2.zero);
            }
            for (int i = 0; i < (loop ? n : n - 1); i++)
            {
                int p = start + 2 * i, q = start + 2 * ((i + 1) % n);
                mesh.AddTriangle(p, p + 1, q + 1);
                mesh.AddTriangle(p, q + 1, q);
            }
        }

        /// <summary>Copies a color at the supplied opacity.</summary>
        private static Color Alpha(Color c, float alpha) => new(c.r, c.g, c.b, alpha);
    }
}
