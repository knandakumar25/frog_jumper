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
        private GodotSprite2D? _sprite;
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
            // Godot: a Sprite2D over a 4 x 8 sheet (8 facings, 4 frames each), offset up 23 pixels and drawn at 0.65.
            _sprite = spriteGo.AddComponent<GodotSprite2D>();
            _sprite.Hframes = 4;
            _sprite.Vframes = 8;
            _sprite.Offset = new Vector2(0f, -23f);
            spriteGo.transform.localScale = new Vector3(0.65f, 0.65f, 1f);
            LoadVisuals();
        }

        public void LoadVisuals()
        {
            string active = OperativeRoster.Current.Active;
            if (_operative == active) return;
            _operative = active;
            if (_sprite != null)
            {
                // Same atlas order as Godot: index of the operative in this list picks operative_N.png.
                int index = Array.IndexOf(new[] { "Cyber Shogun", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade", "Surya Prime" }, active);
                _sprite.Texture = $"res://assets/world/operative_{Math.Max(0, index)}.png";
            }
        }

        public void Step(double delta, Vector2 inputDir, bool attackPressed, bool dodgePressed, bool defendHeld, bool toggleBike, bool toggleBoat, bool run = false)
        {
            if (_body == null) return;
            AttackCooldown = Math.Max(0.0, AttackCooldown - delta);
            if (AttackCooldown <= 0.0) IsAttacking = false;
            DodgeCooldown = Math.Max(0.0, DodgeCooldown - delta);
            _dodgeTimer = Math.Max(0.0, _dodgeTimer - delta);

            if (ShieldRegenTimer > 0) ShieldRegenTimer = Math.Max(0.0, ShieldRegenTimer - delta);
            else if (CurrentShield < MaxShield) CurrentShield = Math.Min(MaxShield, CurrentShield + (float)(12.0 * delta));

            if (toggleBike && !InInterior) IsRidingBike = !IsRidingBike;
            if (toggleBoat && !InInterior) IsRidingBoat = !IsRidingBoat;

            if (defendHeld && !IsDodging && !IsRidingBike && !IsRidingBoat) IsDefending = true;
            if (attackPressed) ExecuteAttack();

            if (dodgePressed && DodgeCooldown <= 0.0 && MovementEnabled)
            {
                _dodgeTimer = DodgeSeconds;
                DodgeCooldown = 1.0;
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
                float speedMetres = IsRidingBike ? 20f : IsRidingBoat ? 14f : run ? 8f : 4f;
                vel = Project(dir.x * speedMetres, dir.y * speedMetres);
            }
            else
            {
                vel = Vector2.zero;
            }

            _body.Velocity = vel;
            _body.MoveAndSlide((float)delta);

            // Godot picks the sheet frame as facing * 4 + (standing 0, else 1 to 3 cycling with the stride).
            bool moving = inputDir.sqrMagnitude > 0.01f;
            if (moving) _stride += delta * (IsRidingBike || IsRidingBoat ? 12.0 : 7.0);
            if (_sprite != null) _sprite.Frame = Facing * 4 + (moving ? 1 + (int)_stride % 3 : 0);
        }

        /// <summary>Walk-cycle clock; advances while moving so the frame cycles (Godot <c>_stride</c>).</summary>
        private double _stride;

        /// <summary>
        /// Applies damage as Godot does: ignored while dodging or defeated, reduced by the operative's armour, halved
        /// by the guard, absorbed by the shield first, with a four-second shield-regen delay.
        /// </summary>
        public void TakeDamage(float amount)
        {
            if (IsDodging || _defeatRaised || amount <= 0f) return;
            float mitigated = amount * (1f - OperativeRegistry.GetProfile(_operative).DamageReduction);
            if (IsDefending) mitigated *= 0.5f;
            if (CurrentShield > 0f)
            {
                float absorbed = Math.Min(CurrentShield, mitigated);
                CurrentShield -= absorbed;
                mitigated -= absorbed;
            }
            CurrentHealth = Math.Max(0f, CurrentHealth - mitigated);
            ShieldRegenTimer = 4.0;
            if (CurrentHealth <= 0f)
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


        /// <summary>Toggles the electric bike at the player's current position (Godot <c>ToggleBike()</c>).</summary>
        public bool ToggleBike() => ToggleBike(new WorldPoint(0, 0));

        /// <summary>Toggles the electric bike at the given world coordinates in metres.</summary>
        public bool ToggleBikeAt(double x, double y, int layer = 0) => ToggleBike(new WorldPoint(x, y, layer));

        /// <summary>
        /// Mounts or dismounts the bike. Dismounting always works; mounting is refused inside interiors, on a boat or
        /// in water, as in Godot.
        /// </summary>
        public bool ToggleBike(WorldPoint metres)
        {
            if (IsRidingBike) { IsRidingBike = false; return true; }
            if (InInterior || IsRidingBoat || City.Water(metres)) return false;
            IsRidingBike = true;
            IsDefending = false;
            return true;
        }

        /// <summary>Toggles the utility boat at the player's current position (Godot <c>ToggleBoat()</c>).</summary>
        public bool ToggleBoat() => ToggleBoat(new WorldPoint(0, 0));

        /// <summary>Toggles the utility boat at the given world coordinates in metres.</summary>
        public bool ToggleBoatAt(double x, double y, int layer = 0) => ToggleBoat(new WorldPoint(x, y, layer));

        /// <summary>Mounts or dismounts the boat. Mounting needs water, no interior and no bike.</summary>
        public bool ToggleBoat(WorldPoint metres)
        {
            if (IsRidingBoat) { IsRidingBoat = false; return true; }
            if (InInterior || IsRidingBike || !City.Water(metres)) return false;
            IsRidingBoat = true;
            return true;
        }

        /// <summary>Starts a light attack. Refused while attacking, cooling down or riding; resets the shield-regen delay.</summary>
        public bool ExecuteAttack()
        {
            if (IsAttacking || AttackCooldown > 0 || IsRidingBike || IsRidingBoat) return false;
            IsAttacking = true;
            AttackCooldown = 0.45;
            ShieldRegenTimer = 3.0;
            return true;
        }

        /// <summary>Raises or lowers the guard; refused (and lowered) while riding.</summary>
        public bool ExecuteDefend(bool active)
        {
            if (IsRidingBike || IsRidingBoat) { IsDefending = false; return false; }
            IsDefending = active;
            return true;
        }

        /// <summary>Starts a dodge burst: a one-second cooldown and <see cref="DodgeSeconds"/> of damage immunity.</summary>
        public bool ExecuteDodge()
        {
            if (DodgeCooldown > 0 || IsRidingBike || IsRidingBoat) return false;
            DodgeCooldown = 1.0;
            _dodgeTimer = DodgeSeconds;
            _dodgeDirection = DirectionVector(Facing);
            return true;
        }

        /// <summary>Godot name for <see cref="RestoreVitals"/>: full health and shield, and re-arms <see cref="Defeated"/>.</summary>
        public void RestoreFullVitals() => RestoreVitals();

        /// <summary>
        /// Advances the cooldowns and the dodge timer without moving, for callers that have no input to feed
        /// <see cref="Step"/> (Godot's <c>_PhysicsProcess</c> cooldown block).
        /// </summary>
        public void TickTimers(double delta)
        {
            if (AttackCooldown > 0)
            {
                AttackCooldown = Math.Max(0, AttackCooldown - delta);
                if (AttackCooldown == 0) IsAttacking = false;
            }
            DodgeCooldown = Math.Max(0, DodgeCooldown - delta);
            _dodgeTimer = Math.Max(0, _dodgeTimer - delta);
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
