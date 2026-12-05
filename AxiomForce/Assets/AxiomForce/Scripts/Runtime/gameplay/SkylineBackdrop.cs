#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Colour schemes for the procedural city skyline used by levels without a painted backdrop.</summary>
    public enum SkylinePalette
    {
        Night,
        Wildfire,
        NeonRust,
        Citadel,
        Dawn,
        Dusk
    }

    /// <summary>A layered parallax city skyline drawn in screen space via <see cref="GodotCanvas"/>.</summary>
    public sealed class SkylineBackdrop : MonoBehaviour
    {
        public SkylinePalette Palette = SkylinePalette.Night;
        public Vector2 CameraCenter;
        public Vector2 ViewSize = new Vector2(1920f, 1080f);

        private GodotCanvasItem? _canvasItem;
        private float _time;

        private void Awake()
        {
            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        private void Update()
        {
            _time += Time.deltaTime;
            Redraw();
        }

        private static float Hash(float x, float y)
        {
            float v = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        private static Color Hex(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = a;
            return c;
        }

        private static Color Darkened(Color c, float amount) =>
            new Color(c.r * (1f - amount), c.g * (1f - amount), c.b * (1f - amount), c.a);

        private (Color top, Color bottom, Color far, Color mid, Color near, Color window, Color glow) Colours() => Palette switch
        {
            SkylinePalette.Wildfire => (Hex("#1b0a12"), Hex("#7a2a1a"), Hex("#3a1418"), Hex("#2a0f14"), Hex("#170a0e"), Hex("#ffb34a"), Hex("#ff7a2e")),
            SkylinePalette.NeonRust => (Hex("#08141c"), Hex("#2c3e40"), Hex("#1d3138"), Hex("#15242b"), Hex("#0d171c"), Hex("#6ff3ff"), Hex("#ff5fb8")),
            SkylinePalette.Citadel => (Hex("#0b0a22"), Hex("#3b2a68"), Hex("#2a2152"), Hex("#1d1840"), Hex("#110e2a"), Hex("#e6eeff"), Hex("#8f7bff")),
            SkylinePalette.Dawn => (Hex("#123a4a"), Hex("#c98f8a"), Hex("#2b5866"), Hex("#1e4453"), Hex("#132f3b"), Hex("#ffe2c0"), Hex("#ff9fb0")),
            SkylinePalette.Dusk => (Hex("#2a1830"), Hex("#c9713a"), Hex("#5a2e3a"), Hex("#40222f"), Hex("#2a1722"), Hex("#ffd98a"), Hex("#ff9a4a")),
            _ => (Hex("#080b1f"), Hex("#2a3566"), Hex("#1f2a55"), Hex("#161e42"), Hex("#0d1230"), Hex("#ffd8a0"), Hex("#7a8cff"))
        };

        public void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(GodotCanvas _canvas)
        {
            var (top, bottom, far, mid, near, window, glow) = Colours();
            float w = ViewSize.x, h = ViewSize.y;
            CanvasColor tc = ToCanvas(top), bc = ToCanvas(bottom);
            _canvas.DrawPolygon(new[] { 0f, 0f, w, 0f, w, h, 0f, h }, new[] { tc, tc, bc, bc });

            float pulse = 0.85f + Mathf.Sin(_time * 1.3f) * 0.15f;
            for (int i = 0; i < 6; i++)
                _canvas.DrawRect(0f, h * 0.55f + i * h * 0.07f, w, h * 0.07f, ToCanvas(glow, (0.05f + i * 0.025f) * pulse));

            Color[] colours = { far, mid, near, Darkened(near, 0.35f) };
            float[] factors = { 0.06f, 0.12f, 0.22f, 0.38f };
            float[] baseline = { 0.74f, 0.80f, 0.88f, 1.02f };
            float[] maxHeight = { 0.42f, 0.5f, 0.55f, 0.5f };
            for (int layer = 0; layer < 4; layer++)
                DrawLayer(_canvas, layer, colours[layer], factors[layer], baseline[layer], maxHeight[layer], window);
        }

        private void DrawLayer(GodotCanvas _canvas, int layer, Color colour, float factor, float baselineFraction, float maxHeightFraction, Color window)
        {
            float w = ViewSize.x, h = ViewSize.y;
            float scroll = CameraCenter.x * factor;
            float baseY = h * baselineFraction - (CameraCenter.y + 250f) * factor * 0.15f;
            float step = 150f + layer * 40f;
            int first = Mathf.FloorToInt(scroll / step) - 1;
            int last = Mathf.CeilToInt((scroll + w) / step) + 2;
            CanvasColor cc = ToCanvas(colour);
            for (int k = first; k <= last; k++)
            {
                float bw = step * (0.7f + Hash(k, layer) * 0.6f);
                float bh = h * maxHeightFraction * (0.25f + Hash(k, layer + 9f) * 0.75f);
                float x = k * step - scroll;
                _canvas.DrawRect(x, baseY - bh, bw, bh + h, cc);
                if (Hash(k, layer + 3f) > 0.7f)
                    _canvas.DrawLine(x + bw * 0.5f, baseY - bh, x + bw * 0.5f, baseY - bh - 40f - layer * 10f, cc, 3f);
                if (layer < 1) continue;
                int row = 0;
                for (float wy = baseY - bh + 14f; wy < baseY - 8f; wy += 26f, row++)
                {
                    int col = 0;
                    for (float wx = x + 10f; wx < x + bw - 12f; wx += 24f, col++)
                        if (Hash(k * 31 + col, row + layer * 97) > 0.72f)
                            _canvas.DrawRect(wx, wy, 8f, 12f, ToCanvas(window, 0.35f + 0.35f * Hash(col + k, row)));
                }
            }
        }

        private static CanvasColor ToCanvas(Color c, float? alpha = null) =>
            Phase11Helper.ToCanvasColor(new Color(c.r, c.g, c.b, alpha ?? c.a));
    }
}
