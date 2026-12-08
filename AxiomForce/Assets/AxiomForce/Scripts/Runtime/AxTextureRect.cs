using System.Collections.Generic;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary><c>TextureRect.StretchMode</c>.</summary>
    public enum AxStretchMode { Scale, Tile, Keep, KeepCentered, KeepAspect, KeepAspectCentered, KeepAspectCovered }

    /// <summary><c>TextureRect.ExpandMode</c> (only affects the minimum size, which layout reads).</summary>
    public enum AxExpandMode { KeepSize, IgnoreSize, FitWidth, FitWidthProportional, FitHeight, FitHeightProportional }

    /// <summary>
    /// The Unity twin of a <c>TextureRect</c> as far as drawing goes: one texture drawn into a rectangle of a given
    /// <see cref="Size"/> with a stretch mode, flips and the canvas item's modulate and filter.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 7. The drawing follows the original engine <c>TextureRect::_notification(NOTIFICATION_DRAW)</c>, including its
    /// integer truncation in the keep-aspect modes. The node's top-left corner is the transform's position; the rectangle
    /// extends right and down by <see cref="Size"/>. Working out that size from anchors and containers is the UI layout
    /// phase's job, so here it is set directly. Not supported: tiling an atlas texture (the game tiles none) and flips
    /// combined with <see cref="AxStretchMode.Tile"/> (ignored, with the tile grid unflipped).
    /// </remarks>
    [RequireComponent(typeof(AxCanvasItem))]
    public sealed class AxTextureRect : MonoBehaviour
    {
        /// <summary>One quad to draw: destination rectangle (game pixels, negative size mirrors) and source region in 0..1 texture space from the top left.</summary>
        public struct Quad
        {
            /// <summary>Destination rectangle relative to the node.</summary>
            public Rect Dst;
            /// <summary>Left, top, right and bottom of the source region (0..1, v from the top).</summary>
            public Vector4 Uv;
        }

        private AxCanvasItem? _item;
        private string? _texture;
        private Vector2 _textureSize;
        private Vector2 _size;
        private AxStretchMode _stretch = AxStretchMode.Scale;
        private AxExpandMode _expand = AxExpandMode.KeepSize;
        private bool _flipH;
        private bool _flipV;

        /// <summary>The canvas item that holds the drawing, modulate and filter.</summary>
        public AxCanvasItem Item
        {
            get
            {
                if (_item == null) { _item = GetComponent<AxCanvasItem>(); _item.Draw = DrawRect; }
                return _item;
            }
        }

        private void Awake() => Item.QueueRedraw();

        /// <summary><c>texture</c>, as a <c>app://</c> path.</summary>
        public string? Texture
        {
            get => _texture;
            set
            {
                _texture = value;
                var tex = value == null ? null : AssetPaths.Load<Texture2D>(value);
                _textureSize = tex == null ? Vector2.zero : new Vector2(tex.width, tex.height);
                Item.QueueRedraw();
            }
        }

        /// <summary><c>size</c>: the rectangle's width and height in game pixels.</summary>
        public Vector2 Size { get => _size; set { _size = value; Item.QueueRedraw(); } }

        /// <summary><c>stretch_mode</c> (default <see cref="AxStretchMode.Scale"/>).</summary>
        public AxStretchMode StretchMode { get => _stretch; set { _stretch = value; Item.QueueRedraw(); } }

        /// <summary><c>expand_mode</c>; see <see cref="MinimumSize"/>.</summary>
        public AxExpandMode ExpandMode { get => _expand; set => _expand = value; }

        /// <summary><c>flip_h</c>.</summary>
        public bool FlipH { get => _flipH; set { _flipH = value; Item.QueueRedraw(); } }

        /// <summary><c>flip_v</c>.</summary>
        public bool FlipV { get => _flipV; set { _flipV = value; Item.QueueRedraw(); } }

        /// <summary>Draw order among 2D renderers.</summary>
        public int SortingOrder { get => Item.SortingOrder; set => Item.SortingOrder = value; }

        /// <summary><c>get_minimum_size</c> for the current texture, expand mode and size (what a container would reserve).</summary>
        public Vector2 MinimumSize => GetMinimumSize(_textureSize, _expand, _size);

        /// <summary><c>TextureRect::get_minimum_size</c>, including its quirk of using the height for the width of the fit modes.</summary>
        public static Vector2 GetMinimumSize(Vector2 tex, AxExpandMode mode, Vector2 size)
        {
            if (tex.x <= 0f || tex.y <= 0f) return Vector2.zero;
            switch (mode)
            {
                case AxExpandMode.KeepSize: return tex;
                case AxExpandMode.FitWidth: return new Vector2(size.y, 0f);
                case AxExpandMode.FitWidthProportional: return new Vector2(size.y * (tex.x / tex.y), 0f);
                case AxExpandMode.FitHeight: return new Vector2(0f, size.x);
                case AxExpandMode.FitHeightProportional: return new Vector2(0f, size.x * (tex.y / tex.x));
                default: return Vector2.zero;
            }
        }

        /// <summary>
        /// <c>NOTIFICATION_DRAW</c> for a <c>TextureRect</c>: the quads that fill a rectangle of <paramref name="rectSize"/>
        /// with a texture of <paramref name="tex"/> pixels. A single quad except for <see cref="AxStretchMode.Tile"/>.
        /// </summary>
        public static List<Quad> GetQuads(Vector2 tex, Vector2 rectSize, AxStretchMode mode, bool flipH, bool flipV)
        {
            var quads = new List<Quad>();
            if (tex.x <= 0f || tex.y <= 0f) return quads;
            Vector2 size = default, offset = default;
            var uv = new Vector4(0f, 0f, 1f, 1f);

            switch (mode)
            {
                case AxStretchMode.Scale: size = rectSize; break;
                case AxStretchMode.Tile:
                    // draw_texture_rect(tile): the texture repeats at its own size from the top left; edge tiles are cropped.
                    for (float y = 0f; y < rectSize.y; y += tex.y)
                        for (float x = 0f; x < rectSize.x; x += tex.x)
                        {
                            float w = Mathf.Min(tex.x, rectSize.x - x), h = Mathf.Min(tex.y, rectSize.y - y);
                            quads.Add(new Quad { Dst = new Rect(x, y, w, h), Uv = new Vector4(0f, 0f, w / tex.x, h / tex.y) });
                        }
                    return quads;
                case AxStretchMode.Keep: size = tex; break;
                case AxStretchMode.KeepCentered:
                    offset = (rectSize - tex) / 2f;   // the fraction is kept, as the original's Point2 division does
                    size = tex;
                    break;
                case AxStretchMode.KeepAspect:
                case AxStretchMode.KeepAspectCentered:
                {
                    size = rectSize;
                    // The original computes these in int: the products are float, the results are truncated toward zero.
                    int w = (int)(tex.x * size.y / tex.y);
                    int h = (int)size.y;
                    if (w > size.x) { w = (int)size.x; h = (int)(tex.y * w / tex.x); }
                    if (mode == AxStretchMode.KeepAspectCentered)
                    {
                        offset.x += (size.x - w) / 2f;
                        offset.y += (size.y - h) / 2f;
                    }
                    size = new Vector2(w, h);
                    break;
                }
                case AxStretchMode.KeepAspectCovered:
                {
                    size = rectSize;
                    float scale = Mathf.Max(size.x / tex.x, size.y / tex.y);
                    Vector2 scaled = tex * scale;
                    Vector2 pos = new Vector2(Mathf.Abs(scaled.x - size.x), Mathf.Abs(scaled.y - size.y)) / scale / 2f;
                    Vector2 rsize = size / scale;
                    // The original only uses the region when it has an area; otherwise the whole texture is drawn.
                    if (rsize.x > 0f && rsize.y > 0f)
                        uv = new Vector4(pos.x / tex.x, pos.y / tex.y, (pos.x + rsize.x) / tex.x, (pos.y + rsize.y) / tex.y);
                    break;
                }
            }

            if (flipH) size.x = -size.x;
            if (flipV) size.y = -size.y;
            quads.Add(new Quad { Dst = new Rect(offset.x, offset.y, size.x, size.y), Uv = uv });
            return quads;
        }

        private void DrawRect(AxCanvas canvas)
        {
            if (_texture == null) return;
            foreach (var q in GetQuads(_textureSize, _size, _stretch, _flipH, _flipV))
                canvas.DrawTextureRectRegion(_texture, q.Dst.x, q.Dst.y, q.Dst.width, q.Dst.height, q.Uv.x, q.Uv.y, q.Uv.z, q.Uv.w, new CanvasColor(255, 255, 255));
        }
    }
}
