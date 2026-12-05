#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>40-second Mission 1 epilogue ("Tokyo Remembers").</summary>
    public sealed class TokyoRemembers : CutsceneOverlayBase
    {
        public const double Duration = 40.0;

        public override string SpeechPath { get; set; } = "res://assets/cutscenes/tokyo/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/tokyo/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;

        private static readonly double[] Starts = { 0, 8, 15, 23, 29, 37 };
        private static readonly string[] Lines =
        {
            "AXIOM-7: Extraction confirmed. The demolition beacon is offline. The Data-Blade is secure.",
            "KAITO: They wanted every voice in this place erased. We carried them out.",
            "AXIOM-7: The archive survived. What you recovered cannot restore these walls, but their history will endure.",
            "KAITO: The dojo falls, but the resistance rises. Tokyo remembers.",
            "AXIOM-7: Enforcer traffic points toward Containment Zone Four. Rest while you can. The Concrete Wildfire is next.",
            "KAITO: Then we keep moving."
        };

        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<TokyoStage>();
        protected override void ApplyTimeline(double seconds) => SetSubtitleFromSchedule(seconds, Starts, Lines);
    }
}
