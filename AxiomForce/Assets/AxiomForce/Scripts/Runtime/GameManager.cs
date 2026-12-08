using System;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>The persistent application state. The level-local scoring component is <see cref="LevelGameManager"/>.</summary>
    public sealed class GameManager : MonoBehaviour
    {
        /// <summary>States use the original original numeric values for comparisons and event traces.</summary>
        public enum State { MainMenu, StoryIntro, Gameplay, Paused, GameOver }

        /// <summary>The component registered by the persistent manager root.</summary>
        public static GameManager? Instance { get; private set; }

        /// <summary>Application state; starts on the main menu.</summary>
        public State CurrentState { get; private set; } = State.MainMenu;

        /// <summary>The player's display username.</summary>
        public string PlayerUsername { get; set; } = "";

        /// <summary>The player's level carried across state changes.</summary>
        public int PlayerLevel { get; set; } = 1;

        /// <summary>Fires once for each valid change to a different state.</summary>
        public event Action<State>? StateChanged;

        /// <summary>Registers this component in the original autoload order.</summary>
        public void Initialize() => Instance = this;

        /// <summary>Applies a valid state and notifies listeners without changing the simulation clock.</summary>
        public void SetGameState(State state)
        {
            if ((uint)state > (uint)State.GameOver)
            {
                Debug.LogWarning($"GameManager ignored unknown game state: {(int)state}");
                return;
            }

            if (CurrentState == state) return;
            CurrentState = state;
            StateChanged?.Invoke(state);
        }

        /// <summary>Releases the static reference when the root is destroyed.</summary>
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
