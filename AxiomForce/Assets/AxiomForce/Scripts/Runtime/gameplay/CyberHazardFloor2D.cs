using AxiomForce.GodotCompat;
using AxiomForce.GodotCompat.Particles;
using AxiomForce.GodotCompat.Physics;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Electrified floor hazard matching Godot's <c>CyberHazardFloor2D.cs</c>: periodic active/inactive
    /// surge cycle, spark emitter, and upward knockback damage on body entry.
    /// </summary>
    public sealed class CyberHazardFloor2D : MonoBehaviour
    {
        public float FloorWidth = 200.0f;
        public float Damage = 20.0f;
        public float ActiveDuration = 3.0f;
        public float InactiveDuration = 2.0f;
        public float StartOffset;
        public bool AlwaysActive;

        public bool IsSurging { get; private set; } = true;

        private float _cycleTimer;
        private GodotArea2D? _hazardArea;
        private GodotCpuParticles2D? _sparks;
        private GodotCanvasItem? _floorVisual;

        private float _builtWidth;
        private GodotCollisionShape2D? _shape;

        private void Awake()
        {
            var areaGo = transform.Find("HazardArea")?.gameObject ?? new GameObject("HazardArea");
            areaGo.transform.SetParent(transform, false);
            _hazardArea = areaGo.GetComponent<GodotArea2D>() ?? areaGo.AddComponent<GodotArea2D>();
            _hazardArea.Body.CollisionLayer = 4u;
            _hazardArea.Body.CollisionMask = 3u;

            var colGo = areaGo.transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            colGo.transform.SetParent(areaGo.transform, false);
            var col = colGo.GetComponent<GodotCollisionShape2D>() ?? colGo.AddComponent<GodotCollisionShape2D>();
            col.Kind = GodotShapeKind.Rectangle;
            col.Size = new Vector2(FloorWidth, 14.0f);
            col.Position = new Vector2(FloorWidth * 0.5f, 7.0f);
            _shape = col;
            _builtWidth = FloorWidth;
            _hazardArea.RebuildShapes();
            _hazardArea.BodyEntered += OnBodyEntered;

            _sparks = transform.Find("Sparks")?.GetComponent<GodotCpuParticles2D>();
            if (_sparks != null)
            {
                _sparks.Position = new Vector2(FloorWidth * 0.5f, 0f);
                _sparks.Emitter.EmissionRectExtents = new GVector2(FloorWidth * 0.5f, 2.0f);
            }

            var visGo = transform.Find("FloorVisual")?.gameObject ?? new GameObject("FloorVisual");
            visGo.transform.SetParent(transform, false);
            _floorVisual = visGo.GetComponent<GodotCanvasItem>() ?? visGo.AddComponent<GodotCanvasItem>();
            _floorVisual.Draw = c => c.DrawRect(0f, 0f, FloorWidth, 10f,
                IsSurging ? CanvasColor.FromFloat(0f, 0.94f, 1f, 0.9f) : CanvasColor.FromFloat(0.1f, 0.15f, 0.2f, 0.6f));

            _cycleTimer = StartOffset;
            UpdateSurgeState(true);
        }

        /// <summary>Resizes the trigger when <see cref="FloorWidth"/> changed after creation.</summary>
        private void MatchTriggerToWidth()
        {
            if (FloorWidth == _builtWidth || _shape == null || _hazardArea == null) return;
            _builtWidth = FloorWidth;
            _shape.Size = new Vector2(FloorWidth, 14.0f);
            _shape.Position = new Vector2(FloorWidth * 0.5f, 7.0f);
            _hazardArea.RebuildShapes();
            _floorVisual?.QueueRedraw();
        }

        /// <summary>Runs the cycle in play, as Godot's <c>_Process</c> did. Nothing else calls <c>Step</c> outside tests.</summary>
        private void Update() => Step(Time.deltaTime);

        /// <summary>Advances the surge cycle by <paramref name="dt"/> seconds.</summary>
        public void Step(float dt)
        {
            MatchTriggerToWidth();
            if (AlwaysActive)
            {
                if (!IsSurging) UpdateSurgeState(true);
                return;
            }

            _cycleTimer += dt;
            if (IsSurging && _cycleTimer >= ActiveDuration)
            {
                _cycleTimer = 0f;
                UpdateSurgeState(false);
            }
            else if (!IsSurging && _cycleTimer >= InactiveDuration)
            {
                _cycleTimer = 0f;
                UpdateSurgeState(true);
            }
        }

        private void UpdateSurgeState(bool surging)
        {
            IsSurging = surging;
            if (_hazardArea != null) _hazardArea.Monitoring = surging;
            if (_sparks != null) _sparks.Emitting = surging;
            _floorVisual?.QueueRedraw();
        }

        private void OnBodyEntered(GodotCollisionNode2D? body)
        {
            if (!IsSurging || body == null) return;
            if (body.GetComponent<CyberShogun>() is { } shogun)
                shogun.TakeDamage(Damage, new Vector2(0f, -320f));
            else if (body.GetComponent<IDamageable>() is { } damageable)
                damageable.TakeDamage(Damage);
        }
    }
}
