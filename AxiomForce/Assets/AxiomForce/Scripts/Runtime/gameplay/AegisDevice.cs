#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission-owned attack target for interlocks and arena pylons.</summary>
    public sealed class AegisDevice : MonoBehaviour, IDamageable
    {
        public Func<bool>? Acceptance;
        public Action? Operated;
        public float Health = 1f;
        public bool IsOffline { get; private set; }

        private GodotArea2D? _hurtbox;
        private GodotCanvasItem? _canvasItem;
        private Vector2 _position;

        public Vector2 Position
        {
            get => _hurtbox != null ? _hurtbox.Position : _position;
            set => SetSpawnPosition(value);
        }

        private void Awake()
        {
            _hurtbox = gameObject.AddComponent<GodotArea2D>();
            _hurtbox.Body.CollisionLayer = 2u;
            _hurtbox.Body.CollisionMask = 0u;
            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(transform, false);
            var shape = colGo.AddComponent<GodotCollisionShape2D>();
            shape.Kind = GodotShapeKind.Rectangle;
            shape.Size = new Vector2(72f, 110f);
            shape.Position = new Vector2(0f, -10f);
            _hurtbox.RebuildShapes();
            _hurtbox.Position = _position;

            _canvasItem = gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        public void SetSpawnPosition(Vector2 pos)
        {
            _position = pos;
            if (_hurtbox != null) _hurtbox.Position = pos;
        }

        public void TakeDamage(float amount)
        {
            if (IsOffline || amount <= 0f || Acceptance?.Invoke() == false) return;
            Health -= amount;
            if (Health > 0f) return;
            IsOffline = true;
            if (_hurtbox != null) _hurtbox.Body.CollisionLayer = 0u;
            Operated?.Invoke();
            Redraw();
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(GodotCanvas _canvas)
        {
            _canvas.DrawRect(-36f, -65f, 72f, 110f, Phase11Helper.Hex("#172736"));
            CanvasColor bar = Phase11Helper.Hex(IsOffline ? "#245e66" : "#ffc36a");
            for (int i = 0; i < 3; i++)
                _canvas.DrawRect(-24f, -50f + i * 28f, 48f, 12f, bar);
        }
    }
}
