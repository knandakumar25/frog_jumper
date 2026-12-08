using System.Linq;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Renders the circular action control and its locale-sensitive caption.</summary>
    [RequireComponent(typeof(GoHudGraphic))]
    public sealed class TouchButtonView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _label = null!;

        /// <summary>Gets the serialized rectangle used for this button's on-screen position.</summary>
        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Uses the authored circle, font and fitted label geometry for the current state.</summary>
        public void Draw(TouchButtonSpec spec, float diameter, bool held, LocaleService? locale)
        {
            GetComponent<GoHudGraphic>().SetHeld(held);
            string caption = locale?.Translate(spec.Label) ?? spec.Label;
            bool ascii = caption.All(c => c <= 127);
            var font = ascii ? AssetPaths.LoadTmpFont("app://assets/fonts/Orbitron-VariableFont.ttf")
                : locale?.ThemeDefaultFont;
            if (font != null) _label.font = font;
            _label.isRightToLeftText = locale?.Language.Rtl == true && !ascii;
            _label.color = held ? Color.white : GoHudGraphic.Cyan;
            _label.text = ArabicShaper.Shape(caption.ToUpperInvariant(), reverseArabicRuns: !_label.isRightToLeftText);
            float radius = diameter * .5f - 2;
            _label.fontSize = Mathf.Clamp(Mathf.RoundToInt(radius * .38f), 10, 22);
            float width = _label.GetPreferredValues(_label.text).x;
            if (width > radius * 1.7f)
                _label.fontSize = Mathf.Max(8, Mathf.FloorToInt(_label.fontSize * radius * 1.7f / width));
        }
    }
}
