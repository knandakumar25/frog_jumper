#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class SpireOuterHullIntro : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "app://assets/cutscenes/spire_outer_hull_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/spire_outer_hull_intro/";
        public override double TimelineDuration => Duration;
        protected override string NextScenePath => LevelCatalog.ScenePath(9);
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<SpireOuterHullStage>();
    }

    public sealed class SpireOuterHullAftermath : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "app://assets/cutscenes/spire_outer_hull_aftermath/dialogue.ogg";
        public override string ArtPath { get; set; } = "app://assets/cutscenes/spire_outer_hull_aftermath/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<SpireOuterHullAftermathStage>();
    }
}
