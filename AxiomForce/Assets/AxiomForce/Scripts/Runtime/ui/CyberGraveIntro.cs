#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class CyberGraveIntro : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 120.0;
        public override string SpeechPath { get; set; } = "app://assets/cutscenes/cyber_grave_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/cyber_grave_intro/";
        public override double TimelineDuration => Duration;
        protected override string NextScenePath => LevelCatalog.ScenePath(6);
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<CyberGraveStage>();
    }
}
