#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class CyberGraveIntro : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 120.0;
        public override string SpeechPath { get; set; } = "res://assets/cutscenes/cyber_grave_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/cyber_grave_intro/";
        public override double TimelineDuration => Duration;
        protected override string NextScenePath => LevelCatalog.ScenePath(6);
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<CyberGraveStage>();
    }

    public sealed class CyberGraveAftermath : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "res://assets/cutscenes/cyber_grave_aftermath/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/cyber_grave_aftermath/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<CyberGraveAftermathStage>();
    }
}
