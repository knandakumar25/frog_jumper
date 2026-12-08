using System;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// SpriteCook vanguard sentry matching the original's <c>PalaceSentry.cs</c>: bounded hover lane,
    /// telegraphed locked-aim raycast beam, contact knockback, and health bar overlay.
    /// </summary>
    public sealed class PalaceSentry : MonoBehaviour, IDamageable
    {
        public event Action? Defeated;

        public float MaxHealth = 70f;
        public float WarningDuration = 0.8f;
        public CyberShogun? Target;

        public float CurrentHealth { get; private set; }
        public bool IsDead { get; private set; }

        private AxCharacterBody2D? _body;
        private AxAnimatedSprite2D? _sprite;
        private AxCanvasItem? _drawItem;
        private AxAudioStreamPlayer? _beamSound;
        private Vector2 _origin;
        private Vector2 _aim;
        private float _time;
        private float _cooldown = 1.8f;
        private float _windup;
        private float _beam;
        private float _flash;
        private float _contact;

        private void Awake()
        {
            _body = GetComponent<AxCharacterBody2D>() ?? gameObject.AddComponent<AxCharacterBody2D>();
            _body.Body.CollisionLayer = 2u;
            _body.Body.CollisionMask = 0u;
            _origin = _body.Position;
            CurrentHealth = MaxHealth;

            var colGo = transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            colGo.transform.SetParent(transform, false);
            var col = colGo.GetComponent<AxCollisionShape2D>() ?? colGo.AddComponent<AxCollisionShape2D>();
            col.Kind = AxShapeKind.Circle;
            col.Radius = 34f;
            _body.RebuildShapes();

            var spriteGo = transform.Find("SpriteCookBody")?.gameObject ?? new GameObject("SpriteCookBody");
            spriteGo.transform.SetParent(transform, false);
            spriteGo.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
            spriteGo.AddComponent<AxCanvasItem>();
            _sprite = spriteGo.AddComponent<AxAnimatedSprite2D>();
            _sprite.SpriteFrames = OperativeVisuals.LoadFramesAt("app://assets/characters/rendered/vanguard.frames");
            _sprite.Offset = new Vector2(0f, -16f);
            _sprite.Item.TextureFilter = AxTextureFilter.Nearest;
            _sprite.Item.SortingOrder = -1;
            if (gameObject.activeInHierarchy) _sprite.Play("idle");

            var drawGo = transform.Find("OverlayDraw")?.gameObject ?? new GameObject("OverlayDraw");
            drawGo.transform.SetParent(transform, false);
            _drawItem = drawGo.AddComponent<AxCanvasItem>();
            _drawItem.Draw = DrawOverlay;

            var beamStream = AxAudioStream.Load(StandInAssets.BeamShot);
            if (beamStream != null)
            {
                var sfxGo = new GameObject("BeamSfx");
                sfxGo.transform.SetParent(transform, false);
                _beamSound = sfxGo.AddComponent<AxAudioStreamPlayer>();
                _beamSound.Stream = beamStream;
                _beamSound.VolumeDb = -9f;
            }
        }

        /// <summary>Sets the sentry's world position and patrol origin in game pixels.</summary>
        public void SetSpawnPosition(Vector2 pos)
        {
            _origin = pos;
            if (_body != null) _body.Position = pos;
        }

        /// <summary>Drives this object in play at the original's 60 Hz rate. Nothing else calls <c>StepPhysics</c> outside tests.</summary>
        private void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        /// <summary>Steps sentry patrol, locked-aim telegraph, raycast beam, and contact damage.</summary>
        public void StepPhysics(float dt)
        {
            if (IsDead || _body == null || Target == null) return;
            var targetBody = Target.GetComponent<AxCharacterBody2D>();
            if (targetBody == null) return;

            _time += dt;
            _cooldown -= dt;
            _contact -= dt;
            _flash = Mathf.Max(0f, _flash - dt);
            _beam = Mathf.Max(0f, _beam - dt);

            if (_windup <= 0f)
                _body.Position = _origin + new Vector2(Mathf.Sin(_time * 0.65f) * 74f, Mathf.Sin(_time * 2.2f) * 12f);

            Vector2 diff = targetBody.Position - _body.Position;
            if (diff.sqrMagnitude < 70f * 70f && _contact <= 0f)
            {
                Target.TakeDamageFrom(14f, new Vector2(diff.x < 0f ? -180f : 180f, -100f), this);
                _contact = 1.1f;
            }

            if (_windup > 0f)
            {
                _windup -= dt;
                if (_windup <= 0f)
                {
                    _beam = 0.13f;
                    _beamSound?.Play();
                    var hit = AxPhysicsWorld.IntersectRay(_body.Position, _body.Position + _aim, 1u);
                    if (hit?.Collider?.GetComponent<CyberShogun>() is { } player)
                        player.TakeDamageFrom(18f, default, this);
                    _cooldown = 2.8f;
                }
            }
            else if (_cooldown <= 0f && diff.sqrMagnitude < 500f * 500f && Target.CurrentHealth > 0f)
            {
                _aim = diff.sqrMagnitude > 0.001f ? diff.normalized * 550f : Vector2.left * 550f;
                _windup = WarningDuration;
            }

            if (_sprite != null)
            {
                _sprite.FlipH = diff.x < 0f;
                _sprite.Item.Modulate = _flash > 0f ? new Color(2.2f, 2.2f, 2.2f, 1f) : Color.white;
            }
            _drawItem?.QueueRedraw();
        }

        /// <inheritdoc />
        public void TakeDamage(float damage)
        {
            if (IsDead || damage <= 0f) return;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
            _flash = 0.15f;
            if (CurrentHealth <= 0f)
            {
                IsDead = true;
                Defeated?.Invoke();
                Destroy(gameObject);
            }
            _drawItem?.QueueRedraw();
        }

        private void DrawOverlay(AxCanvas canvas)
        {
            if (_windup > 0f || _beam > 0f)
            {
                var col = _beam > 0f
                    ? CanvasColor.FromFloat(1f, 0.678f, 0.451f, 1f)
                    : CanvasColor.FromFloat(1f, 0.39f, 0.36f, 0.3f);
                canvas.DrawLine(0f, 0f, _aim.x, _aim.y, col, _beam > 0f ? 7f : 1.5f, true);
            }
            if (CurrentHealth < MaxHealth)
            {
                canvas.DrawLine(-30f, -44f, 30f, -44f, CanvasColor.FromFloat(0.086f, 0.133f, 0.176f, 1f), 4f);
                float endX = -30f + 60f * CurrentHealth / MaxHealth;
                canvas.DrawLine(-30f, -44f, endX, -44f, CanvasColor.FromFloat(0.91f, 0.537f, 0.635f, 1f), 4f);
            }
        }
    }
}
