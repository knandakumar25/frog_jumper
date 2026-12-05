#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Alternating floor heat with a harmless practice variant.</summary>
    public sealed class AegisVent : MonoBehaviour
    {
        public ShatteredAegisMission Mission = null!;
        public float Width = 140f;
        public bool Practice;
        public bool Thermal;
        public float Offset;

        public bool Hot => !Offline && (_clock + Offset) % 4f < 2f;
        public bool Offline => Mission != null && (Mission.Progress.Has("crossing:open") || (Thermal && Mission.Progress.Has("coolant:intake")));

        private Vector2 _position;
        private float _clock, _hurt;
        private GodotCanvasItem? _canvasItem;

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
            _canvasItem = gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (Mission == null || Mission.GameplaySuspended) return;
            _clock += dt;
            _hurt -= dt;
            Vector2 local = Mission.Player.GlobalPosition - Position;
            if (!Practice && Hot && _hurt <= 0f && Mathf.Abs(local.x) < Width * 0.5f + 18f && local.y > -170f && local.y < 20f)
            {
                Mission.Player.TakeDamage(30f);
                _hurt = 0.45f;
            }
            Redraw();
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(GodotCanvas _canvas)
        {
            _canvas.DrawRect(-Width * 0.5f, -8f, Width, 8f, Phase11Helper.Hex(Offline ? "#77efff" : "#ffbc69"));
            if (Hot)
            {
                var flame = Phase11Helper.ToCanvasColor(1f, 0.4f, 0.1f, Practice ? 0.2f : 0.5f);
                for (int i = 0; i < 5; i++)
                    _canvas.DrawRect(-Width * 0.5f + i * Width / 5f, -140f, Width / 8f, 132f, flame);
            }
        }
    }
}
