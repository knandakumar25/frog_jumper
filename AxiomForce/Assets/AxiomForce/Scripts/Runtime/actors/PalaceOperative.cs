using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Player controller for code-built missions: <see cref="CyberShogun"/> combat and gravity scaled to 1.35x
    /// with a 40x94 body collision shape and an 86x86 attack area on collision mask 2.
    /// </summary>
    public sealed class PalaceOperative : CyberShogun
    {
        /// <inheritdoc />
        protected override void Awake()
        {
            base.Awake();
            ExternalRespawn = true;
            if (Body != null) Body.Scale = new Vector2(1.35f, 1.35f);

            var bodyShape = transform.Find("CollisionShape2D")?.GetComponent<GodotCollisionShape2D>();
            if (bodyShape != null)
            {
                bodyShape.Kind = GodotShapeKind.Rectangle;
                bodyShape.Size = new Vector2(40f, 94f);
                bodyShape.Position = new Vector2(0f, -13f);
            }
            Body?.RebuildShapes();

            var attackTransform = transform.Find("AttackArea");
            if (attackTransform != null)
            {
                if (attackTransform.TryGetComponent<GodotArea2D>(out var area))
                    area.Body.CollisionMask = 2u;
                var attackShape = attackTransform.Find("CollisionShape2D")?.GetComponent<GodotCollisionShape2D>();
                if (attackShape != null)
                {
                    attackShape.Kind = GodotShapeKind.Rectangle;
                    attackShape.Size = new Vector2(86f, 86f);
                }
            }

            var aura = transform.Find("OperativeAuraLight")?.GetComponent<GodotLight2D>();
            if (aura != null) aura.Enabled = false;

            if (JumpSound != null) JumpSound.VolumeDb = -18f;
        }
    }
}
