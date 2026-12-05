#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Stationary low-profile gunner: lock aim, fire three parryable cyan rounds, then recover.</summary>
    public sealed class WildfireGunner : MonoBehaviour, IDamageable
    {
        public CyberShogun Target = null!;
        public IFiniteCombatHost Mission = null!;
        public event Action? Defeated;

        public float Health { get; private set; } = 70f;
        public string State { get; private set; } = "recovery";
        public float WarningDuration = 1.1f;
        public float RecoveryDuration = 2.1f;

        private GodotCharacterBody2D? _body;
        private GodotCanvasItem? _canvasItem;
        private GodotAudioStreamPlayer? _roundSound;
        private Vector2 _position;
        private float _clock = 1.2f;
        private int _shots;
        private Vector2 _aim = Vector2.left;

        public Vector2 Position
        {
            get => _body != null ? _body.Position : _position;
            set => SetSpawnPosition(value);
        }

        private void Awake()
        {
            _body = GetComponent<GodotCharacterBody2D>() ?? gameObject.AddComponent<GodotCharacterBody2D>();
            _body.Body.CollisionLayer = 2u;
            _body.Body.CollisionMask = 0u;
            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(transform, false);
            var shape = colGo.AddComponent<GodotCollisionShape2D>();
            shape.Kind = GodotShapeKind.Rectangle;
            shape.Position = new Vector2(0f, -36f);
            shape.Size = new Vector2(64f, 72f);
            _body.RebuildShapes();
            _body.Position = _position;

            WildfireVisual.AddSprite(transform, "gunner", new Vector2(110f, 100f), new Vector2(0f, -44f));
            _canvasItem = gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;

            var stream = GodotAudioStream.Load(StandInAssets.RoundShot);
            if (stream != null)
            {
                var sfxGo = new GameObject("RoundSfx");
                sfxGo.transform.SetParent(transform, false);
                _roundSound = sfxGo.AddComponent<GodotAudioStreamPlayer>();
                _roundSound.Stream = stream;
                _roundSound.VolumeDb = -11f;
            }
            Redraw();
        }

        public void SetSpawnPosition(Vector2 pos)
        {
            _position = pos;
            if (_body != null) _body.Position = pos;
        }

        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (Health <= 0f || Mission == null || Mission.GameplaySuspended || Target == null) return;
            _clock -= dt;
            Vector2 muzzle = Position + new Vector2(0f, -45f);
            Vector2 difference = Target.GlobalPosition - muzzle;
            if (_clock <= 0f)
            {
                if (State == "aim") { State = "burst"; _shots = 0; }
                if (State == "burst")
                {
                    Mission.LaunchRound(muzzle, _aim, this);
                    _roundSound?.Play();
                    _shots++;
                    _clock = 0.22f;
                    if (_shots == 3) { State = "recovery"; _clock = RecoveryDuration; }
                }
                else if (difference.sqrMagnitude < 650f * 650f && Target.CurrentHealth > 0f)
                {
                    var hit = GodotPhysicsWorld.IntersectRay(muzzle, Target.GlobalPosition, 1u);
                    if (hit.HasValue && hit.Value.Collider != null && hit.Value.Collider.GetComponent<CyberShogun>() == Target)
                    {
                        _aim = difference.sqrMagnitude > 0.001f ? difference.normalized : Vector2.left;
                        State = "aim";
                        _clock = WarningDuration;
                    }
                }
            }
            Redraw();
        }

        public void TakeDamage(float damage)
        {
            if (Health <= 0f || damage <= 0f) return;
            Health = Mathf.Max(0f, Health - damage);
            if (Health > 0f) return;
            Defeated?.Invoke();
            Destroy(gameObject);
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(GodotCanvas _canvas)
        {
            _canvas.DrawRect(-32f, -12f, 64f, 12f, Phase11Helper.ToCanvasColor(0.149f, 0.216f, 0.282f, 1f));
            _canvas.DrawCircle(0f, -47f, 7f, State == "recovery" ? Phase11Helper.ToCanvasColor(0.514f, 0.573f, 0.62f, 1f) : Phase11Helper.ToCanvasColor(0.467f, 0.937f, 1f, 1f));
            if (State == "aim")
                _canvas.DrawLine(0f, -45f, _aim.x * 620f, -45f + _aim.y * 620f, Phase11Helper.ToCanvasColor(0.3f, 0.9f, 1f, 0.55f), 2f);
        }
    }
}
