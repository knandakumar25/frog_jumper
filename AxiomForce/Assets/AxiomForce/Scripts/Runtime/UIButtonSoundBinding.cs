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

        /// <summary>Attaches the click listener and records whether focus is handled by the button's own script.</summary>
        internal void Bind(UnityEngine.UI.Button button, bool playOnFocus)
        {
            _button = button;
            _playOnFocus = playOnFocus;
            button.onClick.AddListener(OnClick);
        }

        /// <summary>Ordinary buttons play a hover cue on selection, the uGUI equivalent of Godot's focus-entered signal.</summary>
        public void OnSelect(BaseEventData eventData)
        {
            if (_playOnFocus) UISoundManager.Instance?.PlayHoverSound();
        }

        /// <summary>Plays the activation cue for either a regular or a custom button.</summary>
        private void OnClick()
        {
            if (isActiveAndEnabled) UISoundManager.Instance?.PlayClickSound();
        }

        /// <summary>Removes the activation listener if the binding is removed while the button remains.</summary>
        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(OnClick);
        }
    }
}
