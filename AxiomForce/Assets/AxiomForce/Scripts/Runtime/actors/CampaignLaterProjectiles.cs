namespace AxiomForce
{
    /// <summary>Aero-Centurion plasma missile (Mission 8).</summary>
    public sealed class AeroMissile2D : SweptCampaignProjectile { }

    /// <summary>Bastion Praetor plasma bolt (Mission 11).</summary>
    public sealed class PraetorPlasmaBolt2D : SweptCampaignProjectile
    {
        protected override float ReflectedSpeed => 750f;
    }

    /// <summary>Ignis Colossus foundry slag ball (Mission 7).</summary>
    public sealed class FoundrySlagBall2D : SweptCampaignProjectile
    {
        protected override float ReflectedDamage => 40f;
    }

    /// <summary>Nexus Overseer pulse bolt (Mission 10).</summary>
    public sealed class NexusPulseBolt2D : SweptCampaignProjectile
    {
        protected override float ReflectedSpeed => 680f;
    }

    /// <summary>Spire Sentinel plasma bolt (Mission 9).</summary>
    public sealed class SpirePlasmaBolt2D : SweptCampaignProjectile
    {
        protected override float ReflectedSpeed => 650f;
    }

    /// <summary>Void Commander plasma slash (Mission 12).</summary>
    public sealed class VoidPlasmaSlash2D : SweptCampaignProjectile
    {
        protected override float ReflectedSpeed => 800f;
        protected override float ReflectedDamage => 55f;
    }
}
