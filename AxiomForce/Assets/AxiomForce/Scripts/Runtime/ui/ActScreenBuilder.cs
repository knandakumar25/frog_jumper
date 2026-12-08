#nullable enable
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Small uGUI builder shared by <see cref="ActIIEndScreen"/> and <see cref="ActIIIStartScreen"/>. It reproduces
    /// the node tree the original screens build in code (RootControl, margin, vertical box, rows, panels, labels) so
    /// the two engines can be compared by node name. Layout comes from uGUI layout groups, which stand in for
    /// The original's Container nodes. Pure construction: it holds no state and never touches the scene outside the
    /// parent it is given.
    /// </summary>
    internal static class ActScreenBuilder
    {
        /// <summary>Converts a hex string such as "00f0ff" to a colour (opaque).</summary>
        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.white;

        /// <summary>Adds an empty named child with a RectTransform, stretched to fill its parent.</summary>
        public static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Adds the overlay canvas, scaler and raycaster the screens need on their own GameObject.</summary>
        public static void AddCanvas(GameObject host, int sortingOrder)
        {
            var canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = host.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            host.AddComponent<GraphicRaycaster>();
        }

        /// <summary>Adds a margin node anchored to the given fractions, holding a vertical layout group of <paramref name="spacing"/>.</summary>
        public static RectTransform MarginWithVBox(Transform parent, string marginName, string vboxName,
            float left, float right, float top, float bottom, float spacing, TextAnchor alignment)
        {
            RectTransform margin = Child(parent, marginName);
            margin.anchorMin = new Vector2(left, 1f - bottom);
            margin.anchorMax = new Vector2(right, 1f - top);
            RectTransform vbox = Child(margin, vboxName);
            var layout = vbox.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = alignment;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return vbox;
        }

        /// <summary>Adds a horizontal row of children centred with the given spacing.</summary>
        public static RectTransform Row(Transform parent, string name, float spacing, bool expandHeight = false, bool expandWidth = true)
        {
            RectTransform row = Child(parent, name);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = expandWidth;
            layout.childForceExpandHeight = expandHeight;
            if (expandHeight) row.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            return row;
        }

        /// <summary>Adds a text label child. <paramref name="name"/> may be empty for anonymous labels.</summary>
        public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align)
        {
            RectTransform rt = Child(parent, string.IsNullOrEmpty(name) ? "Label" : name);
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.Normal;
            var element = rt.gameObject.AddComponent<LayoutElement>();
            element.minHeight = size * 1.4f;
            return label;
        }

        /// <summary>Adds one non-interactive border strip anchored between the two corners.</summary>
        private static void AddEdge(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform edge = Child(parent, name);
            edge.anchorMin = anchorMin;
            edge.anchorMax = anchorMax;
            edge.offsetMin = offsetMin;
            edge.offsetMax = offsetMax;
            var image = edge.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        /// <summary>
        /// Adds a filled panel with a coloured border (the original's StyleBoxFlat) and a vertical layout group with inner padding.
        /// Returns the inner container that holds the panel's children. Pass a transparent border colour for no border.
        /// </summary>
        public static RectTransform Panel(Transform parent, string name, Color background, float minHeight, int padding,
            Color? border = null, float borderWidth = 1f)
        {
            RectTransform outer = Child(parent, name);
            if (minHeight > 0f) outer.gameObject.AddComponent<LayoutElement>().minHeight = minHeight;
            RectTransform rt = Child(outer, "Fill");
            rt.gameObject.AddComponent<Image>().color = background;
            if (border.HasValue)
            {
                // Four edge strips drawn over the fill, so a translucent fill does not tint the border colour.
                AddEdge(outer, "EdgeTop", border.Value, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -borderWidth), Vector2.zero);
                AddEdge(outer, "EdgeBottom", border.Value, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, borderWidth));
                AddEdge(outer, "EdgeLeft", border.Value, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(borderWidth, 0));
                AddEdge(outer, "EdgeRight", border.Value, new Vector2(1, 0), Vector2.one, new Vector2(-borderWidth, 0), Vector2.zero);
            }
            var layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = 4f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rt;
        }

        /// <summary>Adds a thin coloured bar (the original ColorRect divider).</summary>
        public static void Divider(Transform parent, string name, Color color, float height)
        {
            RectTransform rt = Child(parent, name);
            rt.gameObject.AddComponent<Image>().color = color;
            rt.gameObject.AddComponent<LayoutElement>().minHeight = height;
        }

        /// <summary>Adds a bordered button with a centred label; <paramref name="onClick"/> runs when pressed.</summary>
        public static Button Button(Transform parent, string name, string text, float width, float height,
            Color fill, Color accent, float fontSize, UnityAction onClick)
        {
            RectTransform rt = Child(parent, name);
            rt.gameObject.AddComponent<Image>().color = accent;
            var button = rt.gameObject.AddComponent<Button>();
            button.onClick.AddListener(onClick);
            var element = rt.gameObject.AddComponent<LayoutElement>();
            element.minWidth = width;
            element.preferredWidth = width;
            element.minHeight = height;
            element.preferredHeight = height;
            // An inset child draws the fill so the accent colour shows as a border, as the original StyleBoxFlat does.
            RectTransform inner = Child(rt, "Fill");
            inner.offsetMin = new Vector2(2f, 2f);
            inner.offsetMax = new Vector2(-2f, -2f);
            var innerImage = inner.gameObject.AddComponent<Image>();
            innerImage.color = fill;
            innerImage.raycastTarget = false;
            TextMeshProUGUI label = Label(inner, "Label", text, fontSize, Color.white, TextAlignmentOptions.Center);
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }
    }
}
