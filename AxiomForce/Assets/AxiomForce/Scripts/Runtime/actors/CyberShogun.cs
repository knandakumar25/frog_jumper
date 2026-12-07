using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AxiomForce.GodotCompat.Physics;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Specialized playable operative controller extending <see cref="BaseCharacter"/> with katana/karate strikes,
    /// blade dash, wall slide/wall jump, signature abilities, squad swapping, shield regeneration, and melee hitboxes.
    /// </summary>
    public class CyberShogun : BaseCharacter
    {
        public event Action<string>? ActionExecuted;
        public event Action<string>? AttackLanded;
        public event Action<float, float, float, float>? HealthChanged;
        public event Action<float, float>? DashCooldownUpdated;
        public event Action<int>? ComboChanged;
        public event Action? PlayerDefeated;
        public event Action<OperativeProfile>? OperativeProfileChanged;
        public event Action<string>? AbilityUsed;
        public event Action<Component?>? ParryDeflected;

        /// <summary>Training owns checkpoint recovery instead of campaign scene reloads.</summary>
        public bool ExternalRespawn;

        /// <summary>Initial operative name when <see cref="Global.SelectedCharacter"/> is unset.</summary>
        public string OperativeName = "Cyber Shogun";

        /// <summary>Current attack identity for visuals and collision-confirmed lessons.</summary>
        public string ActiveAction { get; private set; } = "idle";

        public OperativeProfile ActiveProfile { get; private set; } = OperativeRegistry.GetProfile("Cyber Shogun");
        public float MaxHealth { get; set; } = 100.0f;
        public float MaxShield { get; set; } = 50.0f;
        public float DashCooldown { get; set; } = 1.0f;
        public float CurrentHealth { get; private set; } = 100.0f;
        public float CurrentShield { get; private set; } = 50.0f;
        public float DashCooldownTimer { get; private set; }
        public int ComboCount { get; private set; }
        public float ComboTimer { get; private set; }
        public const float ComboWindow = 2.0f;
        public const float SwapCooldownSeconds = 1.0f;

        /// <summary>Tag of the active operative's signature ability.</summary>
        public string AbilityTag => OperativeRoster.AbilityTagOf(ActiveProfile.DisplayName) ?? "";

        /// <summary>+1 when facing right, -1 when facing left.</summary>
        public float FacingSign => Sprite2d != null && Sprite2d.FlipH ? -1f : 1f;

        public float AbilityCooldownTimer { get; private set; }
        public bool IsParrying => _parryRemaining > 0f;
        public bool IsPhased => _phaseRemaining > 0f;
        public bool IsBulwarked => _bulwarkRemaining > 0f;
        public float SwapCooldownTimer { get; private set; }

        private float _actionRemaining;
        private float _wallPushRemaining;
        private float _wallPushVelocity;
        private float _parryRemaining, _phaseRemaining, _bulwarkRemaining;
        private float _invulnerabilityTimer;
        private float _shieldRegenCooldown;
        private bool _isAttacking;
        private bool _attackPressed;
        private bool _qPressed;
        private bool _dashPressed;
        private readonly HashSet<EntityId> _dashHits = new();
        private readonly List<IAbilityGateReceiver> _abilityGates = new();

        private GodotArea2D? _attackArea;
        private GodotLight2D? _auraLight;
        private GodotAudioStreamPlayer? _slashPlayer;
        private GodotAudioStreamPlayer? _clashPlayer;
        private GodotAudioStreamPlayer? _dashPlayer;
        private GodotAudioStreamPlayer? _shieldPlayer;
        private Coroutine? _modulateTween;

        /// <summary>Registers an ability gate listener for <see cref="TriggerSignatureAbility"/>.</summary>
        public void RegisterAbilityGate(IAbilityGateReceiver gate)
        {
            if (gate != null && !_abilityGates.Contains(gate)) _abilityGates.Add(gate);
        }

        /// <inheritdoc />
        protected override void Awake()
        {
            base.Awake();
            if (Body != null) Body.FloorBlockOnWall = false;
            _attackArea = transform.Find("AttackArea")?.GetComponent<GodotArea2D>();
            SetupAudio();

            string selectedOp = Global.Instance?.SelectedCharacter is { Length: > 0 } globalChar
                ? globalChar
                : OperativeName;
            ApplyOperativeProfile(selectedOp);
        }

        /// <summary>Applies active operative profile stats, passives, mobility, and visual aura styling.</summary>
        public void ApplyOperativeProfile(string name) => ApplyOperativeProfile(OperativeRegistry.GetProfile(name));

        /// <summary>Applies an <see cref="OperativeProfile"/> directly to the character.</summary>
        public void ApplyOperativeProfile(OperativeProfile? profile)
        {
            ActiveProfile = profile ?? OperativeRegistry.GetProfile("Cyber Shogun");
            OperativeName = ActiveProfile.DisplayName;

            MaxHealth = ActiveProfile.MaxHealth;
            CurrentHealth = MaxHealth;
            MaxShield = ActiveProfile.MaxShield;
            CurrentShield = MaxShield;

            Speed = ActiveProfile.MoveSpeed;
            JumpVelocity = ActiveProfile.JumpVelocity;
            DashCooldown = ActiveProfile.DashCooldown;
            DashCooldownTimer = 0.0f;

            if (Sprite2d != null)
            {
                Sprite2d.SpriteFrames = OperativeVisuals.LoadFrames(ActiveProfile.DisplayName);
                Sprite2d.transform.localScale = new Vector3(0.37f, 0.37f, 1f);
                Sprite2d.Item.Modulate = Color.white;
                if (gameObject.activeInHierarchy) Sprite2d.Play("idle");
            }

            UpdateAuraLight();

            OperativeProfileChanged?.Invoke(ActiveProfile);
            HealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentShield, MaxShield);
            DashCooldownUpdated?.Invoke(0.0f, DashCooldown);
        }

        private void UpdateAuraLight()
        {
            if (!gameObject.activeInHierarchy) return;
            if (_auraLight == null)
            {
                var existing = transform.Find("OperativeAuraLight");
                if (existing != null) _auraLight = existing.GetComponent<GodotLight2D>();
                if (_auraLight == null)
                {
                    var go = new GameObject("OperativeAuraLight");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = GodotSpace.ToUnity(new Vector2(0f, 10f));
                    _auraLight = go.AddComponent<GodotLight2D>();
                    _auraLight.Energy = 0.85f;
                    _auraLight.TextureScale = 1.4f;
                }
            }

            if (_auraLight != null)
                _auraLight.LightColor = ActiveProfile.ThemeColor.ToUnityColor();
        }

        private void SetupAudio()
        {
            _slashPlayer = CreateSfxPlayer("SlashSound", "res://assets/audio/sfx/katana_slash.wav", -2.0f);
            _clashPlayer = CreateSfxPlayer("ClashSound", "res://assets/audio/sfx/blade_clash.wav", 0.0f);
            _dashPlayer = CreateSfxPlayer("DashSound", "res://assets/audio/sfx/blade_dash.wav", -1.0f);
            _shieldPlayer = CreateSfxPlayer("ShieldSound", "res://assets/audio/sfx/shield_hit.wav", 0.0f);
        }

        private GodotAudioStreamPlayer? CreateSfxPlayer(string nodeName, string path, float volumeDb)
        {
            var stream = GodotAudioStream.Load(path);
            if (stream == null) return null;
            var child = transform.Find(nodeName)?.gameObject ?? new GameObject(nodeName);
            child.transform.SetParent(transform, false);
            var player = child.GetComponent<GodotAudioStreamPlayer>() ?? child.AddComponent<GodotAudioStreamPlayer>();
            player.Stream = stream;
            player.VolumeDb = volumeDb;
            player.Bus = "Master";
            return player;
        }

        /// <summary>Polls combat and squad-swap actions before the physics tick.</summary>
        /// <summary>Buffers jump, then reads squad swaps and attack presses for the next physics step.</summary>
        protected override void Update()
        {
            base.Update();
            var actions = InputPromptService.Instance?.Actions;
            if (actions == null) return;
            if (actions.WasPressed("squad_previous")) { CycleOperative(-1); return; }
            if (actions.WasPressed("squad_next")) { CycleOperative(1); return; }
            for (int slot = 0; slot < OperativeRoster.RosterOrder.Count; slot++)
            {
                if (!actions.WasPressed("squad_slot_" + (slot + 1))) continue;
                SwapOperative(OperativeRoster.RosterOrder[slot]);
                return;
            }
            if (actions.WasPressed("attack")) _attackPressed = true;
            else if (actions.WasPressed("karate")) _qPressed = true;
            else if (actions.WasPressed("dash")) _dashPressed = true;
        }

        /// <inheritdoc />
        public override void StepPhysics(float dt)
        {
            if (SwapCooldownTimer > 0f) SwapCooldownTimer = Mathf.Max(0f, SwapCooldownTimer - dt);
            if (AbilityCooldownTimer > 0f) AbilityCooldownTimer = Mathf.Max(0f, AbilityCooldownTimer - dt);
            if (_parryRemaining > 0f) _parryRemaining -= dt;
            if (_phaseRemaining > 0f) { _phaseRemaining -= dt; if (_phaseRemaining <= 0f) SetGhostLook(false); }
            if (_bulwarkRemaining > 0f) { _bulwarkRemaining -= dt; if (_bulwarkRemaining <= 0f) SetGhostLook(false); }

            if (_actionRemaining > 0f)
            {
                _actionRemaining -= dt;
                if (_actionRemaining <= 0f)
                {
                    _isAttacking = false;
                    ActiveAction = "idle";
                    if (Body != null && Body.IsOnFloor()) Body.Velocity = new Vector2(0f, Body.Velocity.y);
                }
            }
            _wallPushRemaining = Mathf.Max(0f, _wallPushRemaining - dt);

            if (DashCooldownTimer > 0f)
            {
                DashCooldownTimer = Mathf.Max(0f, DashCooldownTimer - dt);
                DashCooldownUpdated?.Invoke(DashCooldownTimer, DashCooldown);
            }

            if (_invulnerabilityTimer > 0f)
                _invulnerabilityTimer = Mathf.Max(0f, _invulnerabilityTimer - dt);

            if (ComboTimer > 0f)
            {
                ComboTimer = Mathf.Max(0f, ComboTimer - dt);
                if (ComboTimer <= 0f && ComboCount > 0)
                {
                    ComboCount = 0;
                    ComboChanged?.Invoke(0);
                }
            }

            if (_shieldRegenCooldown > 0f)
            {
                _shieldRegenCooldown = Mathf.Max(0f, _shieldRegenCooldown - dt);
            }
            else if (CurrentShield < MaxShield && CurrentHealth > 0f)
            {
                CurrentShield = Mathf.Min(MaxShield, CurrentShield + ActiveProfile.ShieldRegenRate * dt);
                HealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentShield, MaxShield);
            }

            if (HandleAlternateMovement(dt)) return;
            if (Body == null) return;

            bool wasGrounded = Body.IsOnFloor();
            base.StepPhysics(dt);
            if (wasGrounded && Body.Velocity.y < 0f) ActionExecuted?.Invoke("jump");

            if (ActiveAction == "dash")
            {
                float dir = Sprite2d != null && Sprite2d.FlipH ? -28f : 28f;
                PerformMeleeHitCheck(ActiveProfile.MeleePrimaryDamage * 1.15f, new Vector2(dir, 0f));
            }

            if (gameObject.activeInHierarchy && !Body.IsOnFloor() && Body.IsOnWall())
            {
                if (Body.Velocity.y > 0f)
                {
                    Body.Velocity = new Vector2(Body.Velocity.x, Mathf.Min(Body.Velocity.y, 140.0f));
                    ActionExecuted?.Invoke("wall_slide");
                }

                var actions = InputPromptService.Instance?.Actions;
                if (JumpPressed(actions))
                {
                    Vector2 normal = Body.GetWallNormal();
                    if (normal.sqrMagnitude > 0.01f)
                    {
                        Body.Velocity = new Vector2(normal.x * 380.0f, JumpVelocity * 0.85f);
                        _wallPushRemaining = 0.18f;
                        _wallPushVelocity = normal.x * 380.0f;
                        ActionExecuted?.Invoke("wall_jump");
                        JumpSound?.Play();
                        _dashPlayer?.Play();
                    }
                }
            }
        }

        /// <summary>Allows a specialized mission controller to replace platform movement for this tick.</summary>
        protected virtual bool HandleAlternateMovement(float dt) => false;

        /// <summary>Starts the profile's dash cooldown and notifies HUD listeners.</summary>
        protected void StartDashCooldown()
        {
            DashCooldownTimer = DashCooldown;
            DashCooldownUpdated?.Invoke(DashCooldownTimer, DashCooldown);
        }

        /// <inheritdoc />
        protected override bool HandleSpecialActions()
        {
            if (Body == null) return false;
            if (_wallPushRemaining > 0f)
            {
                Body.Velocity = new Vector2(_wallPushVelocity, Body.Velocity.y);
                return true;
            }

            if (!_isAttacking)
            {
                if (_dashPressed && DashCooldownTimer <= 0f &&
                    (Sprite2d?.SpriteFrames == null || Sprite2d.SpriteFrames.Find("blade_dash") != null))
                {
                    _dashPressed = false;
                    DashCooldownTimer = DashCooldown;
                    DashCooldownUpdated?.Invoke(DashCooldownTimer, DashCooldown);

                    float dashSpeed = ActiveProfile.DashSpeed;
                    Color themeColor = ActiveProfile.ThemeColor.ToUnityColor();
                    float primaryDmg = ActiveProfile.MeleePrimaryDamage;
                    float dashDir = FacingSign;

                    Body.Velocity = new Vector2(dashDir * dashSpeed, Body.IsOnFloor() ? Body.Velocity.y : 0f);
                    StartAction("dash", 0.24f);
                    if (gameObject.activeInHierarchy) Sprite2d?.Play("blade_dash");
                    if (gameObject.activeInHierarchy) _dashPlayer?.Play();
                    SpawnSlashVfx(new Vector2(dashDir * 24f, 0f), themeColor);
                    PerformMeleeHitCheck(primaryDmg * 1.15f, new Vector2(dashDir * 28f, 0f));
                    return true;
                }

                if (_attackPressed && (Sprite2d?.SpriteFrames == null || Sprite2d.SpriteFrames.Find("sword_attack") != null))
                {
                    _attackPressed = false;
                    if (Body.IsOnFloor()) Body.Velocity = new Vector2(0f, Body.Velocity.y);
                    StartAction("primary", 0.36f);
                    if (gameObject.activeInHierarchy) Sprite2d?.Play("sword_attack");
                    if (gameObject.activeInHierarchy) _slashPlayer?.Play();

                    float slashDir = FacingSign;
                    SpawnSlashVfx(new Vector2(slashDir * 20f, -4f), ActiveProfile.ThemeColor.ToUnityColor());
                    PerformMeleeHitCheck(ActiveProfile.MeleePrimaryDamage, new Vector2(slashDir * 26f, 0f));
                    return true;
                }

                if (_qPressed && (Sprite2d?.SpriteFrames == null || Sprite2d.SpriteFrames.Find("karate_attack") != null))
                {
                    _qPressed = false;
                    if (Body.IsOnFloor()) Body.Velocity = new Vector2(0f, Body.Velocity.y);
                    StartAction("secondary", 0.36f);
                    if (gameObject.activeInHierarchy) Sprite2d?.Play("karate_attack");
                    if (gameObject.activeInHierarchy) _slashPlayer?.Play();

                    float strikeDir = FacingSign;
                    Color baseCol = ActiveProfile.ThemeColor.ToUnityColor();
                    Color lightCol = Color.Lerp(baseCol, Color.white, 0.2f);
                    SpawnSlashVfx(new Vector2(strikeDir * 16f, 0f), lightCol);
                    PerformMeleeHitCheck(ActiveProfile.MeleeSecondaryDamage, new Vector2(strikeDir * 20f, 0f));
                    TriggerSignatureAbility();
                    return true;
                }
            }

            _dashPressed = false;
            _attackPressed = false;
            _qPressed = false;
            return _isAttacking;
        }

        /// <summary>Triggers a primary katana strike for tests and scripted sequences.</summary>
        public void PerformPrimaryAttack() { _attackPressed = true; HandleSpecialActions(); }

        /// <summary>Triggers a secondary strike and signature ability for tests and scripted sequences.</summary>
        public void PerformSecondaryAttack() { _qPressed = true; HandleSpecialActions(); }

        /// <summary>Triggers a blade dash for tests and scripted sequences.</summary>
        public void PerformBladeDash() { _dashPressed = true; HandleSpecialActions(); }

        private void StartAction(string action, float duration)
        {
            ActiveAction = action;
            _isAttacking = true;
            _actionRemaining = duration;
            _dashHits.Clear();
            ActionExecuted?.Invoke(action);
        }

        private void PerformMeleeHitCheck(float damage, Vector2 offset)
        {
            if (_attackArea == null || Body == null || !gameObject.activeInHierarchy) return;
            _attackArea.Position = offset;
            var shapeComp = _attackArea.transform.Find("CollisionShape2D")?.GetComponent<GodotCollisionShape2D>();
            if (shapeComp == null) return;

            GTransform2D xf = GTransform2D.From(
                Body.Rotation,
                new GVector2(Body.Scale.x, Body.Scale.y),
                new GVector2(Body.Position.x + offset.x * Body.Scale.x, Body.Position.y + offset.y * Body.Scale.y));

            var results = GodotPhysicsWorld.IntersectShape(
                shapeComp.Build().Shape, xf, _attackArea.Body.CollisionMask,
                collideWithBodies: true, collideWithAreas: true,
                exclude: new GodotCollisionNode2D[] { Body });

            var seen = new HashSet<EntityId>();
            bool hit = false;
            foreach (var (collider, _) in results)
            {
                if (collider == null) continue;
                GameObject targetGo = collider is GodotArea2D && collider.transform.parent != null
                    ? collider.transform.parent.gameObject
                    : collider.gameObject;
                if (targetGo == gameObject) continue;
                var damageable = targetGo.GetComponent<IDamageable>();
                if (damageable == null) continue;
                if (!seen.Add(targetGo.GetEntityId())) continue;
                if (ActiveAction == "dash" && !_dashHits.Add(targetGo.GetEntityId())) continue;
                damageable.TakeDamage(damage);
                hit = true;
            }

            if (hit)
            {
                _clashPlayer?.Play();
                RegisterHit();
                AttackLanded?.Invoke(ActiveAction);
            }
        }

        /// <summary>Fires the active operative's signature ability, notifies registered gates, and sets cooldown.</summary>
        public void TriggerSignatureAbility()
        {
            string tag = AbilityTag;
            if (tag.Length == 0 || AbilityCooldownTimer > 0f) return;

            AbilityCooldownTimer = tag switch
            {
                LevelCatalog.Parry => 1.2f,
                LevelCatalog.Douse => 2.0f,
                LevelCatalog.Slam => 2.5f,
                LevelCatalog.Resonate => 2.5f,
                LevelCatalog.Phase => 2.0f,
                _ => 3.0f
            };

            switch (tag)
            {
                case LevelCatalog.Parry:
                    _parryRemaining = 0.45f;
                    break;
                case LevelCatalog.Phase:
                    _phaseRemaining = 0.8f;
                    SetGhostLook(true);
                    BlinkForward(180f);
                    break;
                case LevelCatalog.Bulwark:
                    _bulwarkRemaining = 1.4f;
                    SetGhostLook(true);
                    break;
            }

            if (gameObject.activeInHierarchy && Body != null)
            {
                foreach (var gate in _abilityGates)
                    gate.ReceiveAbility(tag, Body.Position, FacingSign);
                // Godot notifies every node in the "ability_gates" group; AbilityGate.All is that group here.
                foreach (var gate in AbilityGate.All.ToArray())
                    if (gate != null) gate.ReceiveAbility(tag, Body.Position, FacingSign);
            }
            AbilityUsed?.Invoke(tag);
        }

        private void BlinkForward(float distance)
        {
            if (Body == null) return;
            for (float d = distance; d >= 24f; d -= 24f)
            {
                var motion = new Vector2(FacingSign * d, 0f);
                if (!Body.TestMove(motion))
                {
                    Body.Position += motion;
                    return;
                }
            }
        }

        private void SetGhostLook(bool on)
        {
            if (Sprite2d == null) return;
            Sprite2d.Item.Modulate = on ? new Color(0.6f, 1f, 1f, 0.55f) : Color.white;
        }

        /// <summary>Cycles mission-available operatives, returning false when unchanged.</summary>
        public bool CycleOperative(int direction)
        {
            var roster = OperativeRoster.Current;
            var list = roster.Available;
            if (list.Count <= 1) return false;
            int index = list.ToList().IndexOf(ActiveProfile.DisplayName);
            int next = ((index + Math.Sign(direction)) % list.Count + list.Count) % list.Count;
            return SwapOperative(list[next]);
        }

        /// <summary>Switches the controlled operative while preserving health/shield ratios and dash cooldown.</summary>
        public bool SwapOperative(string name)
        {
            var roster = OperativeRoster.Current;
            string target = OperativeRoster.Normalize(name);
            if (target == ActiveProfile.DisplayName || !roster.IsAvailable(target)) return false;
            if (SwapCooldownTimer > 0f || _isAttacking || CurrentHealth <= 0f || !IsMoving) return false;

            float healthRatio = MaxHealth > 0f ? CurrentHealth / MaxHealth : 1f;
            float shieldRatio = MaxShield > 0f ? CurrentShield / MaxShield : 1f;
            float dashRemaining = DashCooldownTimer;
            roster.SetActive(target);
            ApplyOperativeProfile(target);
            CurrentHealth = Mathf.Max(1f, healthRatio * MaxHealth);
            CurrentShield = shieldRatio * MaxShield;
            DashCooldownTimer = Mathf.Min(dashRemaining, DashCooldown);
            SwapCooldownTimer = SwapCooldownSeconds;
            HealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentShield, MaxShield);
            DashCooldownUpdated?.Invoke(DashCooldownTimer, DashCooldown);
            if (Global.Instance != null) Global.Instance.SelectedCharacter = target;

            if (gameObject.activeInHierarchy && Sprite2d != null)
                StartModulateTween(new Color(2.2f, 2.2f, 2.6f, 1f), Color.white, 0.25f);
            return true;
        }

        /// <summary>Resets transient combat and protection windows at a checkpoint.</summary>
        public void ResetAtCheckpoint(Vector2 position)
        {
            if (Body != null)
            {
                Body.Position = position;
                Body.Velocity = Vector2.zero;
                // Static bodies queue their node moves until the next physics tick, but a level places the player while it is
                // still being built. Without this flush the slide below meets every platform at the origin and pushes the
                // player out of them. Godot has no gap: a body enters the physics server at its real transform on entering the tree.
                GodotPhysicsWorld.Space.FlushTransforms();
                Body.MoveAndSlide();
            }
            IsMoving = true;
            _isAttacking = _attackPressed = _qPressed = _dashPressed = false;
            _actionRemaining = _wallPushRemaining = _invulnerabilityTimer = _shieldRegenCooldown = 0f;
            AbilityCooldownTimer = _parryRemaining = _phaseRemaining = _bulwarkRemaining = 0f;
            DashCooldownTimer = ComboTimer = 0f;
            ComboCount = 0;
            ActiveAction = "idle";
            _dashHits.Clear();
            Heal(MaxHealth, MaxShield);
            if (Sprite2d != null)
            {
                Sprite2d.FlipH = false;
                Sprite2d.Item.Modulate = Color.white;
                if (gameObject.activeInHierarchy) Sprite2d.Play("idle");
            }
        }

        /// <summary>Increments the combo counter and resets its decay timer.</summary>
        public void RegisterHit()
        {
            ComboCount++;
            ComboTimer = ComboWindow;
            ComboChanged?.Invoke(ComboCount);
        }

        /// <summary>Receives sourceless environmental damage.</summary>
        public void TakeDamage(float damage, Vector2 knockback = default) => TakeDamageFrom(damage, knockback, null);

        /// <summary>Receives damage from an optional attacker (ranged sources can be parried).</summary>
        public void TakeDamageFrom(float damage, Vector2 knockback, Component? source)
        {
            if (_invulnerabilityTimer > 0f || !IsMoving || CurrentHealth <= 0f) return;
            bool ranged = source != null;
            if (IsPhased && !ranged) return;
            if (IsBulwarked) return;

            if (IsParrying && ranged)
            {
                if (source is ICampaignProjectile returning)
                {
                    returning.Reflect();
                    ParryDeflected?.Invoke(source);
                }
                else if (source?.GetComponent<IDamageable>() is { } attacker)
                {
                    attacker.TakeDamage(35f);
                    ParryDeflected?.Invoke(source);
                }
                _invulnerabilityTimer = 0.2f;
                return;
            }

            _shieldRegenCooldown = 3.0f;
            float mitigation = ActiveProfile.DamageReduction;
            float netDamage = damage * (1.0f - mitigation);

            if (CurrentShield > 0f)
            {
                if (gameObject.activeInHierarchy) _shieldPlayer?.Play();
                float absorbed = Mathf.Min(CurrentShield, netDamage);
                CurrentShield -= absorbed;
                netDamage -= absorbed;
            }

            if (netDamage > 0f)
                CurrentHealth = Mathf.Max(0f, CurrentHealth - netDamage);

            _invulnerabilityTimer = 0.5f;

            if (Body != null && knockback.sqrMagnitude > 0f)
                Body.Velocity += knockback * (1.0f - mitigation * 0.7f);

            HealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentShield, MaxShield);
            FlashHurtVfx();

            if (CurrentHealth <= 0f)
                Die();
        }

        /// <summary>Heals player health and shield up to their profile maxima.</summary>
        public void Heal(float healthAmount, float shieldAmount = 0f)
        {
            CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + healthAmount);
            CurrentShield = Mathf.Min(MaxShield, CurrentShield + shieldAmount);
            HealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentShield, MaxShield);
        }

        private void FlashHurtVfx()
        {
            if (Sprite2d == null) return;
            if (gameObject.activeInHierarchy)
                StartModulateTween(new Color(3.0f, 0.3f, 0.3f, 1f), Color.white, 0.22f);
            else
                Sprite2d.Item.Modulate = Color.white;
        }

        private void StartModulateTween(Color from, Color to, float duration)
        {
            if (_modulateTween != null) StopCoroutine(_modulateTween);
            _modulateTween = StartCoroutine(ModulateRoutine(from, to, duration));
        }

        private IEnumerator ModulateRoutine(Color from, Color to, float duration)
        {
            if (Sprite2d == null) yield break;
            float elapsed = 0f;
            Sprite2d.Item.Modulate = from;
            while (elapsed < duration)
            {
                elapsed += GodotPhysicsWorld.StepSeconds;
                if (Sprite2d == null) yield break;
                Sprite2d.Item.Modulate = Color.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                yield return new WaitForFixedUpdate();
            }
            if (Sprite2d != null) Sprite2d.Item.Modulate = to;
            _modulateTween = null;
        }

        private void Die()
        {
            StopMovement();
            PlayerDefeated?.Invoke();
        }

        private void SpawnSlashVfx(Vector2 offset, Color color)
        {
            if (!gameObject.activeInHierarchy) return;
            var go = new GameObject("SlashVfx");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = GodotSpace.ToUnity(offset);
            var particles = go.AddComponent<GodotCpuParticles2D>();
            var em = particles.Emitter;
            em.Amount = 14;
            em.Lifetime = 0.25;
            em.OneShot = true;
            em.ExplosivenessRatio = 0.92f;
            em.Spread = 45.0f;
            em.SetParamMin(AxiomForce.GodotCompat.Particles.GodotParticleParam.InitialLinearVelocity, 140.0f);
            em.SetParamMax(AxiomForce.GodotCompat.Particles.GodotParticleParam.InitialLinearVelocity, 280.0f);
            em.Color = new AxiomForce.GodotCompat.Particles.GodotParticleColor(color.r, color.g, color.b, color.a);
            em.Gravity = new GVector2(0f, 50f);
            em.Direction = new GVector2(FacingSign, -0.15f);
            particles.Emitting = true;
            Destroy(go, 0.35f);
        }
    }
}
