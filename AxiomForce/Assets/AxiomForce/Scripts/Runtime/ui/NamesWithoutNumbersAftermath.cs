#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>90-second Mission 5 epilogue ("Names Without Numbers Aftermath").</summary>
    public sealed class NamesWithoutNumbersAftermath : CutsceneOverlayBase
    {
        public const double Duration = 90.0;

        public override string SpeechPath { get; set; } = "app://assets/cutscenes/names_without_numbers/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/names_without_numbers/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;

        private static readonly double[] Starts = { 0, 12, 22, 31, 40, 49, 58, 68, 82 };
        private static readonly string[] Lines =
        {
            "CIVILIAN AMARA: My name is Amara. Look at the terminal... it's not red anymore. It knows who I am.",
            "CIVILIANS: I'm Elias. My family is on the manifest. We're on the board!",
            "MIRAGE: Biometric carrier wave is completely flatlined. Not a single camera knows how to track them now.",
            "AURA: The frequency in the air changed. The static in their comms... it isn't fear anymore. It's a chorus.",
            "OCEANUS: Transit gates are opening. Water filtration and ration vaults unlocked. They're finally treated as people, not contraband.",
            "TITAN: The occupation spent five years building those locks. Took us five minutes to tear the teeth out of them.",
            "SURYA // COMMS: Kaito, you did it! The outer barrier just dropped. The entire queue is crossing over. Nobody is being turned away!",
            "KAITO: Let them come. The people have their names back. Now, we take the rest of the city. Squad—fall in.",
            ""
        };

        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<NamesWithoutNumbersAftermathStage>();
        protected override void ApplyTimeline(double seconds) => SetSubtitleFromSchedule(seconds, Starts, Lines);
    }
}
