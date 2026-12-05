#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class JudgmentDayIntro : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "res://assets/cutscenes/judgment_day_intro/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/judgment_day_intro/";
        public override double TimelineDuration => Duration;
        protected override string NextScenePath => LevelCatalog.ScenePath(12);
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<JudgmentDayStage>();
    }

    public sealed class JudgmentDayAftermath : CueDrivenCutsceneOverlayBase
    {
        public const double Duration = 90.0;
        public override string SpeechPath { get; set; } = "res://assets/cutscenes/judgment_day_aftermath/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/judgment_day_aftermath/";
        public override bool EnterMissionOnFinish { get; set; } = false;
        public override double TimelineDuration => Duration;
        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<JudgmentDayAftermathStage>();
    }
}
