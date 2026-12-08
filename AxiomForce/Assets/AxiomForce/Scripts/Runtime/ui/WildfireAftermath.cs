#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>75-second Mission 2 epilogue ("Wildfire Aftermath").</summary>
    public sealed class WildfireAftermath : CutsceneOverlayBase
    {
        public const double Duration = 75.0;

        public override string SpeechPath { get; set; } = "app://assets/cutscenes/wildfire_aftermath/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/wildfire_aftermath/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;

        private static readonly double[] Starts = { 0, 8, 17, 26, 34, 43, 54, 64, 72 };
        private static readonly string[] Lines =
        {
            "AXIOM-7: Battery silent. All three shelter groups are clear. The evacuation corridor is secure.",
            "OCEANUS: They drew a line through these families. Look at them now. No scanners. No walls. Just each other.",
            "TITAN: Easy, little ones. There’s room for everyone. Take your time. Nobody’s closing this road behind you.",
            "KAITO: We opened one checkpoint. How many more are still waiting for us?",
            "OCEANUS: Then we make this more than an escape. Keep the corridor open. Let them choose where they go.",
            "AXIOM-7: Recovered shipment manifest decoded. The siege battery drew power through a regional transit depot. Its communication towers coordinate the patrol network.",
            "TITAN: They used those rails to bring the cages here. Let’s make sure the next train carries something better.",
            "KAITO: Oceanus, Titan—you’re with me. We follow the rails. Then we take their eyes off this city.",
            "NEXT: NEON RUST AND DATA DUST"
        };

        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<WildfireAftermathStage>();
        protected override void ApplyTimeline(double seconds) => SetSubtitleFromSchedule(seconds, Starts, Lines);
    }
}
