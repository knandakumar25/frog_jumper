#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Top-down/isometric operative actor used by <see cref="IsometricMission"/>.
    /// </summary>
    public sealed class IsometricOperative : MonoBehaviour
    {
        public float MoveSpeed = 280f;
        public float Health { get; private set; } = 100f;
        public float MaxHealth { get; private set; } = 100f;
        public bool IsDead => Health <= 0f;

        private GodotCharacterBody2D? _body;
        private GodotAnimatedSprite2D? _sprite;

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

            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(transform, false);
            var col = colGo.AddComponent<GodotCollisionShape2D>();
            col.Kind = GodotShapeKind.Circle;
            col.Radius = 18f;
            _body.RebuildShapes();

            var spriteGo = new GameObject("Sprite2D");
            spriteGo.transform.SetParent(transform, false);
            _sprite = spriteGo.AddComponent<GodotAnimatedSprite2D>();
            _sprite.SpriteFrames = OperativeVisuals.LoadFrames(OperativeRoster.Current.Active);
        }

        public void Step(float delta, Vector2 inputDir)
        {
            if (_body == null || IsDead) return;
            _body.Velocity = inputDir.sqrMagnitude > 0.01f ? inputDir.normalized * MoveSpeed : Vector2.zero;
            _body.MoveAndSlide(delta);
            if (_sprite != null && Mathf.Abs(inputDir.x) > 0.05f) _sprite.FlipH = inputDir.x < 0f;
        }

        public void TakeDamage(float amount)
        {
            Health = Mathf.Max(0f, Health - amount);
        }

        public void RespawnAt(Vector2 pos)
        {
            Health = MaxHealth;
            Position = pos;
        }
    }
}
