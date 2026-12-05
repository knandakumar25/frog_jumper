#nullable enable
namespace AxiomForce
{
    public sealed class ApexBastionStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/apex_bastion_intro/";
        protected override string Family => "apex_bastion";
        protected override float TimelineLength => 90f;
    }

    public sealed class ApexBastionAftermathStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/apex_bastion_aftermath/";
        protected override string Family => "apex_bastion";
        protected override float TimelineLength => 90f;
        protected override bool IsAftermath => true;
    }
}
