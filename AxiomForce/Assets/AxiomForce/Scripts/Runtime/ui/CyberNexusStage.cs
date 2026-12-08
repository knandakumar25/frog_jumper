#nullable enable
namespace AxiomForce
{
    public sealed class CyberNexusStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/cyber_nexus_intro/";
        protected override string Family => "cyber_nexus";
        protected override float TimelineLength => 90f;
    }

    public sealed class CyberNexusAftermathStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/cyber_nexus_aftermath/";
        protected override string Family => "cyber_nexus";
        protected override float TimelineLength => 90f;
        protected override bool IsAftermath => true;
    }
}
