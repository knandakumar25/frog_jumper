using UnityEngine;

namespace AxiomForce
{
    /// <summary>Reserves the input prompt service's autoload position for Phase 7 bindings and glyphs.</summary>
    public sealed class InputPromptService : MonoBehaviour
    {
        /// <summary>The prompt service registered by Boot.</summary>
        public static InputPromptService Instance { get; private set; }

        /// <summary>Registers the prompt service before the Global autoload starts.</summary>
        public void Initialize() => Instance = this;

        /// <summary>Releases the singleton when this Play Mode session ends.</summary>
        private void OnDestroy()
        {
            if (ReferenceEquals(Instance, this)) Instance = null;
        }
    }
}
