#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>60-second Mission 2 arrival presentation ("Concrete Wildfire").</summary>
    public sealed class ConcreteWildfireIntro : CutsceneOverlayBase
    {
        public const double Duration = 60.0;

        public override string SpeechPath { get; set; } = "res://assets/cutscenes/wildfire/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/wildfire/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;

        private static readonly double[] Starts = { 0, 10, 20, 30, 40, 50, 57.5 };
        private static readonly string[] Lines =
        {
            "AXIOM-7: Containment Zone Four. The checkpoints are sealed. Families are trapped between the fires and the membrane.",
            "KAITO: At the dojo, they tried to erase the past. Here, they are deciding who gets a future.",
            "AXIOM-7: Siege Units deploying heavy plasma mortars. Evacuation route at risk.",
            "AXIOM-7: Three biometric spires sustain the barrier. Reach the compound and disable them. The evacuation route must stay open.",
            "KAITO: Then we give them a road out. No one gets left behind because a machine denied them passage.",
            "AXIOM-7: Follow the evacuation road. Local resistance signals are active ahead.",
            "KAITO: I'm moving."
        };

        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<WildfireStage>();
        protected override void ApplyTimeline(double seconds) => SetSubtitleFromSchedule(seconds, Starts, Lines);
    }
}
