using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Creates the reference's code-built uGUI widgets on converted layout nodes.</summary>
    public static class FrontEndMenuWidgets
    {
        /// <summary>Default cyan used by the reference's menu controls and focus feedback.</summary>
        public static readonly Color Cyan = new(0f, .94f, 1f);
        private const string FontDirectory = "app://assets/fonts/";
        private const string ButtonPath = "app://assets/images/cyber_button_";
        private const string Glyphs = "__PromptGlyphs";

        /// <summary>Resolves a localized presentation key or uses the authored fallback.</summary>
        public static string Translate(string key) => LocaleService.Instance?.Translate(key) ?? key;

        /// <summary>Creates a local RectTransform with the exact supplied sibling name.</summary>
        public static RectTransform Rect(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Applies anchors and pixel offsets measured from the parent's top-left.</summary>
        public static void Bounds(RectTransform rect, Vector2 min, Vector2 max, float left, float top, float right, float bottom)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = new Vector2(left, -bottom);
            rect.offsetMax = new Vector2(right, -top);
        }

        /// <summary>Creates a visible text label with theme fonts and safe literal text.</summary>
        public static TMP_Text Label(Transform parent, string name, string value, float size,
            Color tint, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, string font = null)
        {
            var label = Rect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = (font == null ? null : AssetPaths.LoadTmpFont(FontDirectory + font))
                ?? LocaleService.Instance?.ThemeDefaultFont ?? TMP_Settings.defaultFontAsset;
            label.fontSize = size;
            label.color = tint;
            label.text = value;
            label.alignment = alignment;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Creates a button with focus and hover feedback, optional cyber art, and one callback.</summary>
        public static Button Button(Transform parent, string name, string text, Action pressed, float width = 0f,
            float height = 42f, string detail = null, bool warning = false, AxControlStyle theme = null)
        {
            var rect = Rect(parent, name);
            var layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.minWidth = width;
            layout.minHeight = height;
            layout.flexibleWidth = width == 0f ? 1f : 0f;

            var button = rect.gameObject.AddComponent<Button>();
            AxControlStyle surface = null;
            if (theme != null)
            {
                surface = rect.gameObject.AddComponent<AxControlStyle>();
                surface.Normal = theme.Normal;
                surface.Hover = theme.Hover;
                surface.Focus = theme.Focus;
                surface.Pressed = theme.Pressed;
                surface.Disabled = theme.Disabled;
                surface.CaptionColors = theme.CaptionColors;
                button.targetGraphic = surface;
                button.transition = Selectable.Transition.None;
            }
            else
            {
                var image = rect.gameObject.AddComponent<Image>();
                image.sprite = AssetPaths.Load<Sprite>(ButtonPath + "normal.png");
                image.color = image.sprite != null ? Color.white : new Color(.08f, .16f, .26f, .98f);
                button.targetGraphic = image;
                if (image.sprite != null)
                {
                    var hover = AssetPaths.Load<Sprite>(ButtonPath + "hover.png");
                    button.spriteState = new SpriteState { highlightedSprite = hover, selectedSprite = hover,
                        pressedSprite = AssetPaths.Load<Sprite>(ButtonPath + "pressed.png") };
                    button.transition = Selectable.Transition.SpriteSwap;
                }
                else
                {
                    var colors = button.colors;
                    colors.highlightedColor = colors.selectedColor = Cyan;
                    button.colors = colors;
                }
            }

            Color ink = warning ? new Color(1f, .4f, .5f) : new Color(.88f, .98f, 1f);
            var caption = Label(rect, "__Caption", text, detail == null ? 16f : 20f, ink,
                TextAlignmentOptions.Midline, "Rajdhani-Bold.ttf");
            if (surface != null) surface.Caption = caption;
            Bounds(caption.rectTransform, Vector2.zero, Vector2.one, 8, 1, -8, detail == null ? -1 : -14);
            if (detail != null)
            {
                var sub = Label(rect, "__Detail", detail, 12, warning ? ink : Cyan, TextAlignmentOptions.Midline);
                Bounds(sub.rectTransform, Vector2.zero, Vector2.right, 8, height - 18, -8, height - 2);
            }
            // The shared walker wires descendants, so pass the containing row rather than the button itself.
            UISoundManager.AutoWireButtons(parent);
            button.onClick.AddListener(() => pressed());
            return button;
        }

        /// <summary>Overwrites a button caption created by the converter or the dynamic widget factory.</summary>
        public static void Caption(Selectable button, string text)
        {
            var caption = button?.transform.Find("__Caption")?.GetComponent<TMP_Text>();
            if (caption != null) caption.text = text;
        }

        /// <summary>Creates a dynamic horizontal row that can participate in a parent layout.</summary>
        public static HorizontalLayoutGroup Row(Transform parent, string name, float spacing, TextAnchor alignment)
        {
            var group = Rect(parent, name).gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.childAlignment = alignment;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            return group;
        }

        /// <summary>Removes old generated children before repopulating a dynamic region.</summary>
        public static void Clear(Transform parent)
        {
            while (parent.childCount > 0)
            {
                var child = parent.GetChild(0);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        /// <summary>Renders marked input text with the existing hardware glyph textures.</summary>
        public static void SetPrompt(TMP_Text label, string text, Color tint, int glyphHeight)
        {
            var existing = label.transform.Find(Glyphs);
            var group = existing == null ? null : existing.GetComponent<HorizontalLayoutGroup>();
            label.text = InputGlyphText.ToPlain(text);
            label.color = tint;
            if (!InputGlyphText.HasImage(text))
            {
                if (group != null) group.gameObject.SetActive(false);
                return;
            }

            bool left = label.alignment == TextAlignmentOptions.MidlineLeft || label.alignment == TextAlignmentOptions.Left;
            bool right = label.alignment == TextAlignmentOptions.MidlineRight || label.alignment == TextAlignmentOptions.Right;
            group ??= Row(label.transform, Glyphs, 0, TextAnchor.MiddleCenter);
            group.childAlignment = left ? TextAnchor.MiddleLeft : right ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            group.gameObject.SetActive(true);
            if (group.GetComponent<CanvasGroup>() == null) group.gameObject.AddComponent<CanvasGroup>();
            Bounds(group.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, 0, 0, 0, 0);
            Clear(group.transform);
            label.alpha = 0f;
            foreach (var (value, path) in InputGlyphText.Runs(text))
            {
                var texture = path == null ? null : AssetPaths.Load<Texture2D>(path);
                if (texture != null)
                {
                    var image = Rect(group.transform, "Glyph").gameObject.AddComponent<RawImage>();
                    image.texture = texture;
                    image.raycastTarget = false;
                    var size = image.gameObject.AddComponent<LayoutElement>();
                    size.preferredHeight = glyphHeight;
                    size.preferredWidth = glyphHeight * (float)texture.width / texture.height;
                }
                else
                {
                    var part = Label(group.transform, "Text", value, label.fontSize, tint);
                    part.font = label.font;
                    part.textWrappingMode = TextWrappingModes.NoWrap;
                    // Trailing spaces aren't measured by TMP's preferred width.
                    var size = part.gameObject.AddComponent<LayoutElement>();
                    size.preferredWidth = part.GetPreferredValues(value.Replace(' ', '\u00a0')).x;
                }
            }
        }

        /// <summary>Fades both glyphs and text in a prompt independently of its layout.</summary>
        public static void SetPromptOpacity(TMP_Text label, float opacity)
        {
            var group = label.transform.Find(Glyphs)?.GetComponent<CanvasGroup>();
            if (group != null && group.gameObject.activeSelf) group.alpha = opacity;
            else label.alpha = opacity;
        }
    }
}
