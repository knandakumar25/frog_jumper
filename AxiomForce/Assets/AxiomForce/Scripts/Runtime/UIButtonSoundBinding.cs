using UnityEngine;
using UnityEngine.EventSystems;

namespace AxiomForce
{
    /// <summary>Owns one automatically wired button's sound handlers for the button's lifetime.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class UIButtonSoundBinding : MonoBehaviour, ISelectHandler
    {
        private UnityEngine.UI.Button? _button;
        private bool _playOnFocus;
        private bool _extraClick;

        /// <summary>Attaches the sound listener with the authored button's focus and activation settings.</summary>
        internal void Bind(UnityEngine.UI.Button button, bool playOnFocus, bool extraClick)
        {
            _button = button;
            _playOnFocus = playOnFocus;
            _extraClick = extraClick;
            button.onClick.AddListener(OnClick);
        }

        /// <summary>Ordinary buttons play a hover cue on selection, the uGUI equivalent of the original's focus-entered signal.</summary>
        public void OnSelect(BaseEventData eventData)
        {
            if (_playOnFocus && _button != null &&
                (_button.IsInteractable() || GetComponentInParent<FrontEndScreen>()?.AllowsDisabledFocus(_button) == true))
                UISoundManager.Instance?.PlayHoverSound();
        }

        /// <summary>Plays the activation cue for either a regular or a custom button.</summary>
        private void OnClick()
        {
            if (!isActiveAndEnabled) return;
            var sounds = UISoundManager.Instance;
            sounds?.PlayClickSound();
            if (_extraClick) sounds?.PlayClickSound();
        }

        /// <summary>Removes the activation listener if the binding is removed while the button remains.</summary>
        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(OnClick);
        }
    }
}
