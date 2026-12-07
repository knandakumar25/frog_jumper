using System;
using System.Collections;
using System.Collections.Generic;
using AxiomForce.GodotCompat.Particles;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Multi-phase 2D boss encounter ("Vanguard-X") matching Godot's <c>CyberBossMech2D.cs</c>:
    /// hover patrol, plasma missile barrages, Overdrive Rage phase shift at 50% HP, and defeat bursts.
    /// </summary>
    public sealed class CyberBossMech2D : MonoBehaviour, IDamageable
    {
        public event Action<float, float, int>? BossHealthChanged;
        public event Action? BossDefeated;

        public float MaxHealth = 300.0f;
        public float PatrolDistance = 400.0f;
        public float BaseSpeed = 130.0f;
        public int PointValue = 50;
        public Vector2 CollisionSize = new(80f, 60f);

        public float CurrentHealth { get; private set; } = 300.0f;
        public int CurrentPhase { get; private set; } = 1;
        public bool IsDying { get; private set; }
        public IFortressBossController? FortressController { get; set; }

        private GodotCharacterBody2D? _body;
        private GodotAnimatedSprite2D? _sprite;
        private GodotLight2D? _eyeLight;
        private GodotAudioStreamPlayer? _cannonAudio;
        private GodotAudioStreamPlayer? _alarmAudio;
        private readonly List<CyberBossMissile2D> _ownedMissiles = new();

        private Vector2 _originPosition;
        private float _hoverTimer;
        private float _attackCooldown;
        private bool _enteredPhaseTwo;

        private void Awake()
        {
            _body = GetComponent<GodotCharacterBody2D>() ?? gameObject.AddComponent<GodotCharacterBody2D>();
            _body.Body.CollisionLayer = 4u;
            _body.Body.CollisionMask = 3u;

            var colTransform = transform.Find("CollisionShape2D");
            if (colTransform != null)
            {
                var col = colTransform.GetComponent<GodotCollisionShape2D>()
                    ?? colTransform.gameObject.AddComponent<GodotCollisionShape2D>();
                col.Kind = GodotShapeKind.Rectangle;
                col.Size = CollisionSize;
            }
            _body.RebuildShapes();

            _originPosition = _body.Position;
            CurrentHealth = MaxHealth;

            _sprite = transform.Find("Sprite2D")?.GetComponent<GodotAnimatedSprite2D>();
            _eyeLight = transform.Find("EyeLight")?.GetComponent<GodotLight2D>();
            if (_sprite != null)
            {
                _sprite.SpriteFrames = OperativeVisuals.LoadFramesAt("res://assets/characters/rendered/heavy.tres");
                if (gameObject.activeInHierarchy) _sprite.Play("idle");
            }

            _cannonAudio = CreateAudioPlayer("CannonAudio", "res://assets/audio/sfx/boss_cannon.wav", 0f);
            _alarmAudio = CreateAudioPlayer("AlarmAudio", "res://assets/audio/sfx/boss_alarm.wav", 2f);
            BossHealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentPhase);
        }

        /// <summary>Sets the boss's position and hover origin in Godot pixels.</summary>
        public void SetSpawnPosition(Vector2 pos)
        {
            if (_body != null) _body.Position = pos;
            _originPosition = pos;
        }

        private GodotAudioStreamPlayer? CreateAudioPlayer(string nodeName, string path, float volumeDb)
        {
            var stream = GodotAudioStream.Load(path);
            if (stream == null) return null;
            var go = transform.Find(nodeName)?.gameObject ?? new GameObject(nodeName);
            go.transform.SetParent(transform, false);
            var player = go.AddComponent<GodotAudioStreamPlayer>();
            player.Stream = stream;
            player.VolumeDb = volumeDb;
            player.Bus = "Master";
            return player;
        }

        /// <summary>Drives this object in play at Godot's 60 Hz rate. Nothing else calls <c>StepPhysics</c> outside tests.</summary>
        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        /// <summary>Advances boss hover patrol, missile barrages, or opt-in fortress controller.</summary>
        public void StepPhysics(float dt)
        {
            if (IsDying || _body == null) return;
            if (FortressController != null)
            {
                FortressController.Tick(dt);
                return;
            }

            _hoverTimer += dt;
            _attackCooldown += dt;

            float targetX = _originPosition.x + Mathf.Sin(_hoverTimer * 0.8f) * PatrolDistance;
            float hoverY = _originPosition.y + Mathf.Sin(_hoverTimer * 2.5f) * 24.0f;
            _body.Velocity = new Vector2((targetX - _body.Position.x) * 2.5f, (hoverY - _body.Position.y) * 3.0f);
            _body.MoveAndSlide();

            if (_sprite != null && _body.Velocity.x != 0f)
                _sprite.FlipH = _body.Velocity.x < 0f;

            float interval = CurrentPhase == 2 ? 1.4f : 2.2f;
            if (_attackCooldown >= interval)
            {
                _attackCooldown = 0f;
                FireMissileAttack();
            }
        }

        private void FireMissileAttack()
        {
            if (_body == null || !gameObject.activeInHierarchy) return;
            _cannonAudio?.Play();

            var player = FindAnyObjectByType<CyberShogun>()?.GetComponent<GodotCharacterBody2D>();
            Vector2 offset = player != null ? player.Position - _body.Position : Vector2.left;
            Vector2 toPlayer = offset.sqrMagnitude > 0f ? offset.normalized : Vector2.left;

            if (CurrentPhase == 1)
            {
                SpawnMissile(toPlayer);
            }
            else
            {
                SpawnMissile(toPlayer);
                SpawnMissile(Rotate(toPlayer, 18f * Mathf.Deg2Rad));
                SpawnMissile(Rotate(toPlayer, -18f * Mathf.Deg2Rad));
            }
        }

        private static Vector2 Rotate(Vector2 v, float rad)
        {
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private void SpawnMissile(Vector2 direction)
        {
            var prefab = Resources.Load<GameObject>("Phase10/cyber_boss_missile_2d");
            if (prefab == null || _body == null) return;
            var go = Instantiate(prefab, transform.parent);
            var missile = go.GetComponent<CyberBossMissile2D>();
            missile.Direction = direction;
            missile.OwningBoss = this;
            missile.SetInitialPosition(_body.Position + direction * 35.0f);
            _ownedMissiles.Add(missile);
        }

        /// <inheritdoc />
        public void TakeDamage(float damage)
        {
            if (IsDying || CurrentHealth <= 0f) return;
            if (FortressController != null)
            {
                ApplyFortressDamage(damage, false);
                return;
            }

            CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
            if (CurrentHealth <= MaxHealth * 0.5f && !_enteredPhaseTwo)
                TriggerPhaseTwo();

            BossHealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentPhase);
            if (gameObject.activeInHierarchy) StartCoroutine(FlashHitRoutine());
            if (CurrentHealth <= 0f) Die();
        }

        /// <summary>Accepts reflected missile counterfire.</summary>
        public void TakeReflectedDamage(float damage)
        {
            if (FortressController != null) ApplyFortressDamage(damage, true);
            else TakeDamage(damage);
        }

        private void ApplyFortressDamage(float damage, bool reflected)
        {
            if (IsDying || FortressController == null) return;
            CurrentHealth = FortressController.ResolveDamage(CurrentHealth, damage, reflected);
            CurrentPhase = FortressController.Phase;
            BossHealthChanged?.Invoke(CurrentHealth, MaxHealth, CurrentPhase);
            if (gameObject.activeInHierarchy) StartCoroutine(FlashHitRoutine());
            if (CurrentHealth > 0f) return;
            IsDying = true;
            CancelOwnedMissiles();
            FortressController.CancelAttempt();
            BossDefeated?.Invoke();
            Destroy(gameObject);
        }

        private void TriggerPhaseTwo()
        {
            _enteredPhaseTwo = true;
            CurrentPhase = 2;
            if (gameObject.activeInHierarchy) _alarmAudio?.Play();
            if (_eyeLight != null)
            {
                _eyeLight.LightColor = new Color(1.0f, 0.15f, 0.2f, 1f);
                _eyeLight.Energy = 3.5f;
            }
            if (_sprite != null)
                _sprite.Item.Modulate = new Color(1.4f, 0.45f, 0.35f, 1f);
        }

        private IEnumerator FlashHitRoutine()
        {
            if (_sprite == null) yield break;
            Color orig = CurrentPhase == 2 ? new Color(1.4f, 0.45f, 0.35f, 1f) : Color.white;
            Color flash = new(2.5f, 2.5f, 2.5f, 1f);
            _sprite.Item.Modulate = flash;
            float elapsed = 0f;
            while (elapsed < 0.12f)
            {
                elapsed += GodotPhysicsWorld.StepSeconds;
                if (_sprite == null) yield break;
                _sprite.Item.Modulate = Color.Lerp(flash, orig, Mathf.Clamp01(elapsed / 0.12f));
                yield return new WaitForFixedUpdate();
            }
            if (_sprite != null) _sprite.Item.Modulate = orig;
        }

        private void Die()
        {
            IsDying = true;
            CancelOwnedMissiles();
            BossDefeated?.Invoke();

            var gm = FindAnyObjectByType<LevelGameManager>();
            if (gm != null)
                for (int i = 0; i < PointValue; i++) gm.AddPoint();

            if (gameObject.activeInHierarchy) SpawnExplosionBurst();
            Destroy(gameObject);
        }

        private void CancelOwnedMissiles()
        {
            foreach (var missile in _ownedMissiles)
                if (missile != null) missile.Cancel();
            _ownedMissiles.Clear();
        }

        private void OnDestroy() => CancelOwnedMissiles();

        private void SpawnExplosionBurst()
        {
            if (transform.parent == null) return;
            var go = new GameObject("BossExplosion");
            go.transform.SetParent(transform.parent, false);
            go.transform.localPosition = transform.localPosition;
            var particles = go.AddComponent<GodotCpuParticles2D>();
            var em = particles.Emitter;
            em.Amount = 28;
            em.Lifetime = 0.45;
            em.OneShot = true;
            em.ExplosivenessRatio = 0.95f;
            em.Spread = 180f;
            em.SetParamMin(GodotParticleParam.InitialLinearVelocity, 100f);
            em.SetParamMax(GodotParticleParam.InitialLinearVelocity, 220f);
            em.Color = new GodotParticleColor(1f, 0.3f, 0.1f, 1f);
            particles.Emitting = true;
            Destroy(go, 0.6f);
        }
    }
}
