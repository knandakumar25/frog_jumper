#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>75-second Mission 3 arrival presentation ("Neon Rust and Data Dust").</summary>
    public sealed class NeonRustIntro : CutsceneOverlayBase
    {
        public const double Duration = 75.0;

        public override string SpeechPath { get; set; } = "res://assets/cutscenes/neon_rust_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/neon_rust_intro/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;

        private static readonly double[] Starts = { 0, 9, 18, 27, 36, 45, 55, 64, 72 };
        private static readonly string[] Lines =
        {
            "AXIOM-7: Regional transit depot. The checkpoint manifest matches these shipments. Every outgoing convoy feeds the occupation.",
            "KAITO: We followed their supply line. Now we find where it thinks for them.",
            "OCEANUS: Their lights reach every doorway. Stay beneath the rail deck. I’ll keep the runoff from giving us away.",
            "TITAN: Steel remembers every footstep. Keep close. I’ll take the weight where the old supports are failing.",
            "AXIOM-7: The communication tower assigns patrol routes across this district. Reach its relay and sever the network.",
            "OCEANUS: Those crates carry the same markings as the siege battery. This is how they keep every checkpoint supplied.",
            "TITAN: We break the road they built for their machines. The people down there get a way through.",
            "KAITO: One tower. One blind spot. Get me to the relay. We move together.",
            ""
        };

        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<NeonRustStage>();
        protected override void ApplyTimeline(double seconds) => SetSubtitleFromSchedule(seconds, Starts, Lines);
    }
}
