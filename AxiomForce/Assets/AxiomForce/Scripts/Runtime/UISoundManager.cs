using System;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Godot's persistent UI sound service with eight pooled players and three synthesized cues.</summary>
    [DisallowMultipleComponent]
    public sealed class UISoundManager : MonoBehaviour
    {
        /// <summary>The service registered by the Boot scene.</summary>
        public static UISoundManager? Instance { get; private set; }

        private ProceduralSoundPool? _pool;
        private GodotAudioStream _hover = null!;
        private GodotAudioStream _click = null!;
        private GodotAudioStream _transition = null!;

        /// <summary>Registers the service at its autoload position and builds its reusable tones.</summary>
        public void Initialize()
        {
            if (Instance != null) return;
            _pool = new ProceduralSoundPool(transform, "UIAudioPlayer_", 8, 2f);
            _hover = _pool.CreateTone("Hover", 1200f, 1600f, 0.04f, 0.4f);
            _click = _pool.CreateTone("Click", 400f, 900f, 0.06f, 0.7f);
            _transition = _pool.CreateTone("Transition", 700f, 250f, 0.14f, 0.5f);
            Instance = this;
        }

        /// <summary>Plays the short rising focus or hover blip.</summary>
        public void PlayHoverSound() => _pool?.Play(_hover);

        /// <summary>Plays the click at button activation.</summary>
        public void PlayClickSound() => _pool?.Play(_click);

        /// <summary>Plays the descending scene navigation cue when requested by a screen.</summary>
        public void PlayTransitionSound() => _pool?.Play(_transition);

        /// <summary>
        /// Wires descendant buttons once, including inactive descendants. Ordinary buttons sound on focus and
        /// activation. The authored main menu wires a second activation sound over the CyberButton's own cue.
        /// </summary>
        public static void AutoWireButtons(Transform root, Func<UnityEngine.UI.Button, bool>? ownsHover = null,
            bool customButtonsClickTwice = false)
        {
            if (root == null || Instance == null) return;
            foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                if (button.transform == root || button.TryGetComponent<UIButtonSoundBinding>(out _)) continue;
                var binding = button.gameObject.AddComponent<UIButtonSoundBinding>();
                bool customClick = customButtonsClickTwice &&
                    button.TryGetComponent<GodotControlStyle>(out var style) && style.IndexCaption != null;
                binding.Bind(button, ownsHover?.Invoke(button) != true, customClick);
            }
        }

        /// <summary>Unregisters the Boot instance and releases its pool at Play Mode exit or root destruction.</summary>
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _pool?.Release();
        }
    }
}
