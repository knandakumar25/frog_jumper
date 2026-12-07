using System;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Shared base for the six later-campaign 3-phase bosses (Missions 7–12):
    /// handles <see cref="GodotCharacterBody2D"/> setup, phase-floor clamping with
    /// <see cref="PhaseAcceptance"/> defender gating, hover patrol, and defeat signaling.
    /// </summary>
    public abstract class CampaignBossBase : MonoBehaviour, IDamageable
    {
        public event Action<float, float, int>? BossHealthChanged;
        public event Action? BossDefeated;

        public float MaxHealth = 480.0f;
        public float PatrolDistance = 480.0f;
        public float BaseSpeed = 150.0f;
        public int PointValue = 175;

        public float CurrentHealth { get; private set; }
        public int CurrentPhase { get; private set; } = 1;
        public bool IsDying { get; private set; }
        public CyberShogun? Target { get; set; }
        public Func<int, bool>? PhaseAcceptance { get; set; }
        public bool PhaseBlocked { get; private set; }

        /// <summary>Sets the boss's world position and patrol origin in Godot pixels.</summary>
        public void SetSpawnPosition(Vector2 pos)
        {
            _originPosition = pos;
            if (Body != null) Body.Position = pos;
        }

        protected GodotCharacterBody2D? Body;
        private Vector2 _originPosition;
        private float _hoverTimer;
        private float _attackCooldown;

        protected virtual string MissionSlug => "stratos_docks";
        protected virtual float HoverFrequency => 0.8f;
        protected virtual (float P1, float P2) PhaseThresholds => (0.70f, 0.35f);
        protected virtual float AttackInterval => CurrentPhase == 3 ? 1.2f : CurrentPhase == 2 ? 1.7f : 2.3f;

        private float PhaseFloor => CurrentPhase switch
        {
            1 => MaxHealth * PhaseThresholds.P1,
            2 => MaxHealth * PhaseThresholds.P2,
            _ => 0f
        };

        protected virtual void Awake()
        {
            Body = GetComponent<GodotCharacterBody2D>() ?? gameObject.AddComponent<GodotCharacterBody2D>();
            Body.Body.CollisionLayer = 2u;
            Body.Body.CollisionMask = 1u;

            var colGo = transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            colGo.transform.SetParent(transform, false);
            var col = colGo.GetComponent<GodotCollisionShape2D>() ?? colGo.AddComponent<GodotCollisionShape2D>();
            col.Kind = GodotShapeKind.Rectangle;
            col.Size = new Vector2(80f, 100f);
            Body.RebuildShapes();

            _originPosition = Body.Position;
            CurrentHealth = MaxHealth;
            BossHealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentPhase);
        }

        /// <summary>Drives this object in play at Godot's 60 Hz rate. Nothing else calls <c>StepPhysics</c> outside tests.</summary>
        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        /// <summary>Advances phase gate checks, hover patrol, and attack cadence.</summary>
        public void StepPhysics(float dt)
        {
            if (IsDying || Body == null) return;
            if (CurrentHealth <= PhaseFloor) TakeDamage(0f);

            _hoverTimer += dt;
            _attackCooldown += dt;

            float targetX = _originPosition.x + Mathf.Sin(_hoverTimer * HoverFrequency) * PatrolDistance;
            float hoverY = _originPosition.y + Mathf.Sin(_hoverTimer * 2.2f) * 20f;
            Body.Velocity = new Vector2((targetX - Body.Position.x) * 2.0f, (hoverY - Body.Position.y) * 2.5f);
            Body.MoveAndSlide();

            if (_attackCooldown >= AttackInterval)
            {
                _attackCooldown = 0f;
                Vector2 targetPos = Target?.GetComponent<GodotCharacterBody2D>()?.Position
                    ?? _originPosition + Vector2.left * 200f;
                Vector2 diff = targetPos - Body.Position;
                Vector2 dir = diff.sqrMagnitude > 0f ? diff.normalized : Vector2.left;
                FirePattern(dir);
            }
        }

        /// <inheritdoc />
        public void TakeDamage(float amount)
        {
            if (IsDying) return;
            float boundary = PhaseFloor;
            float next = Mathf.Max(boundary, CurrentHealth - Mathf.Max(0f, amount));
            if (next <= boundary && CurrentPhase < 3)
            {
                bool allowed = PhaseAcceptance == null || PhaseAcceptance(CurrentPhase);
                PhaseBlocked = !allowed;
                if (allowed)
                {
                    CurrentPhase++;
                    PhaseBlocked = false;
                }
            }
            CurrentHealth = next;
            BossHealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentPhase);
            if (CurrentHealth <= 0f)
            {
                IsDying = true;
                BossDefeated?.Invoke();
                Destroy(gameObject);
            }
        }

        /// <summary>Spawns the boss's phase-specific projectile pattern.</summary>
        protected abstract void FirePattern(Vector2 toPlayer);

        protected T SpawnProjectile<T>(Vector2 direction, float speed, float damage) where T : SweptCampaignProjectile
        {
            var go = new GameObject(typeof(T).Name);
            go.transform.SetParent(transform.parent, false);
            var proj = go.AddComponent<T>();
            proj.OwningBoss = this;
            proj.Direction = direction;
            proj.Speed = speed;
            proj.Damage = damage;
            proj.SetInitialPosition((Body?.Position ?? Vector2.zero) + direction * 40f);
            return proj;
        }
    }
}
