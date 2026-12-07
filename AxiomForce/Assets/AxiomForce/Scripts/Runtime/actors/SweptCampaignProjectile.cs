using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Shared swept-ray projectile base for the six later-campaign boss projectiles:
    /// implements <see cref="ICampaignProjectile"/> parry reflection and <see cref="IDamageable"/>.
    /// </summary>
    public abstract class SweptCampaignProjectile : MonoBehaviour, ICampaignProjectile, IDamageable
    {
        public float Speed = 480f;
        public float Damage = 22f;
        public float Lifetime = 4.5f;
        public Vector2 Direction = Vector2.left;
        public CampaignBossBase? OwningBoss;

        public bool Reflected { get; private set; }

        protected virtual float ReflectedSpeed => Speed;
        protected virtual float ReflectedDamage => Damage * 1.5f;

        private Vector2 _position;
        private float _age;
        private bool _cancelled;
        private CyberShogun? _reflector;

        /// <summary>Sets the initial world position in Godot pixels.</summary>
        public void SetInitialPosition(Vector2 godotPos)
        {
            _position = godotPos;
            transform.localPosition = GodotSpace.ToUnity(_position);
            transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(Direction.y, Direction.x) * Mathf.Rad2Deg);
        }

        public Vector2 Position => _position;

        /// <inheritdoc />
        public void TakeDamage(float amount) => Reflect();

        /// <inheritdoc />
        public void Reflect()
        {
            if (_cancelled || OwningBoss == null || OwningBoss.IsDying)
            {
                Cancel();
                return;
            }
            Reflected = true;
            _age = 0f;
            Speed = ReflectedSpeed;
            var bossBody = OwningBoss.GetComponent<GodotCharacterBody2D>();
            if (bossBody != null)
            {
                Vector2 offset = bossBody.Position - _position;
                Direction = offset.sqrMagnitude > 0f ? offset.normalized : -Direction;
            }
            transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(Direction.y, Direction.x) * Mathf.Rad2Deg);
        }

        /// <summary>Cancels and destroys the projectile.</summary>
        public void Cancel()
        {
            if (_cancelled) return;
            _cancelled = true;
            Destroy(gameObject);
        }

        /// <summary>Drives this object in play at Godot's 60 Hz rate. Nothing else calls <c>StepPhysics</c> outside tests.</summary>
        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        /// <summary>Advances swept ray collision by one fixed physics step.</summary>
        public void StepPhysics(float dt)
        {
            if (_cancelled) return;
            _age += dt;
            if (_age >= Lifetime || OwningBoss == null || OwningBoss.IsDying || Direction.sqrMagnitude <= 0f)
            {
                Cancel();
                return;
            }

            if (Reflected)
            {
                var bossBody = OwningBoss.GetComponent<GodotCharacterBody2D>();
                if (bossBody != null)
                {
                    Vector2 offset = bossBody.Position - _position;
                    if (offset.sqrMagnitude > 0f) Direction = offset.normalized;
                }
            }

            Vector2 end = _position + Direction * Speed * dt;
            GodotCollisionNode2D[]? exclude = null;
            if (Reflected && _reflector?.GetComponent<GodotCharacterBody2D>() is { } refBody)
                exclude = new GodotCollisionNode2D[] { refBody };

            var hit = GodotPhysicsWorld.IntersectRay(_position, end, Reflected ? 3u : 1u,
                collideWithBodies: true, collideWithAreas: false, hitFromInside: true, exclude: exclude);

            if (hit.HasValue)
            {
                var collider = hit.Value.Collider;
                if (collider != null && collider.GetComponent<CyberShogun>() is { } player && !Reflected)
                {
                    _reflector = player;
                    bool parrying = player.IsParrying && !player.IsBulwarked;
                    SetInitialPosition(end);
                    player.TakeDamageFrom(Damage, Direction * 160f, this);
                    if (parrying && Reflected) return;
                }
                else if (Reflected && collider != null && collider.GetComponent<CampaignBossBase>() == OwningBoss)
                {
                    OwningBoss.TakeDamage(ReflectedDamage);
                }
                Cancel();
                return;
            }

            SetInitialPosition(end);
        }
    }
}
