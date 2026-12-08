#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Compatibility adapter forwarding mission events to the single shared English speech owner.</summary>
    public sealed class NamesDialogue : MonoBehaviour
    {
        public NamesWithoutNumbersMission Mission = null!;
        public string VoiceDirectory = "app://assets/audio/names/";

        public void Enqueue(string id) => Mission?.PlayStoryCue("names." + id);
        public void EnqueueText(string id, string text) => Mission?.PlayStoryCue("m05.fragment" + id.Replace("testimony", ""));
        public void Cancel() => Mission?.Speech?.Cancel();
    }
}
