#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class FoundryForgeIntro : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "app://assets/cutscenes/foundry_forge_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/foundry_forge_intro/";
        public override double TimelineDuration => Duration;
        protected override string NextScenePath => LevelCatalog.ScenePath(7);
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<FoundryForgeStage>();
    }

    public sealed class FoundryForgeAftermath : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "app://assets/cutscenes/foundry_forge_aftermath/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/foundry_forge_aftermath/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<FoundryForgeAftermathStage>();
    }
}
