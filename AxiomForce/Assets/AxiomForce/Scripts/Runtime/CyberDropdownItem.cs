using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// One option of a converted <c>CyberDropdown</c> list. The original's <c>OpenPopup</c> builds each option as a
    /// Button whose normal style marks the current choice (a translucent blue fill and a 4-pixel magenta bar on the
    /// left); every other option has a plain dark fill. This component, on the dropdown's item template, picks that
    /// normal style from the item's toggle when TMP builds the list.
    /// </summary>
    /// <remarks>
    /// <para>TMP instantiates each item from the active template (so <see cref="Awake"/> runs at once, with no
    /// parent yet), parents it under the list, and then sets <see cref="Toggle.isOn"/> for the current value (the
    /// template is off, so only the current option fires the change). The style is read when the canvas next
    /// rebuilds, after <c>Show</c> returns.</para>
    /// <para>The first item, once parented, also does two list-wide jobs that have no later hook inside <c>Show</c>: it shows the
    /// scrollbar only when the options overflow the 260-pixel view (the original's ScrollContainer is in auto mode; uGUI's
    /// auto-hide waits for a frame), and it tells <see cref="CyberDropdownBody"/> that the list is open.</para>
    /// <para>The original's hover style has an 18-pixel left content margin where the normal style has 14, so the hovered
    /// option's text moves 4 pixels right. Focus is only an overlay in the original engine and keeps the normal margin, so a
    /// keyboard-focused option does not move.</para>
    /// </remarks>
    [RequireComponent(typeof(Toggle))]
    public sealed class CyberDropdownItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>The original option height (CustomMinimumSize.y) and the VBox separation below it.</summary>
        public const float Height = 42f, Gap = 4f;
        /// <summary>The original ScrollContainer minimum height inside the popup panel.</summary>
        public const float ViewHeight = 260f;

        /// <summary>The current choice's normal style.</summary>
        public static readonly AxControlStyle.Skin Chosen = new()
        {
            Background = new Color(0f, .4f, .6f, .4f), Stroke = new Color(1f, 0f, .5f, .95f),
            Border = new Vector4(4, 0, 0, 0), Expand = new Vector4(0, 0, 0, -Gap)
        };

        /// <summary>Extra left content margin of the original's hover style (18) over the normal style (14).</summary>
        public const float HoverShift = 4f;

        /// <summary>Every other option's normal style.</summary>
        public static readonly AxControlStyle.Skin Plain = new()
        {
            Background = new Color(.06f, .12f, .22f, .8f), Expand = new Vector4(0, 0, 0, -Gap)
        };

        private Toggle _toggle;
        private AxControlStyle _style;
        private RectTransform _caption;
        private float _captionLeft;
        private bool _shifted;

        /// <summary>Connects to the toggle before TMP sets the current option.</summary>
        private void Awake()
        {
            _toggle = GetComponent<Toggle>();
            _style = GetComponent<AxControlStyle>();
            var label = GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                _caption = label.rectTransform;
                _captionLeft = _caption.offsetMin.x;
            }
            _toggle.onValueChanged.AddListener(_ => Apply());
            Apply();
        }

        /// <summary>After TMP parents the first real option (index 0 is the item template), sets up the list.</summary>
        private void OnTransformParentChanged()
        {
            if (transform.parent == null || transform.GetSiblingIndex() != 1) return;
            var dropdown = GetComponentInParent<TMP_Dropdown>();
            var scroll = GetComponentInParent<ScrollRect>();
            if (dropdown != null && scroll != null && scroll.verticalScrollbar != null)
            {
                float content = dropdown.options.Count * (Height + Gap) - Gap;
                scroll.verticalScrollbar.gameObject.SetActive(content > ViewHeight);
            }
            if (dropdown != null && dropdown.TryGetComponent<CyberDropdownBody>(out var body)) body.Refresh();
        }

        /// <summary>Moves the text to the hover style's content margin while the pointer is over the option.</summary>
        public void OnPointerEnter(PointerEventData eventData) => Shift(_toggle.IsInteractable());

        /// <summary>Returns the text to the normal style's content margin.</summary>
        public void OnPointerExit(PointerEventData eventData) => Shift(false);

        /// <summary>Puts the caption's left edge at the normal or hover content margin.</summary>
        private void Shift(bool hovered)
        {
            if (_caption == null || hovered == _shifted) return;
            _shifted = hovered;
            var min = _caption.offsetMin;
            min.x = _captionLeft + (hovered ? HoverShift : 0f);
            _caption.offsetMin = min;
        }

        /// <summary>A recycled or closed option starts unhovered.</summary>
        private void OnDisable() => Shift(false);

        /// <summary>Uses the chosen or plain normal style for the toggle's current state.</summary>
        private void Apply()
        {
            if (_style == null) return;
            _style.Normal = _toggle.isOn ? Chosen : Plain;
            _style.SetVerticesDirty();
        }
    }
}
