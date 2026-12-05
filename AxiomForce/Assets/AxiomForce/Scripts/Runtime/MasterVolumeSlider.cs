using UnityEngine;

namespace AxiomForce
{
    /// <summary>Connects the settings slider to the Master bus when the player applies settings.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.UI.Slider))]
    public sealed class MasterVolumeSlider : MonoBehaviour
    {
        private UnityEngine.UI.Slider _slider = null!;

        /// <summary>Initializes the slider from current Master volume when the settings screen first becomes ready.</summary>
        private void Awake()
        {
            _slider = GetComponent<UnityEngine.UI.Slider>();
            _slider.SetValueWithoutNotify(GodotAudio.MasterVolumeLinear);
        }

        /// <summary>Writes the draft slider value to the bus. Wire this to the settings Apply action.</summary>
        public void Apply() => GodotAudio.MasterVolumeLinear = _slider.value;
    }
}
