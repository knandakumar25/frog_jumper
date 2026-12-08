#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>120-second Mission 4 arrival presentation ("Shattered Aegis").</summary>
    public sealed class ShatteredAegisIntro : CutsceneOverlayBase
    {
        public const double Duration = 120.0;

        public override string SpeechPath { get; set; } = "app://assets/cutscenes/shattered_aegis_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/shattered_aegis_intro/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;

        private static readonly double[] Starts = { 0, 10, 20, 29, 39, 49, 59, 69, 79, 89, 99, 109, 117 };
        private static readonly string[] Lines =
        {
            "AXIOM-7: Border Defense Fortress. Independent power. Local targeting. The depot blackout bought us this approach, but it did not silence these guns.",
            "MIRAGE: No patrol feed to follow now. Just sightlines and bad intentions. There’s a service road beneath the western gun deck.",
            "TITAN: Look where those guns are pointed. Inward. They built a wall around people and called it protection.",
            "OCEANUS: There are homes beyond that concrete. Keep the fighting on this side. We’re opening a crossing, not giving them another fire.",
            "AURA: One signal ahead. Close, steady. Someone is holding their ground under all that interference. Let me bring them through.",
            "SURYA: This is Surya Prime. Stay below the gun deck. I can shelter the gate road, but you’ll have to reach me.",
            "KAITO: We came from the depot. Five of us. Hold your position, Surya. We’ll get to you together.",
            "VOSS: Border Commander Voss. This crossing is closed. Return to your assigned district. You will not receive another warning.",
            "SURYA: Five years of warnings. Five years of people waiting on opposite sides of that wall. I have heard enough.",
            "AXIOM-7: Fortress vents are superheated. A laser curtain guards the inner approach. Reach Surya first. Then advance toward the command arena.",
            "MIRAGE: I’ll find the gaps between their searchlights. When we reach that laser curtain, follow my lead. One problem at a time.",
            "KAITO: No one crosses alone. Surya, keep that light burning. Squad—move.",
            ""
        };

        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<ShatteredAegisStage>();
        protected override void ApplyTimeline(double seconds) => SetSubtitleFromSchedule(seconds, Starts, Lines);
    }
}
