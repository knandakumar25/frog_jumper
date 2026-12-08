using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Composites the shipped city or command-bay backdrop with its reference UI motion.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FrontEndBackdrop : MaskableGraphic
    {
        private static readonly Vector2 ArtSize = new(1920, 1080);
        private const float Turn = 2f * Mathf.PI;
        private RectTransform _composite;
        private RawImage _structure;
        private RawImage _lights;
        private bool _commandBay;
        private float _elapsed;

        /// <summary>Controls wall-clock animation while retaining the rendered backdrop.</summary>
        public bool MotionEnabled { get; set; } = true;

        /// <summary>Builds clipped art layers and the reference's mesh-drawn lights and weather.</summary>
        public static FrontEndBackdrop Bind(Transform backdrop, bool commandBay)
        {
            if (backdrop == null) return null;
            var fill = FrontEndMenuWidgets.Rect(backdrop, "BaseFill");
            FrontEndMenuWidgets.Bounds(fill, Vector2.zero, Vector2.one, 0, 0, 0, 0);
            var image = fill.gameObject.AddComponent<Image>();
            image.color = new Color32(7, 13, 23, 255);
            image.raycastTarget = false;
            if (backdrop.GetComponent<RectMask2D>() == null) backdrop.gameObject.AddComponent<RectMask2D>();

            var group = FrontEndMenuWidgets.Rect(backdrop, "BackdropArt");
            group.anchorMin = group.anchorMax = new Vector2(.5f, .5f);
            group.sizeDelta = ArtSize;
            string prefix = "app://assets/images/menu_backdrops/" + (commandBay ? "command_bay" : "city");
            MakeLayer(group, "Foundation", prefix + "_base.png");
            var structure = MakeLayer(group, "Architecture", prefix + "_structure.png");
            var lights = MakeLayer(group, "Illumination", prefix + "_lights.png");
            var overlay = FrontEndMenuWidgets.Rect(group, "BackdropMotion");
            FrontEndMenuWidgets.Bounds(overlay, Vector2.zero, Vector2.one, 0, 0, 0, 0);
            var motion = overlay.gameObject.AddComponent<FrontEndBackdrop>();
            motion._composite = group;
            motion._structure = structure;
            motion._lights = lights;
            motion._commandBay = commandBay;
            motion.raycastTarget = false;
            motion.Refresh();
            return motion;
        }

        /// <summary>Loads a layer from the mirrored the original resources and preserves empty missing slots.</summary>
        private static RawImage MakeLayer(Transform parent, string name, string path)
        {
            var rect = FrontEndMenuWidgets.Rect(parent, name);
            FrontEndMenuWidgets.Bounds(rect, Vector2.zero, Vector2.one, 0, 0, 0, 0);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = AssetPaths.Load<Texture2D>(path);
            image.raycastTarget = false;
            image.enabled = image.texture != null;
            return image;
        }

        /// <summary>Advances the authored animation and redraws the backdrop at the new position.</summary>
        private void Update()
        {
            if (MotionEnabled) _elapsed += Time.unscaledDeltaTime;
            Refresh();
        }

        /// <summary>Samples composition at a selected UI time after a capture viewport has been assigned.</summary>
        internal void Sample(float seconds)
        {
            _elapsed = seconds;
            Refresh();
        }

        /// <summary>Applies cover overscan, architecture drift, and the light pulse.</summary>
        private void Refresh()
        {
            var rect = ((RectTransform)_composite.parent).rect;
            float scale = Mathf.Max(rect.width / ArtSize.x, rect.height / ArtSize.y) * 1.025f;
            _composite.localScale = new Vector3(scale, scale, 1f);
            Vector2 drift = Drift;
            _structure.rectTransform.anchoredPosition = _lights.rectTransform.anchoredPosition = new Vector2(drift.x, -drift.y);
            _lights.color = new Color(1f, 1f, 1f, .82f + .12f * Mathf.Sin(_elapsed * Turn / 6f));
            SetVerticesDirty();
        }

        /// <summary>Returns the reference drift in art-space pixels.</summary>
        private Vector2 Drift => new(Mathf.Sin(_elapsed * Turn / 24f) * 7f, Mathf.Sin(_elapsed * Turn / 16f) * 3f);

        /// <summary>Draws motion in art coordinates after the illuminated layer.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_commandBay) DrawBay(mesh);
            else DrawCity(mesh);
        }

        /// <summary>Draws rain, elevated transit lights, and the graduated city scrim.</summary>
        private void DrawCity(VertexHelper mesh)
        {
            for (int i = 0; i < 72; i++)
            {
                float x = 630f + Mathf.Repeat(i * 173f - _elapsed * 28f, 1340f);
                float y = Mathf.Repeat(i * 113f + _elapsed * (110f + i % 4 * 25f), 1130f) - 25f;
                Line(mesh, new Vector2(x, y), new Vector2(x - 4, y + 12 + i % 4 * 5), 1, new Color(.37f, .63f, .70f, .12f));
            }
            for (int i = 0; i < 2; i++)
            {
                float x = 650f + Mathf.Repeat(_elapsed * 48f + i * 635f, 1270f);
                float y = 905f - (x - 650f) * 93f / 1270f;
                for (int trail = 0; trail < 10; trail++)
                {
                    Vector2 start = new Vector2(x - trail * 6f, y + trail * .44f) + Drift;
                    Line(mesh, start, start + new Vector2(5f, -.37f), 2, new Color(.50f, .91f, .91f, (1f - trail / 10f) * .7f));
                }
            }
            for (int i = 0; i < 40; i++)
            {
                float x = i * 25f;
                Quad(mesh, new Vector2(x, 0), new Vector2(x + 26, 0), new Vector2(x + 26, 1080), new Vector2(x, 1080),
                    new Color(.015f, .025f, .045f, .65f * Mathf.Pow(1f - i / 40f, 1.4f)));
            }
        }

        /// <summary>Draws scanner lines, orbital arcs, and drifting indicators in the command bay.</summary>
        private void DrawBay(VertexHelper mesh)
        {
            Vector2 center = new(960f, 580f);
            for (int i = 0; i < 3; i++)
            {
                float start = _elapsed * Turn / 32f + i * Turn / 3f;
                for (int j = 0; j < 28; j++)
                    Line(mesh, Circle(center, 391f, start + .36f * j / 28f), Circle(center, 391f, start + .36f * (j + 1) / 28f),
                        2, new Color(.18f, .65f, .72f, .38f));
            }
            float scan = Mathf.Repeat(_elapsed * 22f, 1080f);
            for (int i = 0; i < 10; i++)
                Line(mesh, new Vector2(230, scan - i * 2), new Vector2(1690, scan - i * 2), 1,
                    new Color(.20f, .69f, .74f, .025f * (1f - i / 10f)));
            for (int side = 0; side < 2; side++)
            for (int i = 0; i < 7; i++)
            {
                var dot = new Vector2(side == 0 ? 58f : 1862f, 180f + Mathf.Repeat(i * 113f + _elapsed * 24f, 720f));
                for (int edge = 0; edge < 8; edge++)
                    Line(mesh, dot, Circle(dot, 1.6f, Turn * edge / 8f), 1f, new Color(.45f, .84f, .83f, .5f));
            }
        }

        /// <summary>Samples an arc point in the authored image coordinate system.</summary>
        private static Vector2 Circle(Vector2 center, float radius, float angle) =>
            center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        /// <summary>Writes a line segment as a quad in top-left coordinates.</summary>
        private static void Line(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color tint)
        {
            Vector2 normal = Vector2.Perpendicular((end - start).normalized) * width * .5f;
            Quad(mesh, start + normal, end + normal, end - normal, start - normal, tint);
        }

        /// <summary>Writes four vertices and translates from authored top-left coordinates to uGUI.</summary>
        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(ToLocal(a), tint, Vector2.zero);
            mesh.AddVert(ToLocal(b), tint, Vector2.zero);
            mesh.AddVert(ToLocal(c), tint, Vector2.zero);
            mesh.AddVert(ToLocal(d), tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        /// <summary>Converts an authored 1920 × 1080 backdrop point to mesh-local coordinates.</summary>
        private static Vector2 ToLocal(Vector2 point) => new(point.x - 960f, 540f - point.y);
    }
}
