#nullable enable
namespace AxiomForce
{
    public sealed class SpireOuterHullStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/spire_outer_hull_intro/";
        protected override string Family => "spire_outer_hull";
        protected override float TimelineLength => 90f;
    }

    public sealed class SpireOuterHullAftermathStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/spire_outer_hull_aftermath/";
        protected override string Family => "spire_outer_hull";
        protected override float TimelineLength => 90f;
        protected override bool IsAftermath => true;
    }
}
