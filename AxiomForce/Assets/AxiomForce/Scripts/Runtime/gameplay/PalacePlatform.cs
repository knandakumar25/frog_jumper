#nullable enable
using System.Collections;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Visual and collision styles available to Level 1's palace geometry.</summary>
    public enum PalaceSurface
    {
        /// <summary>Mossy stone garden masonry used for ground, terraces and cliff faces.</summary>
        Stone,
        /// <summary>Curved ceramic roof tiles used on the rooftop run.</summary>
        Roof,
        /// <summary>Lacquered timber walkway; normally one-way so the operative can jump up through it.</summary>
        Wood,
        /// <summary>Tall carved stone wall that the operative can wall-slide and wall-jump against.</summary>
        Wall,
        /// <summary>Magenta purge-field barrier that seals the dojo core until the beacon is destroyed.</summary>
        Gate,
        /// <summary>Poured concrete with rebar seams and a hazard-striped lip, for the city levels.</summary>
        Concrete,
        /// <summary>Riveted steel grating used for catwalks and gantries; normally one-way.</summary>
        Steel
    }

    /// <summary>
    /// A rectangular static platform that draws itself procedurally via <see cref="GodotCanvas"/>.
    /// Position is the rectangle's top-left corner in Godot pixels; collision is on physics layer 1.
    /// </summary>
    public sealed class PalacePlatform : MonoBehaviour
    {
        public Vector2 Size = new Vector2(200f, 40f);
        public PalaceSurface Surface = PalaceSurface.Stone;
        public bool OneWay;
        public Color Modulate = Color.white;

        /// <summary>True once <see cref="Open"/> has removed a gate's collision.</summary>
        public bool IsOpen { get; private set; }

        private GodotStaticBody2D? _body;
        private GodotCollisionShape2D? _shape;
        private GodotCanvasItem? _canvasItem;
        private float _time;
        private float _alpha = 1f;
        private bool _built;
        private Coroutine? _fadeRoutine;

        private void Awake() => EnsureBuilt();

        /// <summary>Creates the static body, collision shape, and procedural canvas if not yet attached.</summary>
        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _body = GetComponent<GodotStaticBody2D>() ?? gameObject.AddComponent<GodotStaticBody2D>();
            _body.Body.CollisionLayer = 1u;
            _body.Body.CollisionMask = 0u;

            var colGo = transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            if (colGo.transform.parent != transform) colGo.transform.SetParent(transform, false);
            _shape = colGo.GetComponent<GodotCollisionShape2D>() ?? colGo.AddComponent<GodotCollisionShape2D>();
            _shape.Kind = GodotShapeKind.Rectangle;
            _shape.Size = Size;
            _shape.Position = Size * 0.5f;
            _shape.OneWayCollision = OneWay;
            _shape.OneWayCollisionMargin = 10f;
            _shape.Disabled = IsOpen;
            _body.RebuildShapes();

            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        /// <summary>Sets the top-left corner in Godot pixels.</summary>
        public void SetSpawnPosition(Vector2 pos)
        {
            EnsureBuilt();
            if (_body != null) _body.Position = pos;
        }

        /// <summary>Reapplies size, surface, one-way flag, and modulate after property assignment.</summary>
        public void Configure(Vector2 size, PalaceSurface surface, bool oneWay, Color modulate)
        {
            Size = size;
            Surface = surface;
            OneWay = oneWay;
            Modulate = modulate;
            EnsureBuilt();
            if (_shape != null)
            {
                _shape.Size = size;
                _shape.Position = size * 0.5f;
                _shape.OneWayCollision = oneWay;
                _shape.OneWayCollisionMargin = 10f;
                _shape.Disabled = IsOpen;
                _body?.RebuildShapes();
            }
            Redraw();
        }

        private void Update()
        {
            if (Surface != PalaceSurface.Gate || IsOpen) return;
            _time += Time.deltaTime;
            Redraw();
        }

        /// <summary>Removes the gate's collision and fades it out.</summary>
        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            EnsureBuilt();
            if (_shape != null)
            {
                _shape.Disabled = true;
                _body?.RebuildShapes();
            }
            if (gameObject.activeInHierarchy)
            {
                if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
                _fadeRoutine = StartCoroutine(FadeAlpha(0f, 0.6f));
            }
            else
            {
                _alpha = 0f;
                Redraw();
                gameObject.SetActive(false);
            }
        }

        /// <summary>Rearms a previously opened arena gate for a fresh boss attempt.</summary>
        public void Close()
        {
            if (_fadeRoutine != null) { StopCoroutine(_fadeRoutine); _fadeRoutine = null; }
            IsOpen = false;
            gameObject.SetActive(true);
            _alpha = 1f;
            EnsureBuilt();
            if (_shape != null)
            {
                _shape.Disabled = false;
                _body?.RebuildShapes();
            }
            Redraw();
        }

        private IEnumerator FadeAlpha(float target, float duration)
        {
            float start = _alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
                Redraw();
                yield return null;
            }
            _alpha = target;
            Redraw();
        }

        public void Redraw()
        {
            _canvasItem?.QueueRedraw();
        }

        private void DrawCanvas(GodotCanvas canvas)
        {
            if (!gameObject.activeSelf || _alpha <= 0.001f) return;
            Color tint = new Color(Modulate.r, Modulate.g, Modulate.b, Modulate.a * _alpha);
            DrawSurface(canvas, Size, Surface, OneWay, _time, tint);
        }

        /// <summary>Shared painter used by static and moving platforms.</summary>
        public static void DrawSurface(GodotCanvas canvas, Vector2 size, PalaceSurface surface, bool oneWay, float time, Color? tint = null)
        {
            Color m = tint ?? Color.white;
            switch (surface)
            {
                case PalaceSurface.Roof: DrawRoof(canvas, size, m); break;
                case PalaceSurface.Wood: DrawWood(canvas, size, m); break;
                case PalaceSurface.Wall: DrawWall(canvas, size, m); break;
                case PalaceSurface.Gate: DrawGate(canvas, size, time, m); break;
                case PalaceSurface.Concrete: DrawConcrete(canvas, size, m); break;
                case PalaceSurface.Steel: DrawSteel(canvas, size, m); break;
                default: DrawStone(canvas, size, m); break;
            }
            if (oneWay && surface != PalaceSurface.Wood && surface != PalaceSurface.Steel)
                canvas.DrawLine(0f, 2f, size.x, 2f, Tint(Hex("#f5d9a3"), m), 3f);
        }

        private static CanvasColor Tint(Color baseColor, Color tint) =>
            Phase11Helper.ToCanvasColor(new Color(baseColor.r * tint.r, baseColor.g * tint.g, baseColor.b * tint.b, baseColor.a * tint.a));

        private static Color Hex(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = a;
            return c;
        }

        private static float Hash(float x, float y)
        {
            float v = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        private static void DrawStone(GodotCanvas c, Vector2 s, Color m)
        {
            c.DrawRect(0f, 0f, s.x, s.y, Tint(Hex("#2a2e3c"), m));
            c.DrawRect(0f, s.y * 0.45f, s.x, s.y * 0.55f, Tint(new Color(0f, 0f, 0.04f, 0.28f), m));
            CanvasColor joint = Tint(Hex("#1a1d29"), m);
            const float brickH = 34f, brickW = 78f;
            int row = 0;
            for (float y = 18f; y < s.y; y += brickH, row++)
            {
                c.DrawLine(0f, y, s.x, y, joint, 2f);
                for (float x = (row % 2) * brickW * 0.5f; x < s.x; x += brickW)
                    c.DrawLine(x, y, x, Mathf.Min(y + brickH, s.y), joint, 2f);
            }
            CanvasColor patch = Tint(new Color(0.62f, 0.68f, 0.86f, 0.09f), m);
            for (float y = 18f, r = 0; y < s.y; y += brickH, r++)
                for (float x = (r % 2) * brickW * 0.5f; x < s.x; x += brickW)
                    if (Hash(x, y) > 0.8f)
                        c.DrawRect(x + 2f, y + 2f, brickW - 3f, brickH - 3f, patch);
            float capH = Mathf.Min(16f, s.YCompat(s.y));
            c.DrawRect(0f, 0f, s.x, capH, Tint(Hex("#35523f"), m));
            c.DrawRect(0f, 0f, s.x, 4f, Tint(Hex("#6da36b"), m));
            CanvasColor blade = Tint(Hex("#6da36b"), m);
            for (float x = 6f; x < s.x; x += 22f)
            {
                float h = 5f + Hash(x, 1f) * 9f;
                c.DrawLine(x, 2f, x + (Hash(x, 2f) - 0.5f) * 8f, -h, blade, 2f);
            }
            CanvasColor petal = Tint(Hex("#f2a7c3"), m);
            for (float x = 14f; x < s.x; x += 46f)
                if (Hash(x, 7f) > 0.35f)
                    c.DrawCircle(x + Hash(x, 3f) * 20f, 2f + Hash(x, 4f) * 8f, 2.6f, petal);
            c.DrawLine(0f, 1f, s.x, 1f, Tint(Hex("#a8eae6", 0.55f), m), 1.5f);
        }

        private static void DrawRoof(GodotCanvas c, Vector2 s, Color m)
        {
            c.DrawRect(0f, 0f, s.x, s.y, Tint(Hex("#4b2a36"), m));
            CanvasColor tile = Tint(Hex("#6c3a45"), m);
            CanvasColor tileLight = Tint(Hex("#8e5560"), m);
            CanvasColor shade = Tint(Hex("#2e1822"), m);
            const float tileW = 40f, tileH = 20f;
            int row = 0;
            for (float y = 10f; y < s.y; y += tileH, row++)
            {
                for (float x = (row % 2) * tileW * 0.5f - tileW * 0.5f; x < s.x; x += tileW)
                {
                    float cx = x + tileW * 0.5f;
                    c.DrawArc(cx, y, tileW * 0.5f - 1f, 0f, Mathf.PI, 12, row % 2 == 0 ? tile : tileLight, 6f, true);
                    c.DrawArc(cx, y, tileW * 0.5f - 1f, 0f, Mathf.PI, 12, shade, 1.5f, true);
                }
            }
            c.DrawRect(0f, 0f, s.x, 8f, Tint(Hex("#cf9f58"), m));
            c.DrawRect(0f, 0f, s.x, 3f, Tint(Hex("#f2d79b"), m));
            c.DrawRect(0f, 0f, 8f, s.y, shade);
            c.DrawRect(s.x - 8f, 0f, 8f, s.y, shade);
        }

        private static void DrawWood(GodotCanvas c, Vector2 s, Color m)
        {
            c.DrawRect(0f, 0f, s.x, s.y, Tint(Hex("#5d352f"), m));
            CanvasColor seam = Tint(Hex("#33191b"), m);
            for (float x = 0f; x < s.x; x += 46f)
                c.DrawLine(x, 0f, x, s.y, seam, 2f);
            c.DrawRect(0f, 0f, s.x, 8f, Tint(Hex("#a8433f"), m));
            c.DrawRect(0f, 0f, s.x, 3f, Tint(Hex("#ec9378"), m));
            c.DrawLine(0f, s.y - 1f, s.x, s.y - 1f, Tint(Hex("#241012"), m), 3f);
            CanvasColor brace = Tint(Hex("#eebd77", 0.35f), m);
            for (float x = 20f; x < s.x; x += 92f)
                c.DrawRect(x - 2f, 10f, 4f, s.y - 12f, brace);
        }

        private static void DrawWall(GodotCanvas c, Vector2 s, Color m)
        {
            c.DrawRect(0f, 0f, s.x, s.y, Tint(Hex("#303445"), m));
            CanvasColor edge = Tint(Hex("#161a26"), m);
            c.DrawRect(0f, 0f, 6f, s.y, edge);
            c.DrawRect(s.x - 6f, 0f, 6f, s.y, edge);
            CanvasColor seam = Tint(Hex("#1a1d29"), m);
            CanvasColor glyph = Tint(Hex("#77efff", 0.3f), m);
            for (float y = 30f; y < s.y; y += 56f)
            {
                c.DrawLine(0f, y, s.x, y, seam, 2f);
                if (Hash(1f, y) > 0.55f)
                    c.DrawRect(s.x * 0.5f - 4f, y + 12f, 8f, 24f, glyph);
            }
            c.DrawLine(s.x * 0.5f, 0f, s.x * 0.5f, s.y, seam, 2f);
            CanvasColor rim = Tint(Hex("#a8eae6", 0.4f), m);
            c.DrawLine(1f, 0f, 1f, s.y, rim, 2f);
            c.DrawLine(s.x - 1f, 0f, s.x - 1f, s.y, rim, 2f);
        }

        private static void DrawConcrete(GodotCanvas c, Vector2 s, Color m)
        {
            c.DrawRect(0f, 0f, s.x, s.y, Tint(Hex("#3a3d47"), m));
            c.DrawRect(0f, s.y * 0.5f, s.x, s.y * 0.5f, Tint(new Color(0f, 0f, 0.04f, 0.3f), m));
            CanvasColor seam = Tint(Hex("#23252d"), m);
            for (float x = 0f; x < s.x; x += 140f) c.DrawLine(x, 0f, x, s.y, seam, 3f);
            for (float y = 70f; y < s.y; y += 110f) c.DrawLine(0f, y, s.x, y, seam, 2f);
            CanvasColor stain = Tint(Hex("#1d1f26", 0.5f), m);
            for (float x = 24f; x < s.x; x += 140f)
                for (float y = 30f; y < s.y; y += 110f)
                    if (Hash(x, y) > 0.55f) c.DrawRect(x, y, 38f + Hash(y, x) * 40f, 5f, stain);
            c.DrawRect(0f, 0f, s.x, 14f, Tint(Hex("#555a66"), m));
            CanvasColor stripe = Tint(Hex("#d9b53c", 0.85f), m);
            for (float x = 0f; x < s.x; x += 56f)
                c.DrawColoredPolygon(new[] { x, 0f, x + 28f, 0f, x + 14f, 14f, x - 14f, 14f }, stripe);
            c.DrawLine(0f, 1f, s.x, 1f, Tint(Hex("#a8eae6", 0.5f), m), 1.5f);
        }

        private static void DrawSteel(GodotCanvas c, Vector2 s, Color m)
        {
            c.DrawRect(0f, 0f, s.x, s.y, Tint(Hex("#2a3038"), m));
            CanvasColor slot = Tint(Hex("#161a20"), m);
            for (float x = 0f; x < s.x; x += 14f) c.DrawLine(x, 6f, x, s.y, slot, 2f);
            c.DrawRect(0f, 0f, s.x, 6f, Tint(Hex("#8a97a3"), m));
            c.DrawRect(0f, 0f, s.x, 2f, Tint(Hex("#d6e1ea"), m));
            CanvasColor rivet = Tint(Hex("#3b4550"), m);
            for (float x = 10f; x < s.x; x += 60f) c.DrawCircle(x, 3f, 1.6f, rivet);
            c.DrawRect(0f, s.y - 2f, s.x, 2f, Tint(Hex("#6ff3ff", 0.35f), m));
        }

        private static void DrawGate(GodotCanvas c, Vector2 s, float time, Color m)
        {
            c.DrawRect(0f, 0f, s.x, s.y, Tint(new Color(0.72f, 0.15f, 0.5f, 0.22f), m));
            CanvasColor frame = Tint(Hex("#b5659c"), m);
            c.DrawRect(0f, 0f, 6f, s.y, frame);
            c.DrawRect(s.x - 6f, 0f, 6f, s.y, frame);
            CanvasColor arc = Tint(Hex("#f2adc7", 0.85f), m);
            for (float y = 0f; y < s.y; y += 26f)
            {
                float offset = Mathf.Sin(time * 4f + y * 0.08f) * s.x * 0.22f;
                c.DrawLine(s.x * 0.5f - 10f + offset, y, s.x * 0.5f + 10f - offset, y + 13f, arc, 2.5f);
            }
        }
    }

    internal static class PalaceSurfaceFloatExt
    {
        public static float SCompat(this Vector2 _, float v) => v;
        public static float YCompat(this Vector2 _, float v) => v;
    }
}
