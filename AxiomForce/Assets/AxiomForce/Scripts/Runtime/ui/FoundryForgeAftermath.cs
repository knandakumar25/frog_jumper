#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 7 epilogue, played between extraction and the results.</summary>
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
