using UnityEngine;

namespace AxiomForce
{
    /// <summary>Provides a shared sine pulse for neon emissive effects.</summary>
    public sealed class NeonPulseManager : MonoBehaviour
    {
        [SerializeField] private float basePulseSpeed = 2f;
        [SerializeField] private float pulseAmplitude = 1f;
        private float _time;

        /// <summary>The pulse component registered by the persistent manager root.</summary>
        public static NeonPulseManager? Instance { get; private set; }

        /// <summary>Pulse phase speed in radians per second.</summary>
        public float BasePulseSpeed { get => basePulseSpeed; set => basePulseSpeed = value; }

        /// <summary>Peak pulse intensity.</summary>
        public float PulseAmplitude { get => pulseAmplitude; set => pulseAmplitude = value; }

        /// <summary>Registers the shared pulse source.</summary>
        public void Initialize() => Instance = this;

        /// <summary>Advances a frame of the same scaled clock as the original's visual process.</summary>
        private void Update() => Advance(Time.deltaTime);

        /// <summary>Advances the phase by a supplied frame duration in seconds.</summary>
        internal void Advance(float delta) => _time += delta * basePulseSpeed;

        /// <summary>Returns intensity at the shared phase.</summary>
        public float GetPulseValue() => GetPulseValueWithOffset(0f);

        /// <summary>Returns intensity at the shared phase plus a local offset in radians.</summary>
        public float GetPulseValueWithOffset(float offset) => (Mathf.Sin(_time + offset) + 1f) * 0.5f * pulseAmplitude;

        /// <summary>Changes the speed without resetting phase.</summary>
        public void SetPulseSpeed(float speed) => BasePulseSpeed = speed;

        /// <summary>Releases the static reference when the root is destroyed.</summary>
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
