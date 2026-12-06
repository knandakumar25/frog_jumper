#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Top-down 8-direction exploration controller supporting on-foot movement, bike & boat
    /// traversal states, dodge burst, melee attack, and guard.
    /// </summary>
    public sealed class ExplorationPlayer : MonoBehaviour
    {
        public const float PixelsPerMetre = 16f, GroundAngle = 0.65f;
        public const double DodgeSeconds = 0.2;
        private const float DodgeSpeed = 16f;

        public WorldDefinition City { get; set; } = WorldCatalog.Definition;
        public bool MovementEnabled { get; set; }
        public int Facing { get; private set; }
        public bool IsRidingBike { get; private set; }
        public bool IsRidingBoat { get; private set; }
        public bool InInterior { get; set; }

        public float CurrentHealth { get; private set; } = 100f;
        public float MaxHealth { get; private set; } = 100f;
        public float CurrentShield { get; private set; } = 50f;
        public float MaxShield { get; private set; } = 50f;

        public bool IsAttacking { get; private set; }
        public bool IsDefending { get; private set; }
        public double AttackCooldown { get; private set; }
        public double DodgeCooldown { get; private set; }
        public double ShieldRegenTimer { get; private set; }
        public bool IsDodging => _dodgeTimer > 0;

        public event Action? Defeated;

        private GodotCharacterBody2D? _body;
        private GodotAnimatedSprite2D? _sprite;
        private string _operative = "";
        private double _dodgeTimer;
        private Vector2 _dodgeDirection;
        private bool _defeatRaised;

        public Vector2 Position
        {
            get => _body != null ? _body.Position : Vector2.zero;
            set { if (_body != null) _body.Position = value; }
        }

        private void Awake()
        {
            _body = GetComponent<GodotCharacterBody2D>() ?? gameObject.AddComponent<GodotCharacterBody2D>();
            _body.MotionMode = AxiomForce.GodotCompat.Physics.GodotMotionMode.Floating;
            _body.CollisionLayer = 2u;
            _body.CollisionMask = 1u;

            var colGo = new GameObject("FootCollider");
            colGo.transform.SetParent(transform, false);
            var col = colGo.AddComponent<GodotCollisionShape2D>();
            col.Kind = GodotShapeKind.Circle;
            col.Radius = 5f;
            _body.RebuildShapes();

            var spriteGo = new GameObject("Sprite2D");
            spriteGo.transform.SetParent(transform, false);
            _sprite = spriteGo.AddComponent<GodotAnimatedSprite2D>();
            LoadVisuals();
        }

        public void LoadVisuals()
        {
            string active = OperativeRoster.Current.Active;
            if (_operative == active) return;
            _operative = active;
            if (_sprite != null)
                _sprite.SpriteFrames = OperativeVisuals.LoadFrames(active);
        }

        public void Step(double delta, Vector2 inputDir, bool attackPressed, bool dodgePressed, bool defendHeld, bool toggleBike, bool toggleBoat)
        {
            if (_body == null) return;
            AttackCooldown = Math.Max(0.0, AttackCooldown - delta);
            DodgeCooldown = Math.Max(0.0, DodgeCooldown - delta);
            _dodgeTimer = Math.Max(0.0, _dodgeTimer - delta);

            if (ShieldRegenTimer > 0) ShieldRegenTimer = Math.Max(0.0, ShieldRegenTimer - delta);
            else if (CurrentShield < MaxShield) CurrentShield = Math.Min(MaxShield, CurrentShield + (float)(12.0 * delta));

            if (toggleBike && !InInterior) IsRidingBike = !IsRidingBike;
            if (toggleBoat && !InInterior) IsRidingBoat = !IsRidingBoat;

            IsDefending = defendHeld && !IsDodging;
            IsAttacking = false;
            if (attackPressed && AttackCooldown <= 0.0 && !IsDodging)
            {
                AttackCooldown = 0.35;
                IsAttacking = true;
            }

            if (dodgePressed && DodgeCooldown <= 0.0 && MovementEnabled)
            {
                _dodgeTimer = DodgeSeconds;
                DodgeCooldown = 0.7;
                _dodgeDirection = inputDir.sqrMagnitude > 0.01f ? inputDir.normalized : DirectionVector(Facing);
            }

            if (!MovementEnabled)
            {
                _body.Velocity = Vector2.zero;
                return;
            }

            Vector2 vel;
            if (IsDodging)
            {
                vel = Project(_dodgeDirection.x * DodgeSpeed, _dodgeDirection.y * DodgeSpeed);
            }
            else if (inputDir.sqrMagnitude > 0.01f)
            {
                Vector2 dir = inputDir.normalized;
                Facing = FacingFromVector(dir);
                float speedMetres = IsRidingBike ? 14f : IsRidingBoat ? 12f : 6.5f;
                vel = Project(dir.x * speedMetres, dir.y * speedMetres);
            }
            else
            {
                vel = Vector2.zero;
            }

            _body.Velocity = vel;
            _body.MoveAndSlide((float)delta);
        }

        public void TakeDamage(float amount)
        {
            if (IsDodging || amount <= 0f) return;
            float dmg = IsDefending ? amount * 0.35f : amount;
            ShieldRegenTimer = 3.0;
            if (CurrentShield > 0f)
            {
                float absorbed = Math.Min(CurrentShield, dmg);
                CurrentShield -= absorbed;
                dmg -= absorbed;
            }
            if (dmg > 0f) CurrentHealth = Math.Max(0f, CurrentHealth - dmg);
            if (CurrentHealth <= 0f && !_defeatRaised)
            {
                _defeatRaised = true;
                Defeated?.Invoke();
            }
        }

        public void RestoreVitals()
        {
            CurrentHealth = MaxHealth;
            CurrentShield = MaxShield;
            _defeatRaised = false;
        }

        public static Vector2 Project(double x, double y) => new((float)x * PixelsPerMetre, (float)y * PixelsPerMetre * GroundAngle);

        private static int FacingFromVector(Vector2 v)
        {
            int octant = (int)Math.Round(Math.Atan2(-v.x, v.y) / (Math.PI / 4.0));
            return ((octant % 8) + 8) % 8;
        }

        private static Vector2 DirectionVector(int facing)
        {
            double angle = facing * (Math.PI / 4.0);
            return new Vector2(-(float)Math.Sin(angle), (float)Math.Cos(angle));
        }
    }
}
