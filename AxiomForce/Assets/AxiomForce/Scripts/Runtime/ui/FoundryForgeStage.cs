#nullable enable
namespace AxiomForce
{
    public sealed class FoundryForgeStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/foundry_forge_intro/";
        protected override string Family => "foundry_forge";
        protected override float TimelineLength => 90f;
    }

    public sealed class FoundryForgeAftermathStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/foundry_forge_aftermath/";
        protected override string Family => "foundry_forge";
        protected override float TimelineLength => 90f;
        protected override bool IsAftermath => true;
    }
}
