#nullable enable
namespace AxiomForce
{
    public sealed class JudgmentDayStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/judgment_day_intro/";
        protected override string Family => "judgment_day";
        protected override float TimelineLength => 90f;
        protected override bool DrawBaseLayer => false;
    }

    public sealed class JudgmentDayAftermathStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/judgment_day_aftermath/";
        protected override string Family => "judgment_day";
        protected override float TimelineLength => 90f;
        protected override bool IsAftermath => true;
        protected override bool DrawBaseLayer => false;
    }
}
