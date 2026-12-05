#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class CyberNexusIntro : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "res://assets/cutscenes/cyber_nexus_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/cyber_nexus_intro/";
        public override double TimelineDuration => Duration;
        protected override string NextScenePath => LevelCatalog.ScenePath(10);
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<CyberNexusStage>();
    }

    public sealed class CyberNexusAftermath : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "res://assets/cutscenes/cyber_nexus_aftermath/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/cyber_nexus_aftermath/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<CyberNexusAftermathStage>();
    }
}
