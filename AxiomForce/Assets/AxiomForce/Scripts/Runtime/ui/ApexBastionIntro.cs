#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class ApexBastionIntro : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "app://assets/cutscenes/apex_bastion_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/apex_bastion_intro/";
        public override double TimelineDuration => Duration;
        protected override string NextScenePath => LevelCatalog.ScenePath(11);
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<ApexBastionStage>();
    }

    public sealed class ApexBastionAftermath : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "app://assets/cutscenes/apex_bastion_aftermath/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/apex_bastion_aftermath/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<ApexBastionAftermathStage>();
    }
}
