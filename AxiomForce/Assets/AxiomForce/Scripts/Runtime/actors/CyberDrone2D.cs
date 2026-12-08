using System;
using System.Collections;
using AxiomForce.Compat.Particles;
using AxiomForce.Compat.Physics;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Airborne patrol drone enemy matching the original's <c>CyberDrone2D.cs</c>: horizontal patrol,
    /// deterministic hover bob, contact damage with knockback, hit flash/sparks, and point award on defeat.
    /// </summary>
    public sealed class CyberDrone2D : MonoBehaviour, IDamageable
    {
        public float MaxHealth = 40.0f;
        public float PatrolDistance = 140.0f;
        public float PatrolSpeed = 50.0f;
        public int PointValue = 5;
        public float ContactDamage = 15.0f;
        public float CollisionRadius = 22.0f;

        /// <summary>Remaining health points.</summary>
        public float CurrentHealth { get; private set; }

        /// <summary>True once defeat sequence has begun.</summary>
        public bool IsDying { get; private set; }

        private AxCharacterBody2D? _body;
        private AxAnimatedSprite2D? _sprite;
        private Vector2 _startPosition;
        private int _direction = 1;
        private float _elapsed;

        private void Awake()
        {
            _body = GetComponent<AxCharacterBody2D>() ?? gameObject.AddComponent<AxCharacterBody2D>();
            _body.Body.CollisionLayer = 4u;
            _body.Body.CollisionMask = 3u;

            var colTransform = transform.Find("CollisionShape2D");
            if (colTransform != null)
            {
                var col = colTransform.GetComponent<AxCollisionShape2D>()
                    ?? colTransform.gameObject.AddComponent<AxCollisionShape2D>();
                col.Kind = AxShapeKind.Circle;
                col.Radius = CollisionRadius;
            }
            _body.RebuildShapes();

            _sprite = transform.Find("Sprite2D")?.GetComponent<AxAnimatedSprite2D>();
            if (_sprite != null)
            {
                _sprite.SpriteFrames = OperativeVisuals.LoadFramesAt("app://assets/characters/rendered/vanguard.frames");
                if (gameObject.activeInHierarchy) _sprite.Play("idle");
            }

            CurrentHealth = MaxHealth;
            _startPosition = _body.Position;
        }

        /// <summary>Sets the drone's position and patrol origin in game pixels.</summary>
        public void SetSpawnPosition(Vector2 pos)
        {
            if (_body != null) _body.Position = pos;
            _startPosition = pos;
        }

        /// <summary>Drives this object in play at the original's 60 Hz rate. Nothing else calls <c>StepPhysics</c> outside tests.</summary>
        private void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        /// <summary>Advances patrol, hover bob, and contact-damage checks by one fixed physics step.</summary>
        public void StepPhysics(float dt)
        {
            if (IsDying || _body == null) return;

            _elapsed += dt;
            float newX = _body.Position.x + _direction * PatrolSpeed * dt;
            if (Mathf.Abs(newX - _startPosition.x) >= PatrolDistance)
            {
                _direction *= -1;
                if (_sprite != null) _sprite.FlipH = _direction < 0;
            }

            float hoverOffset = Mathf.Sin(_elapsed * 4.0f) * 0.8f;
            _body.Velocity = new Vector2(_direction * PatrolSpeed, hoverOffset * 20f);
            _body.MoveAndSlide();

            for (int i = 0; i < _body.GetSlideCollisionCount(); i++)
            {
                var col = _body.Core.SlideCollisions[i];
                var player = (col.Collider?.Owner as AxCollisionNode2D)?.GetComponent<CyberShogun>();
                if (player != null)
                {
                    Vector2 diff = player.GetComponent<AxCharacterBody2D>().Position - _body.Position;
                    Vector2 knockback = (diff.sqrMagnitude > 0.001f ? diff.normalized : Vector2.right) * 220f;
                    player.TakeDamage(ContactDamage, knockback);
                }
            }
        }

        /// <inheritdoc />
        public void TakeDamage(float amount)
        {
            if (IsDying || amount <= 0f) return;
            CurrentHealth -= amount;
            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(FlashHitRoutine());
                SpawnParticles(16, 0.3, 0.95f, 80f, 180f, new AxParticleColor(0f, 0.94f, 1f, 1f), 120f);
            }
            if (CurrentHealth <= 0f) Die();
        }

        private IEnumerator FlashHitRoutine()
        {
            if (_sprite == null) yield break;
            Color from = new(2.5f, 0.4f, 0.4f, 1f);
            _sprite.Item.Modulate = from;
            float elapsed = 0f;
            while (elapsed < 0.18f)
            {
                elapsed += AxPhysicsWorld.StepSeconds;
                if (_sprite == null) yield break;
                _sprite.Item.Modulate = Color.Lerp(from, Color.white, Mathf.Clamp01(elapsed / 0.18f));
                yield return new WaitForFixedUpdate();
            }
            if (_sprite != null) _sprite.Item.Modulate = Color.white;
        }

        private void SpawnParticles(int amount, double lifetime, float explosiveness,
            float vMin, float vMax, AxParticleColor color, float gravityY)
        {
            var go = new GameObject("DroneSparks");
            go.transform.SetParent(transform.parent, false);
            go.transform.localPosition = transform.localPosition;
            var particles = go.AddComponent<AxCpuParticles2D>();
            var em = particles.Emitter;
            em.Amount = amount;
            em.Lifetime = lifetime;
            em.OneShot = true;
            em.ExplosivenessRatio = explosiveness;
            em.Spread = 180f;
            em.SetParamMin(AxParticleParam.InitialLinearVelocity, vMin);
            em.SetParamMax(AxParticleParam.InitialLinearVelocity, vMax);
            em.Color = color;
            em.Gravity = new GVector2(0f, gravityY);
            particles.Emitting = true;
            Destroy(go, (float)lifetime + 0.1f);
        }

        private void Die()
        {
            IsDying = true;
            var gm = FindAnyObjectByType<LevelGameManager>();
            if (gm != null)
                for (int i = 0; i < PointValue; i++) gm.AddPoint();

            if (gameObject.activeInHierarchy)
            {
                SpawnParticles(32, 0.5, 0.98f, 120f, 260f, new AxParticleColor(1f, 0.3f, 0.1f, 1f), 150f);
                var stream = AxAudioStream.Load("app://assets/audio/sfx/drone_explosion.wav");
                if (stream != null)
                {
                    var sfxGo = new GameObject("DroneExplosionSfx");
                    sfxGo.transform.SetParent(transform.parent, false);
                    sfxGo.transform.localPosition = transform.localPosition;
                    var player = sfxGo.AddComponent<AxAudioStreamPlayer>();
                    player.Stream = stream;
                    player.Bus = "Master";
                    player.Play();
                    Destroy(sfxGo, 2.0f);
                }
            }
            Destroy(gameObject);
        }
    }
}
