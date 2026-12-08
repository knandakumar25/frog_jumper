using System.Collections.Generic;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a <c>RichTextLabel</c> as the game uses it: BBCode text (<see cref="AxBbcode"/>) laid out
    /// by <see cref="AxRichTextLayout"/> and drawn glyph by glyph through <see cref="AxText"/>, with inline button
    /// images, a typewriter (<see cref="VisibleCharacters"/>), outlines and a shadow.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 12. The node's top-left corner is the transform's position, as for <see cref="AxLabel"/>;
    /// containers and anchors are the UI layout phase's job. Theme values default to the original's: the project font
    /// (Noto Sans) at 16, white, no outline, no shadow (offset 1, 1 and shadow outline 1 when a shadow colour is set).
    /// Each step is drawn for the whole label: shadow outline, shadow, outline, then text and images.
    /// Images are drawn with the canvas item's filter; the original's <c>LinearWithMipmaps</c>, which <c>InputGlyphText</c>
    /// sets for its 128 px button images, needs mipmapped textures, which Phase 4 left to Phase 7, so image pixels
    /// differ slightly (their place and size match). Not supported: scrolling, selection, meta links, effects,
    /// tables, <c>visible_ratio</c> and <c>visible_characters_behavior</c> other than the original's observed default.
    /// </remarks>
    [RequireComponent(typeof(AxCanvasItem))]
    public sealed class AxRichTextLabel : MonoBehaviour
    {
        private AxCanvasItem? _item;
        private string _text = "";
        private bool _bbcode = true;
        private AxFont? _font;
        private Vector2 _size;
        private Color32 _defaultColor = new Color32(255, 255, 255, 255);
        private Color32 _outlineColor = new Color32(0, 0, 0, 255);
        private Color32 _shadowColor = new Color32(0, 0, 0, 0);
        private Vector2Int _shadowOffset = new Vector2Int(1, 1);
        private int _outlineSize;
        private int _shadowOutlineSize = 1;
        private int _visibleCharacters = -1;
        private readonly AxRichTextSettings _settings = new AxRichTextSettings();
        private List<AxRichParagraph>? _parsed;
        private AxRichTextLayoutResult? _layout;

        /// <summary>The canvas item that holds the drawing, modulate and filter.</summary>
        public AxCanvasItem Item
        {
            get
            {
                if (_item == null) { _item = GetComponent<AxCanvasItem>(); _item.Draw = DrawLabel; }
                return _item;
            }
        }

        private void Awake() => Item.QueueRedraw();

        /// <summary>Marks the layout stale and asks for a redraw.</summary>
        private void Relayout() { _layout = null; Item.QueueRedraw(); }

        /// <summary><c>text</c>: BBCode when <see cref="BbcodeEnabled"/> is on.</summary>
        public string Text { get => _text; set { _text = value ?? ""; _parsed = null; Relayout(); } }

        /// <summary><c>bbcode_enabled</c> (default on here, as every game use sets it).</summary>
        public bool BbcodeEnabled { get => _bbcode; set { _bbcode = value; _parsed = null; Relayout(); } }

        /// <summary>Theme <c>normal_font</c>; null means the project font.</summary>
        public AxFont? Font { get => _font; set { _font = value; Relayout(); } }

        /// <summary>Theme <c>normal_font_size</c> (default 16).</summary>
        public int FontSize { get => _settings.FontSize; set { _settings.FontSize = value; Relayout(); } }

        /// <summary>Theme <c>default_color</c> (default white).</summary>
        public Color32 DefaultColor { get => _defaultColor; set { _defaultColor = value; Item.QueueRedraw(); } }

        /// <summary>Theme constant <c>outline_size</c> (default 0).</summary>
        public int OutlineSize { get => _outlineSize; set { _outlineSize = value; Item.QueueRedraw(); } }

        /// <summary>Theme <c>font_outline_color</c> (default black).</summary>
        public Color32 OutlineColor { get => _outlineColor; set { _outlineColor = value; Item.QueueRedraw(); } }

        /// <summary>Theme <c>font_shadow_color</c> (default transparent: no shadow).</summary>
        public Color32 ShadowColor { get => _shadowColor; set { _shadowColor = value; Item.QueueRedraw(); } }

        /// <summary>Theme constants <c>shadow_offset_x</c> and <c>shadow_offset_y</c> (default 1, 1).</summary>
        public Vector2Int ShadowOffset { get => _shadowOffset; set { _shadowOffset = value; Item.QueueRedraw(); } }

        /// <summary>Theme constant <c>shadow_outline_size</c> (default 1).</summary>
        public int ShadowOutlineSize { get => _shadowOutlineSize; set { _shadowOutlineSize = value; Item.QueueRedraw(); } }

        /// <summary><c>horizontal_alignment</c> (paragraphs without an alignment tag).</summary>
        public AxHAlign HorizontalAlignment { get => _settings.HAlign; set { _settings.HAlign = value; Relayout(); } }

        /// <summary><c>vertical_alignment</c>.</summary>
        public AxVAlign VerticalAlignment { get => _settings.VAlign; set { _settings.VAlign = value; Relayout(); } }

        /// <summary><c>autowrap_mode</c> (default WordSmart).</summary>
        public AxAutowrap AutowrapMode { get => _settings.Autowrap; set { _settings.Autowrap = value; Relayout(); } }

        /// <summary><c>fit_content</c>: the height follows the content.</summary>
        public bool FitContent { get => _settings.FitContent; set { _settings.FitContent = value; Relayout(); } }

        /// <summary>The size asked for (<c>size</c> as set).</summary>
        public Vector2 Size { get => _size; set { _size = value; Relayout(); } }

        /// <summary><c>visible_characters</c>: how many characters (images and line breaks count one each) are drawn; -1 for all.</summary>
        public int VisibleCharacters { get => _visibleCharacters; set { _visibleCharacters = value; Item.QueueRedraw(); } }

        /// <summary>Draw order among 2D renderers.</summary>
        public int SortingOrder { get => Item.SortingOrder; set => Item.SortingOrder = value; }

        /// <summary>The current layout (computed on demand).</summary>
        public AxRichTextLayoutResult Layout =>
            _layout ??= AxRichTextLayout.Layout(_font ?? AxText.Fallback, _parsed ??= AxBbcode.Parse(_text, _bbcode),
                Mathf.RoundToInt(_size.x), Mathf.RoundToInt(_size.y), _settings, ImageSize);

        /// <summary><c>get_total_character_count</c>.</summary>
        public int GetTotalCharacterCount() => Layout.CharacterCount;

        /// <summary><c>get_parsed_text</c>.</summary>
        public string GetParsedText() => Layout.ParsedText;

        /// <summary><c>get_line_count</c>.</summary>
        public int LineCount => Layout.LineCount;

        /// <summary><c>get_content_height</c> and <c>get_content_width</c>.</summary>
        public Vector2 ContentSize => new Vector2(Layout.ContentWidth, Layout.ContentHeight);

        /// <summary><c>size</c> after <c>fit_content</c> and the minimum size are applied.</summary>
        public Vector2 LaidOutSize => new Vector2(Layout.Width, Layout.Height);

        /// <summary><c>get_minimum_size</c>.</summary>
        public Vector2 MinimumSize => new Vector2(Layout.MinWidth, Layout.MinHeight);

        /// <summary>An image's pixel size from its <c>app://</c> path (0 x 0 when it cannot be loaded).</summary>
        private static (int w, int h) ImageSize(string path)
        {
            var tex = AssetPaths.Load<Texture2D>(path);
            return tex == null ? (0, 0) : (tex.width, tex.height);
        }

        /// <summary>The first <paramref name="count"/> characters of a run that are still visible.</summary>
        private string Visible(AxRichRun run)
        {
            if (_visibleCharacters < 0) return run.Text;
            int n = Mathf.Clamp(_visibleCharacters - run.FirstChar, 0, run.Text.Length);
            return run.Text.Substring(0, n);
        }

        /// <summary>Draws the shadow outline, shadow, outline and text steps, then the visible images.</summary>
        private void DrawLabel(AxCanvas canvas)
        {
            AxFont font = _font ?? AxText.Fallback;
            int size = _settings.FontSize;
            AxRichTextLayoutResult layout = Layout;
            var shadow = new CanvasColor(_shadowColor.r, _shadowColor.g, _shadowColor.b, _shadowColor.a);
            var outline = new CanvasColor(_outlineColor.r, _outlineColor.g, _outlineColor.b, _outlineColor.a);
            var fill = new CanvasColor(_defaultColor.r, _defaultColor.g, _defaultColor.b, _defaultColor.a);
            if (_shadowColor.a > 0)
                foreach (var run in layout.Runs)
                {
                    string t = Visible(run);
                    if (t.Length == 0) continue;
                    float sx = (float)run.X + _shadowOffset.x, sy = (float)run.Baseline + _shadowOffset.y;
                    canvas.DrawStringOutline(font, sx, sy, t, AxHAlign.Left, -1, size, _shadowOutlineSize, shadow);
                    canvas.DrawString(font, sx, sy, t, AxHAlign.Left, -1, size, shadow);
                }
            if (_outlineSize > 0 && _outlineColor.a > 0)
                foreach (var run in layout.Runs)
                {
                    string t = Visible(run);
                    if (t.Length > 0) canvas.DrawStringOutline(font, (float)run.X, (float)run.Baseline, t, AxHAlign.Left, -1, size, _outlineSize, outline);
                }
            foreach (var run in layout.Runs)
            {
                string t = Visible(run);
                if (t.Length > 0) canvas.DrawString(font, (float)run.X, (float)run.Baseline, t, AxHAlign.Left, -1, size, run.Color ?? fill);
            }
            foreach (var img in layout.Images)
            {
                if (_visibleCharacters >= 0 && img.Char >= _visibleCharacters) continue;
                canvas.DrawTextureRect(img.Path, (float)img.X, (float)img.Y, (float)img.Width, (float)img.Height, new CanvasColor(255, 255, 255));
            }
        }
    }
}
