#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>90-second Mission 3 epilogue ("Neon Rust Aftermath").</summary>
    public sealed class NeonRustAftermath : CutsceneOverlayBase
    {
        public const double Duration = 90.0;

        public override string SpeechPath { get; set; } = "res://assets/cutscenes/neon_rust_aftermath/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/neon_rust_aftermath/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;

        private static readonly double[] Starts = { 0, 9, 18, 27, 36, 45, 54, 64, 74, 82, 88 };
        private static readonly string[] Lines =
        {
            "AXIOM-7: Three shipments secured. Both uplinks are down. Regional patrols have lost their shared targeting feed.",
            "AURA: Listen. No coordinates. No orders. Just a little room between the noise. I can work with that.",
            "MIRAGE: Enjoy it while it lasts. Their eyes are down, not their weapons. I’ve marked a way out.",
            "OCEANUS: Send the recovered power back toward the neighborhoods. They’ve been keeping people cold to keep these fences burning.",
            "TITAN: Put those crates on the service line. We hauled enough weight for their machines. Let it carry something useful.",
            "KAITO: They’ll come looking for this depot. Make sure the supplies leave before we do.",
            "AURA: A short signal. No names, no coordinates. Just this: the checkpoint is open, and you are not alone.",
            "MIRAGE: The route reaches the Border Fortress. I can get us to its approaches. Getting through that wall is another matter.",
            "AXIOM-7: The fortress runs on its own power. Its guns will still be waiting.",
            "KAITO: Then we go together. This city has waited long enough.",
            ""
        };

        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<NeonRustAftermathStage>();
        protected override void ApplyTimeline(double seconds) => SetSubtitleFromSchedule(seconds, Starts, Lines);
    }
}
