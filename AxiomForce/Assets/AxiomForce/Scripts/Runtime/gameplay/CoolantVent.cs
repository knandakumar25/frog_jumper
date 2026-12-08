#nullable enable
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Cryogenic / geothermal coolant vent hazard for subterranean levels.</summary>
    public sealed class CoolantVent : MonoBehaviour
    {
        public float VentHeight = 220f;
        public float VentWidth = 48f;
        public float ActiveDuration = 2f;
        public float InactiveDuration = 2f;
        public float StartOffset;
        public float Damage = 20f;
        public Color VaporColor = new Color(0.2f, 0.85f, 1f, 0.85f);

        public bool IsVenting { get; private set; } = true;
        public bool IsNeutralized { get; private set; }

        private AxArea2D? _area;
        private AxCollisionShape2D? _shape;
        private AxCanvasItem? _canvasItem;
        private Vector2 _position;
        private float _timer;
        private bool _built;

        public Vector2 Position
        {
            get => _area != null ? _area.Position : _position;
            set => SetSpawnPosition(value);
        }

        private void Awake() => EnsureBuilt();

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _timer = StartOffset;
            _area = GetComponent<AxArea2D>() ?? gameObject.AddComponent<AxArea2D>();
            _area.Body.CollisionLayer = 0u;
            _area.Body.CollisionMask = 2u;
            var colGo = transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            if (colGo.transform.parent != transform) colGo.transform.SetParent(transform, false);
            _shape = colGo.GetComponent<AxCollisionShape2D>() ?? colGo.AddComponent<AxCollisionShape2D>();
            _shape.Kind = AxShapeKind.Rectangle;
            _shape.Size = new Vector2(VentWidth, VentHeight);
            _shape.Position = new Vector2(0f, -VentHeight / 2f);
            _area.RebuildShapes();
            _area.Position = _position;
            _area.BodyEntered += OnBodyEntered;

            _canvasItem = GetComponent<AxCanvasItem>() ?? gameObject.AddComponent<AxCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            _canvasItem.QueueRedraw();
        }

        public void SetSpawnPosition(Vector2 pos)
        {
            EnsureBuilt();
            _position = pos;
            if (_area != null) _area.Position = pos;
        }

        private void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (IsNeutralized)
            {
                if (IsVenting)
                {
                    IsVenting = false;
                    if (_shape != null) { _shape.Disabled = true; _area?.RebuildShapes(); }
                    _canvasItem?.QueueRedraw();
                }
                return;
            }

            _timer += dt;
            float cycle = Mathf.Max(0.01f, ActiveDuration + InactiveDuration);
            float current = _timer % cycle;
            bool shouldVent = current < ActiveDuration;
            if (shouldVent != IsVenting)
            {
                IsVenting = shouldVent;
                if (_shape != null) { _shape.Disabled = !IsVenting; _area?.RebuildShapes(); }
            }
            _canvasItem?.QueueRedraw();
        }

        public void Neutralize()
        {
            IsNeutralized = true;
            IsVenting = false;
            if (_shape != null) { _shape.Disabled = true; _area?.RebuildShapes(); }
            _canvasItem?.QueueRedraw();
        }

        private void OnBodyEntered(AxCollisionNode2D? body)
        {
            if (!IsVenting || IsNeutralized || body == null) return;
            var player = body.GetComponent<CyberShogun>();
            if (player != null) player.TakeDamage(Damage);
        }

        private void DrawCanvas(AxCanvas canvas)
        {
            canvas.DrawRect(-VentWidth / 2f - 4f, -10f, VentWidth + 8f, 10f, Phase11Helper.Hex("#14222e"));
            canvas.DrawLine(-VentWidth / 2f, 0f, VentWidth / 2f, 0f, Phase11Helper.ToCanvasColor(VaporColor), 3f);
            if (!IsVenting || IsNeutralized) return;

            float pulse = 0.6f + 0.4f * Mathf.Sin(_timer * 12f);
            canvas.DrawRect(-VentWidth / 2f, -VentHeight, VentWidth, VentHeight,
                Phase11Helper.ToCanvasColor(VaporColor.r, VaporColor.g, VaporColor.b, 0.45f * pulse));
            canvas.DrawRect(-VentWidth / 4f, -VentHeight * 0.9f, VentWidth / 2f, VentHeight * 0.9f,
                Phase11Helper.ToCanvasColor(1f, 1f, 1f, 0.6f * pulse));
        }
    }
}
