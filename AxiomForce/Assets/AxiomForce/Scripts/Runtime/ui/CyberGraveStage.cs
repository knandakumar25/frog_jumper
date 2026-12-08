#nullable enable
using UnityEngine;

namespace AxiomForce
{
    public sealed class CyberGraveStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/cyber_grave_intro/";
        protected override string Family => "cyber_grave";
        protected override float TimelineLength => 120f;
    }

    public sealed class CyberGraveAftermathStage : CampaignCutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/cyber_grave_aftermath/";
        protected override string Family => "cyber_grave";
        protected override float TimelineLength => 90f;
        protected override bool IsAftermath => true;
    }
}
