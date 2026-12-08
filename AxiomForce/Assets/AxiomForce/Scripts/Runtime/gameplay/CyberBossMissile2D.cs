using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Owned, bounded, swept boss missile matching the original's <c>CyberBossMissile2D.cs</c>:
    /// <see cref="Reflect"/> redirects the projectile back to <see cref="OwningBoss"/> for 35 damage.
    /// </summary>
    public sealed class CyberBossMissile2D : MonoBehaviour, ICampaignProjectile
    {
        public float Speed = 420f;
        public float Damage = 18f;
        public float Lifetime = 4f;
        public Vector2 Direction = Vector2.left;
        public CyberBossMech2D? OwningBoss;

        /// <summary>True once parried by the player.</summary>
        public bool Reflected { get; private set; }

        private Vector2 _position;
        private float _age;
        private bool _cancelled;
        private CyberShogun? _reflector;
        private AxCanvasItem? _visual;

        private void Awake()
        {
            _visual = GetComponent<AxCanvasItem>();
        }

        /// <summary>Sets the initial world position in game pixels.</summary>
        public void SetInitialPosition(Vector2 pixelPos)
        {
            _position = pixelPos;
            transform.localPosition = PixelSpace.ToUnity(_position);
            transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(Direction.y, Direction.x) * Mathf.Rad2Deg);
        }

        /// <summary>Current the original-pixel position.</summary>
        public Vector2 Position => _position;

        /// <inheritdoc />
        public void Reflect()
        {
            if (_cancelled || OwningBoss == null || OwningBoss.IsDying)
            {
                Cancel();
                return;
            }
            Reflected = true;
            var bossBody = OwningBoss.GetComponent<AxCharacterBody2D>();
            if (bossBody != null)
            {
                Vector2 offset = bossBody.Position - _position;
                Direction = offset.sqrMagnitude > 0f ? offset.normalized : -Direction;
            }
            transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(Direction.y, Direction.x) * Mathf.Rad2Deg);
            if (_visual != null) _visual.Modulate = new Color(0.467f, 0.937f, 1f, 1f);
        }

        /// <summary>Cancels and destroys the projectile immediately.</summary>
        public void Cancel()
        {
            if (_cancelled) return;
            _cancelled = true;
            Destroy(gameObject);
        }

        /// <summary>Drives this object in play at the original's 60 Hz rate. Nothing else calls <c>StepPhysics</c> outside tests.</summary>
        private void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        /// <summary>Advances swept ray collision by one fixed physics step.</summary>
        public void StepPhysics(float dt)
        {
            if (_cancelled) return;
            _age += dt;
            if (_age >= Lifetime || OwningBoss == null || OwningBoss.IsDying ||
                OwningBoss.FortressController?.GameplaySuspended == true || Direction.sqrMagnitude <= 0f)
            {
                Cancel();
                return;
            }

            if (Reflected)
            {
                var bossBody = OwningBoss.GetComponent<AxCharacterBody2D>();
                if (bossBody != null)
                {
                    Vector2 offset = bossBody.Position - _position;
                    if (offset.sqrMagnitude > 0f) Direction = offset.normalized;
                }
            }

            Vector2 end = _position + Direction * Speed * dt;
            AxCollisionNode2D[]? exclude = null;
            if (Reflected && _reflector != null && _reflector.GetComponent<AxCharacterBody2D>() is { } refBody)
                exclude = new AxCollisionNode2D[] { refBody };

            var hit = AxPhysicsWorld.IntersectRay(_position, end, Reflected ? 5u : 1u,
                collideWithBodies: true, collideWithAreas: false, hitFromInside: true, exclude: exclude);

            if (hit.HasValue)
            {
                var collider = hit.Value.Collider;
                if (collider != null && collider.GetComponent<CyberShogun>() is { } player && !Reflected)
                {
                    _reflector = player;
                    bool parrying = player.IsParrying && !player.IsBulwarked;
                    SetInitialPosition(end);
                    player.TakeDamageFrom(Damage, Direction * 260f + new Vector2(0f, -80f), this);
                    if (parrying && Reflected) return;
                }
                else if (Reflected && collider != null && collider.GetComponent<CyberBossMech2D>() == OwningBoss)
                {
                    OwningBoss.TakeReflectedDamage(35f);
                }
                Cancel();
                return;
            }

            SetInitialPosition(end);
        }
    }
}
