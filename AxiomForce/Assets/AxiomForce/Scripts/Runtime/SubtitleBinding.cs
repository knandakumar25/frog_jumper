using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Refreshes the displayed cue when its locale changes, independently of the timeline and audio player.</summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class SubtitleBinding : MonoBehaviour
    {
        private string _cue = "";
        private string _fallback = "";
        private string _inventoryKey = "";
        private LocaleService? _locale;

        /// <summary>Changes the visible cue using the timeline's stable ID and original authored text.</summary>
        public void SetCue(string cueId, string authoredText, string inventoryKey = "")
        {
            _cue = cueId;
            _fallback = authoredText;
            _inventoryKey = inventoryKey;
            Refresh();
        }

        /// <summary>Subscribes only while this subtitle label is active.</summary>
        private void OnEnable()
        {
            _locale = LocaleService.Instance;
            if (_locale != null) _locale.LanguageChanged += RefreshLocale;
            Refresh();
        }

        /// <summary>Releases the active display subscription.</summary>
        private void OnDisable()
        {
            if (_locale != null) _locale.LanguageChanged -= RefreshLocale;
            _locale = null;
        }

        /// <summary>Redraws the active cue without moving or restarting the timeline.</summary>
        private void RefreshLocale(string _) => Refresh();

        /// <summary>Updates the text, script font and direction for the current cue.</summary>
        private void Refresh()
        {
            var text = GetComponent<TMP_Text>();
            var locale = _locale ?? LocaleService.Instance;
            text.isRightToLeftText = locale?.Language.Rtl == true;
            string raw = locale?.Subtitle(_cue, _fallback, _inventoryKey) ?? _fallback;
            text.text = ArabicShaper.Shape(raw, reverseArabicRuns: !text.isRightToLeftText);
            if (locale?.ThemeFallback is { } font) text.font = font;
        }
    }
}
