using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Periodic laser barrier hazard matching Godot's <c>CyberLaserGrid2D.cs</c>:
    /// segment collision area, <see cref="GodotLine2D"/> beam, and <see cref="GodotLight2D"/> glow.
    /// </summary>
    public sealed class CyberLaserGrid2D : MonoBehaviour
    {
        public float BeamLength = 240.0f;
        public Vector2 Direction = Vector2.up * -1f; // Godot Vector2.Down (0, 1) -> set in Awake
        public float ActiveDuration = 2.5f;
        public float InactiveDuration = 1.5f;
        public float StartOffset;
        public float Damage = 25.0f;
        public Color LaserColor = new(0.0f, 0.94f, 1.0f, 1.0f);
        public bool AlwaysActive;

        public bool IsLaserActive { get; private set; } = true;

        private float _cycleTimer;
        private Vector2 _builtEnd;
        private GodotCollisionShape2D? _shape;
        private GodotLine2D? _beamLine;
        private GodotArea2D? _hazardArea;
        private GodotLight2D? _glowLight;

        private void Awake()
        {
            Vector2 dir = Direction.sqrMagnitude > 0f ? Direction.normalized : new Vector2(0f, 1f);
            Vector2 end = dir * BeamLength;

            var beamGo = transform.Find("BeamLine")?.gameObject ?? new GameObject("BeamLine");
            beamGo.transform.SetParent(transform, false);
            beamGo.GetComponent<GodotCanvasItem>();
            if (beamGo.GetComponent<GodotCanvasItem>() == null) beamGo.AddComponent<GodotCanvasItem>();
            _beamLine = beamGo.GetComponent<GodotLine2D>() ?? beamGo.AddComponent<GodotLine2D>();
            _beamLine.DefaultColor = LaserColor;
            _beamLine.Width = 4f;
            _beamLine.ClearPoints();
            _beamLine.AddPoint(Vector2.zero);
            _beamLine.AddPoint(end);

            var areaGo = transform.Find("HazardArea")?.gameObject ?? new GameObject("HazardArea");
            areaGo.transform.SetParent(transform, false);
            _hazardArea = areaGo.GetComponent<GodotArea2D>() ?? areaGo.AddComponent<GodotArea2D>();
            _hazardArea.Body.CollisionLayer = 4u;
            _hazardArea.Body.CollisionMask = 3u;

            var colGo = areaGo.transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            colGo.transform.SetParent(areaGo.transform, false);
            var col = colGo.GetComponent<GodotCollisionShape2D>() ?? colGo.AddComponent<GodotCollisionShape2D>();
            col.Kind = GodotShapeKind.Segment;
            col.A = Vector2.zero;
            col.B = end;
            _shape = col;
            _builtEnd = end;
            _hazardArea.RebuildShapes();
            _hazardArea.BodyEntered += OnBodyEntered;

            _glowLight = transform.Find("GlowLight")?.GetComponent<GodotLight2D>();
            _cycleTimer = StartOffset;
            UpdateLaserState(true);
        }

        /// <summary>Resizes the beam and its trigger when <see cref="BeamLength"/> or <see cref="Direction"/> changed after creation.</summary>
        private void MatchBeamToLength()
        {
            Vector2 dir = Direction.sqrMagnitude > 0f ? Direction.normalized : new Vector2(0f, 1f);
            Vector2 end = dir * BeamLength;
            if (end == _builtEnd || _shape == null || _hazardArea == null) return;
            _builtEnd = end;
            _shape.B = end;
            _hazardArea.RebuildShapes();
            _beamLine?.ClearPoints();
            _beamLine?.AddPoint(Vector2.zero);
            _beamLine?.AddPoint(end);
        }

        /// <summary>Runs the cycle in play, as Godot's <c>_Process</c> did. Nothing else calls <c>Step</c> outside tests.</summary>
        private void Update() => Step(Time.deltaTime);

        /// <summary>Advances the laser on/off cycle by <paramref name="dt"/> seconds.</summary>
        public void Step(float dt)
        {
            MatchBeamToLength();
            if (AlwaysActive)
            {
                if (!IsLaserActive) UpdateLaserState(true);
                return;
            }

            _cycleTimer += dt;
            if (IsLaserActive && _cycleTimer >= ActiveDuration)
            {
                _cycleTimer = 0f;
                UpdateLaserState(false);
            }
            else if (!IsLaserActive && _cycleTimer >= InactiveDuration)
            {
                _cycleTimer = 0f;
                UpdateLaserState(true);
            }
        }

        private void UpdateLaserState(bool active)
        {
            IsLaserActive = active;
            if (_hazardArea != null) _hazardArea.Monitoring = active;
            if (_beamLine != null) _beamLine.gameObject.SetActive(active);
            if (_glowLight != null) _glowLight.Enabled = active;
        }

        private void OnBodyEntered(GodotCollisionNode2D? body)
        {
            if (!IsLaserActive || body == null) return;
            if (body.GetComponent<CyberShogun>() is { } shogun)
                shogun.TakeDamage(Damage);
            else if (body.GetComponent<IDamageable>() is { } damageable)
                damageable.TakeDamage(Damage);
        }
    }
}
