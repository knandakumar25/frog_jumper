using System.Collections.Generic;

namespace AxiomForce
{
    /// <summary>Spoken-line level matching with the measured gains and the limited Phase 5 Voice bus.</summary>
    public static class VoiceGain
    {
        /// <summary>The generated table of measured recordings.</summary>
        public const string TablePath = "res://assets/audio/voice_gain.json";

        /// <summary>The dedicated bus with the speech peak limiter. It sends to SFX, then Master.</summary>
        public const string VoiceBus = "Voice";

        /// <summary>Maximum voice gain magnitude in dB, matching the generator.</summary>
        public const float MaxGainDb = 12f;

        private static readonly GainTable Table = new(TablePath, MaxGainDb);

        /// <summary>Parses the generated table with the voice gain limits.</summary>
        public static Dictionary<string, float> Parse(string json) => GainTable.Parse(json, MaxGainDb);

        /// <summary>Routes to the dedicated Voice bus when present, or to SFX if the layout lacks Voice.</summary>
        public static string Bus => GodotAudio.GetBusIndex(VoiceBus) >= 0 ? VoiceBus : "SFX";

        /// <summary>Looks up a line gain. Without the limiter's bus, cuts still apply and boosts are suppressed.</summary>
        public static float GainDb(string resPath)
        {
            float gain = Table.GainDb(resPath);
            return gain > 0 && GodotAudio.GetBusIndex(VoiceBus) < 0 ? 0f : gain;
        }

        /// <summary>Assigns one recording, its voice route, and measured gain added to the caller's base dB.</summary>
        public static void Configure(GodotAudioStreamPlayerBase player, string resPath, float baseVolumeDb = 0f)
        {
            player.Stream = GodotAudioStream.Load(resPath);
            player.Bus = Bus;
            player.VolumeDb = baseVolumeDb + GainDb(resPath);
        }
    }
}
