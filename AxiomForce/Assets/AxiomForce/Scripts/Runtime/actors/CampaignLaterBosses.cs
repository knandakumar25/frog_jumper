using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 8 boss: Aero-Centurion (Stratos Docks).</summary>
    public sealed class AeroCenturionBoss2D : CampaignBossBase
    {
        protected override string MissionSlug => "stratos_docks";
        protected override void Awake() { MaxHealth = 480f; PatrolDistance = 480f; BaseSpeed = 150f; PointValue = 175; base.Awake(); }
        protected override void FirePattern(Vector2 toPlayer) => SpawnProjectile<AeroMissile2D>(toPlayer, 480f, 22f);
    }

    /// <summary>Mission 11 boss: Bastion Praetor (Apex Bastion).</summary>
    public sealed class BastionPraetorBoss2D : CampaignBossBase
    {
        protected override string MissionSlug => "apex_bastion";
        protected override float HoverFrequency => 0.75f;
        protected override void Awake() { MaxHealth = 620f; PatrolDistance = 580f; BaseSpeed = 190f; PointValue = 300; base.Awake(); }
        protected override void FirePattern(Vector2 toPlayer) => SpawnProjectile<PraetorPlasmaBolt2D>(toPlayer, 560f, 30f);
    }

    /// <summary>Mission 7 boss: Ignis Colossus (Foundry Forge).</summary>
    public sealed class IgnisColossusBoss2D : CampaignBossBase
    {
        protected override string MissionSlug => "foundry_forge";
        protected override float HoverFrequency => 0.7f;
        protected override void Awake() { MaxHealth = 450f; PatrolDistance = 480f; BaseSpeed = 140f; PointValue = 150; base.Awake(); }
        protected override void FirePattern(Vector2 toPlayer) =>
            SpawnProjectile<FoundrySlagBall2D>(toPlayer, CurrentPhase == 3 ? 540f : 460f, CurrentPhase == 3 ? 26f : 20f);
    }

    /// <summary>Mission 10 boss: Nexus Overseer (Cyber Nexus).</summary>
    public sealed class NexusOverseerBoss2D : CampaignBossBase
    {
        protected override string MissionSlug => "cyber_nexus";
        protected override (float P1, float P2) PhaseThresholds => (0.66f, 0.33f);
        protected override void Awake() { MaxHealth = 560f; PatrolDistance = 560f; BaseSpeed = 180f; PointValue = 250; base.Awake(); }
        protected override void FirePattern(Vector2 toPlayer) => SpawnProjectile<NexusPulseBolt2D>(toPlayer, 540f, 28f);
    }

    /// <summary>Mission 9 boss: Spire Sentinel (Spire Outer Hull).</summary>
    public sealed class SpireSentinelBoss2D : CampaignBossBase
    {
        protected override string MissionSlug => "spire_outer_hull";
        protected override void Awake() { MaxHealth = 520f; PatrolDistance = 520f; BaseSpeed = 170f; PointValue = 200; base.Awake(); }
        protected override void FirePattern(Vector2 toPlayer) =>
            SpawnProjectile<SpirePlasmaBolt2D>(toPlayer, CurrentPhase == 3 ? 580f : CurrentPhase == 2 ? 520f : 460f, CurrentPhase == 3 ? 30f : 25f);
    }

    /// <summary>Mission 12 boss: Void Commander (Judgment Day).</summary>
    public sealed class VoidCommanderBoss2D : CampaignBossBase
    {
        protected override string MissionSlug => "judgment_day";
        protected override float HoverFrequency => 0.85f;
        protected override void Awake() { MaxHealth = 750f; PatrolDistance = 640f; BaseSpeed = 220f; PointValue = 500; base.Awake(); }
        protected override void FirePattern(Vector2 toPlayer) => SpawnProjectile<VoidPlasmaSlash2D>(toPlayer, 580f, 32f);
    }
}
