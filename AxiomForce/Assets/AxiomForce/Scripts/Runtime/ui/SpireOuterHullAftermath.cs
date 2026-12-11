#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 9 epilogue, played between extraction and the results.</summary>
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
