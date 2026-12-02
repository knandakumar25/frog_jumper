using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a Godot <c>Sprite2D</c>: one texture, optionally cut into a <c>hframes</c> x <c>vframes</c> grid
    /// or a <c>region_rect</c>, with <c>centered</c>, <c>offset</c>, <c>flip_h</c> and <c>flip_v</c>. It draws through its
    /// <see cref="GodotCanvasItem"/>, which also carries <c>modulate</c>, <c>self_modulate</c> and <c>texture_filter</c>.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 5. The source and destination rectangles follow Godot 4.7.2 <c>Sprite2D::_get_rects</c>: the frame
    /// size is the base rectangle divided by the grid; a centred sprite is offset by half a frame; a flip makes that
    /// destination size negative (the image is mirrored, the rectangle stays put). The texture is named by its
    /// <c>res://</c> path and loaded through <see cref="GodotRes"/>. Not supported: <c>region_filter_clip_enabled</c>,
    /// custom materials and shaders (a later slice), and snapping 2D transforms to pixels (off in this project).
    /// </remarks>
    [RequireComponent(typeof(GodotCanvasItem))]
    public sealed class GodotSprite2D : MonoBehaviour
    {
        private GodotCanvasItem? _item;
        private string? _texture;
        private Vector2 _textureSize;
        private bool _centered = true;
        private Vector2 _offset;
        private int _hframes = 1;
        private int _vframes = 1;
        private int _frame;
        private bool _regionEnabled;
        private Rect _regionRect;
        private bool _flipH;
        private bool _flipV;

        /// <summary>The canvas item that holds the drawing, modulate and filter.</summary>
        public GodotCanvasItem Item
        {
            get
            {
                if (_item == null)
                {
                    _item = GetComponent<GodotCanvasItem>();
                    _item.Draw = DrawSprite;
                }
                return _item;
            }
        }

        private void Awake() => Item.QueueRedraw();

        /// <summary>Godot <c>texture</c>, as a <c>res://</c> path; null for none.</summary>
        public string? Texture
        {
            get => _texture;
            set
            {
                _texture = value;
                var tex = value == null ? null : GodotRes.Load<Texture2D>(value);
                _textureSize = tex == null ? Vector2.zero : new Vector2(tex.width, tex.height);
                Item.QueueRedraw();
            }
        }

        /// <summary>The texture's size in pixels (zero when there is none).</summary>
        public Vector2 TextureSize => _textureSize;

        /// <summary>Godot <c>centered</c> (default true).</summary>
        public bool Centered { get => _centered; set { _centered = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>offset</c>.</summary>
        public Vector2 Offset { get => _offset; set { _offset = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>hframes</c> (default 1).</summary>
        public int Hframes { get => _hframes; set { _hframes = Mathf.Max(1, value); Item.QueueRedraw(); } }

        /// <summary>Godot <c>vframes</c> (default 1).</summary>
        public int Vframes { get => _vframes; set { _vframes = Mathf.Max(1, value); Item.QueueRedraw(); } }

        /// <summary>Godot <c>frame</c>: the cell of the grid to show, row by row.</summary>
        public int Frame { get => _frame; set { _frame = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>region_enabled</c>.</summary>
        public bool RegionEnabled { get => _regionEnabled; set { _regionEnabled = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>region_rect</c> in texture pixels (x, y from the top left).</summary>
        public Rect RegionRect { get => _regionRect; set { _regionRect = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>flip_h</c>.</summary>
        public bool FlipH { get => _flipH; set { _flipH = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>flip_v</c>.</summary>
        public bool FlipV { get => _flipV; set { _flipV = value; Item.QueueRedraw(); } }

        /// <summary>Draw order among 2D renderers.</summary>
        public int SortingOrder { get => Item.SortingOrder; set => Item.SortingOrder = value; }

        /// <summary>
        /// Godot <c>Sprite2D::_get_rects</c>: the destination rectangle (Godot pixels, relative to the node) and the source
        /// rectangle (texture pixels) for the current frame, with the flips as a negative destination size.
        /// </summary>
        public static void GetRects(Vector2 textureSize, bool regionEnabled, Rect region, int hframes, int vframes, int frame,
            bool centered, Vector2 offset, bool flipH, bool flipV, out Rect dst, out Rect src)
        {
            Rect baseRect = regionEnabled ? region : new Rect(0f, 0f, textureSize.x, textureSize.y);
            var frameSize = new Vector2(baseRect.width / hframes, baseRect.height / vframes);
            var frameOffset = new Vector2((frame % hframes) * frameSize.x, (frame / hframes) * frameSize.y);
            src = new Rect(baseRect.x + frameOffset.x, baseRect.y + frameOffset.y, frameSize.x, frameSize.y);
            Vector2 d = offset;
            if (centered) d -= frameSize / 2f;
            dst = new Rect(d.x, d.y, flipH ? -frameSize.x : frameSize.x, flipV ? -frameSize.y : frameSize.y);
        }

        private void DrawSprite(GodotCanvas canvas)
        {
            if (_texture == null || _textureSize.x <= 0f || _textureSize.y <= 0f) return;
            GetRects(_textureSize, _regionEnabled, _regionRect, _hframes, _vframes, _frame, _centered, _offset, _flipH, _flipV, out Rect dst, out Rect src);
            // Colour is white: modulate is applied by the canvas item's renderer, not baked into the vertices.
            canvas.DrawTextureRectRegion(_texture, dst.x, dst.y, dst.width, dst.height,
                src.x / _textureSize.x, src.y / _textureSize.y, (src.x + src.width) / _textureSize.x, (src.y + src.height) / _textureSize.y,
                new CanvasColor(255, 255, 255));
        }
    }
}
