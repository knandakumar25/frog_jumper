#nullable enable
namespace AxiomForce
{
    public sealed class StratosDocksStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/stratos_docks_intro/";
        protected override string Family => "stratos_docks";
        protected override float TimelineLength => 90f;
    }

    public sealed class StratosDocksAftermathStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/stratos_docks_aftermath/";
        protected override string Family => "stratos_docks";
        protected override float TimelineLength => 90f;
        protected override bool IsAftermath => true;
    }
}
