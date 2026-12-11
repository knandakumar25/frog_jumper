#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class StratosDocksIntro : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "app://assets/cutscenes/stratos_docks_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/stratos_docks_intro/";
        public override double TimelineDuration => Duration;
        protected override float AtmosphereVolumeDb => -16f;
        protected override string NextScenePath => LevelCatalog.ScenePath(8);
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<StratosDocksStage>();
    }
}
