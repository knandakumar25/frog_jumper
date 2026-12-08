#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Compatibility adapter forwarding mission events to the single shared English speech owner.</summary>
    public sealed class AegisDialogue : MonoBehaviour
    {
        public ShatteredAegisMission Mission = null!;
        public string VoiceDirectory = "app://assets/audio/aegis/";

        public void Enqueue(string id) => Mission?.PlayStoryCue("aegis." + id);

        public void ResetBossAttempt()
        {
            if (Mission?.Speech == null) return;
            foreach (string id in new[] { "arena", "phase2", "phase3" })
                Mission.Speech.Forget("aegis." + id);
        }

        public void Cancel() => Mission?.Speech?.Cancel();
    }
}
