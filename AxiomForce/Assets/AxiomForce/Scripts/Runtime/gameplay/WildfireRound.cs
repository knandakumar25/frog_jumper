#nullable enable
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Finite swept cyan bullet; first world collision consumes it.</summary>
    public sealed class WildfireRound : MonoBehaviour
    {
        public Vector2 Heading = Vector2.right;
        public WildfireGunner Source = null!;

        private Vector2 _position;
        private float _remaining = 2.2f;
        private AxCanvasItem? _canvasItem;

        public Vector2 Position
        {
            get => _position;
            set
            {
                _position = value;
                transform.localPosition = Phase11Helper.ToUnity(value.x, value.y);
            }
        }

        private void Awake()
        {
            _canvasItem = GetComponent<AxCanvasItem>() ?? gameObject.AddComponent<AxCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        private void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            _remaining -= dt;
            if (_remaining <= 0f || Source == null || Source.Health <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            Vector2 end = _position + Heading * 480f * dt;
            var hit = AxPhysicsWorld.IntersectRay(_position, end, 1u, true, false, true);
            if (hit.HasValue)
            {
                var player = hit.Value.Collider != null ? hit.Value.Collider.GetComponent<CyberShogun>() : null;
                if (player != null) player.TakeDamageFrom(12f, default, Source);
                Destroy(gameObject);
                return;
            }
            Position = end;
            Redraw();
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(AxCanvas _canvas)
        {
            Vector2 p0 = -Heading * 15f;
            Vector2 p1 = Heading * 4f;
            _canvas.DrawLine(p0.x, p0.y, p1.x, p1.y, Phase11Helper.ToCanvasColor(0.467f, 0.937f, 1f, 1f), 4f, true);
        }
    }
}
