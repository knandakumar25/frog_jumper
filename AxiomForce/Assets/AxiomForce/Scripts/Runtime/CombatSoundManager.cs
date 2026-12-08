using UnityEngine;

namespace AxiomForce
{
    /// <summary>Procedural combat cues through a twelve-player Master pool, using the original's durations and gains.</summary>
    [DisallowMultipleComponent]
    public sealed class CombatSoundManager : MonoBehaviour
    {
        /// <summary>The combat sound service registered by the Boot scene.</summary>
        public static CombatSoundManager? Instance { get; private set; }

        private ProceduralSoundPool? _pool;
        private AxAudioStream _hit = null!;
        private AxAudioStream _attack = null!;
        private AxAudioStream _death = null!;

        /// <summary>Registers the auxiliary service after the original autoloads and builds its three reusable tones.</summary>
        public void Initialize()
        {
            if (Instance != null) return;
            _pool = new ProceduralSoundPool(transform, "CombatAudioPlayer_", 12, 1f);
            _hit = _pool.CreateTone("Hit", 600f, 100f, 0.08f, 0.8f);
            _attack = _pool.CreateTone("Attack", 300f, 800f, 0.12f, 0.5f);
            _death = _pool.CreateTone("Death", 200f, 50f, 0.4f, 0.9f);
            Instance = this;
        }

        /// <summary>Plays the short falling hit cue.</summary>
        public void PlayHitSound() => _pool?.Play(_hit);

        /// <summary>Plays the rising attack sweep.</summary>
        public void PlayAttackSound() => _pool?.Play(_attack);

        /// <summary>Plays the longer low death rumble.</summary>
        public void PlayDeathSound() => _pool?.Play(_death);

        /// <summary>Unregisters the Boot instance and releases its pool at Play Mode exit or root destruction.</summary>
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _pool?.Release();
        }
    }
}
