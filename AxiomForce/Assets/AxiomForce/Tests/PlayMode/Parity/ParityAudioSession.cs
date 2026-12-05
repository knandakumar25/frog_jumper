using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Puts <see cref="GodotAudio"/> into the same known state for every front-end capture, so a fixture's audio
    /// events no longer depend on what the previous test left in the mixer.
    /// </summary>
    /// <remarks>
    /// <para>Like <see cref="AudioParityScene"/>: Unity's loop stops driving the mixer (the scene's
    /// <c>AfterTrace</c> runs one idle step and one 800-frame mix per tick, as Godot's Movie Maker does at 60 fps),
    /// playback is silent, the voices are cleared, and the current 512-frame mix step starts with
    /// <see cref="AudioParityScene.StartToMix"/> frames left. The previous switches come back, and the voices are
    /// cleared again, when the scene root is destroyed.</para>
    /// <para>Call <see cref="Begin"/> first in the scene constructor, before anything can start a sound, and
    /// <see cref="MixBuildFrame"/> last, for the frame that built the Godot scene before tick 0.</para>
    /// </remarks>
    internal static class ParityAudioSession
    {
        /// <summary>Takes over the mixer for the capture scene under <paramref name="root"/>.</summary>
        public static void Begin(GameObject root)
        {
            var restore = root.AddComponent<Restore>();
            restore.DriveFromUpdate = GodotAudio.DriveFromUpdate;
            restore.Audible = GodotAudio.Audible;
            GodotAudio.DriveFromUpdate = false;
            GodotAudio.Audible = false;
            GodotAudio.Reset(AudioParityScene.StartToMix);
        }

        /// <summary>Mixes the frame that built the scene, which Godot mixes before the recorder's tick 0.</summary>
        public static void MixBuildFrame() => GodotAudio.MixFrame();

        /// <summary>Restores the mixer switches when the capture root is destroyed.</summary>
        private sealed class Restore : MonoBehaviour
        {
            public bool DriveFromUpdate = true;
            public bool Audible = true;

            private void OnDestroy()
            {
                GodotAudio.DriveFromUpdate = DriveFromUpdate;
                GodotAudio.Audible = Audible;
                GodotAudio.Reset();
            }
        }
    }
}
