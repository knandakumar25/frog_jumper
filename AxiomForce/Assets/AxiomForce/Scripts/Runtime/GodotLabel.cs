using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a Godot <c>Label</c> as far as drawing goes: text laid out by <see cref="GodotLabelLayout"/> inside
    /// a rectangle of <see cref="Size"/> and drawn glyph by glyph through <see cref="GodotText.DrawString"/>, so it takes
    /// part in modulate, lights, rotation and scale like any other canvas item.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 11. The node's top-left corner is the transform's position and the rectangle extends right and
    /// down, as in <see cref="GodotTextureRect"/>; containers and anchors (which set <see cref="Size"/> in Godot) belong
    /// to the UI layout phase. A size smaller than the text's minimum size is grown to it, as Godot does
    /// (<see cref="LaidOutSize"/>). Theme values default to Godot's default theme: Noto Sans (the project font) at 16,
    /// white, line spacing 3, no shadow, no outline (black when sized), shadow outline 1. Each line draws the shadow
    /// outline, the shadow, the outline and the text, in that order (part 2 added the outlines).
    /// Not supported: <c>max_lines_visible</c>, <c>visible_characters</c>,
    /// Fill alignment and right-to-left text.
    /// </remarks>
    [RequireComponent(typeof(GodotCanvasItem))]
    public sealed class GodotLabel : MonoBehaviour
    {
        private GodotCanvasItem? _item;
        private string _text = "";
        private GodotFont? _font;
        private Vector2 _size;
        private Color32 _fontColor = new Color32(255, 255, 255, 255);
        private Color32 _shadowColor = new Color32(0, 0, 0, 0);
        private Vector2Int _shadowOffset = new Vector2Int(1, 1);
        private Color32 _outlineColor = new Color32(0, 0, 0, 255);
        private int _outlineSize;
        private int _shadowOutlineSize = 1;
        private readonly GodotLabelSettings _settings = new GodotLabelSettings();
        private GodotLabelLayoutResult? _layout;

        /// <summary>The canvas item that holds the drawing, modulate and filter.</summary>
        public GodotCanvasItem Item
        {
            get
            {
                if (_item == null) { _item = GetComponent<GodotCanvasItem>(); _item.Draw = DrawLabel; }
                return _item;
            }
        }

        private void Awake() => Item.QueueRedraw();

        /// <summary>Marks the layout stale and asks for a redraw; called by every property setter.</summary>
        private void Changed() { _layout = null; Item.QueueRedraw(); }

        /// <summary>Godot <c>text</c>.</summary>
        public string Text { get => _text; set { _text = value ?? ""; Changed(); } }

        /// <summary>Theme <c>font</c>; null means the project font (<see cref="GodotText.Fallback"/>).</summary>
        public GodotFont? Font { get => _font; set { _font = value; Changed(); } }

        /// <summary>Theme <c>font_size</c> (default 16).</summary>
        public int FontSize { get => _settings.FontSize; set { _settings.FontSize = value; Changed(); } }

        /// <summary>Theme <c>font_color</c> (default white).</summary>
        public Color32 FontColor { get => _fontColor; set { _fontColor = value; Item.QueueRedraw(); } }

        /// <summary>Theme <c>font_shadow_color</c> (default transparent, which draws no shadow).</summary>
        public Color32 ShadowColor { get => _shadowColor; set { _shadowColor = value; Item.QueueRedraw(); } }

        /// <summary>Theme constants <c>shadow_offset_x</c> and <c>shadow_offset_y</c> (default 1, 1).</summary>
        public Vector2Int ShadowOffset { get => _shadowOffset; set { _shadowOffset = value; Item.QueueRedraw(); } }

        /// <summary>Theme constant <c>outline_size</c> (default 0, no outline): the stroke around each glyph, drawn under the text.</summary>
        public int OutlineSize { get => _outlineSize; set { _outlineSize = value; Item.QueueRedraw(); } }

        /// <summary>Theme <c>font_outline_color</c> (default black).</summary>
        public Color32 OutlineColor { get => _outlineColor; set { _outlineColor = value; Item.QueueRedraw(); } }

        /// <summary>Theme constant <c>shadow_outline_size</c> (default 1): the stroke drawn under the shadow, when there is a shadow.</summary>
        public int ShadowOutlineSize { get => _shadowOutlineSize; set { _shadowOutlineSize = value; Item.QueueRedraw(); } }

        /// <summary>Theme constant <c>line_spacing</c> (default 3).</summary>
        public int LineSpacing { get => _settings.LineSpacing; set { _settings.LineSpacing = value; Changed(); } }

        /// <summary>Godot <c>horizontal_alignment</c>.</summary>
        public GodotHAlign HorizontalAlignment { get => _settings.HAlign; set { _settings.HAlign = value; Changed(); } }

        /// <summary>Godot <c>vertical_alignment</c>.</summary>
        public GodotVAlign VerticalAlignment { get => _settings.VAlign; set { _settings.VAlign = value; Changed(); } }

        /// <summary>Godot <c>autowrap_mode</c>.</summary>
        public GodotAutowrap AutowrapMode { get => _settings.Autowrap; set { _settings.Autowrap = value; Changed(); } }

        /// <summary>Godot <c>text_overrun_behavior</c>.</summary>
        public GodotOverrun TextOverrunBehavior { get => _settings.Overrun; set { _settings.Overrun = value; Changed(); } }

        /// <summary>Godot <c>uppercase</c>.</summary>
        public bool Uppercase { get => _settings.Uppercase; set { _settings.Uppercase = value; Changed(); } }

        /// <summary>The size asked for (Godot <c>size</c> as set); zero means none, so the label takes its minimum size.</summary>
        public Vector2 Size { get => _size; set { _size = value; Changed(); } }

        /// <summary>Draw order among 2D renderers.</summary>
        public int SortingOrder { get => Item.SortingOrder; set => Item.SortingOrder = value; }

        /// <summary>The current layout (computed on demand).</summary>
        public GodotLabelLayoutResult Layout =>
            _layout ??= GodotLabelLayout.Layout(_font ?? GodotText.Fallback, _text, Mathf.RoundToInt(_size.x), Mathf.RoundToInt(_size.y), _settings);

        /// <summary>Godot <c>get_minimum_size</c>.</summary>
        public Vector2 MinimumSize => new Vector2(Layout.MinWidth, Layout.MinHeight);

        /// <summary>Godot <c>size</c> after the minimum size is applied.</summary>
        public Vector2 LaidOutSize => new Vector2(Layout.Width, Layout.Height);

        /// <summary>Godot <c>get_line_count</c>.</summary>
        public int LineCount => Layout.LineCount;

        /// <summary>
        /// Draws each line in Godot's four steps: the shadow outline and the shadow (when the shadow colour is visible),
        /// the outline (when it has a size and a visible colour), then the text.
        /// </summary>
        private void DrawLabel(GodotCanvas canvas)
        {
            GodotFont font = _font ?? GodotText.Fallback;
            int size = _settings.FontSize;
            var color = new CanvasColor(_fontColor.r, _fontColor.g, _fontColor.b, _fontColor.a);
            var shadow = new CanvasColor(_shadowColor.r, _shadowColor.g, _shadowColor.b, _shadowColor.a);
            foreach (GodotLabelLine line in Layout.Lines)
            {
                if (line.Text.Length == 0) continue;
                if (_shadowColor.a > 0)
                {
                    int sx = line.X + _shadowOffset.x, sy = line.Baseline + _shadowOffset.y;
                    canvas.DrawStringOutline(font, sx, sy, line.Text, GodotHAlign.Left, -1, size, _shadowOutlineSize, shadow);
                    canvas.DrawString(font, sx, sy, line.Text, GodotHAlign.Left, -1, size, shadow);
                }
                if (_outlineSize > 0 && _outlineColor.a > 0)
                    canvas.DrawStringOutline(font, line.X, line.Baseline, line.Text, GodotHAlign.Left, -1, size, _outlineSize, new CanvasColor(_outlineColor.r, _outlineColor.g, _outlineColor.b, _outlineColor.a));
                canvas.DrawString(font, line.X, line.Baseline, line.Text, GodotHAlign.Left, -1, size, color);
            }
        }
    }
}
