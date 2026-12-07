#nullable enable
using System;
using System.Collections;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>The four kinds of operative-gated obstacle.</summary>
    public enum GateKind
    {
        FireVent,
        RubbleWall,
        SonicLock,
        HeatVent
    }

    /// <summary>An obstacle that only one operative's signature ability can clear.</summary>
    public sealed class AbilityGate : MonoBehaviour
    {
        public string ObjectiveId = "";
        public Func<bool>? Acceptance;
        public GateKind Kind = GateKind.RubbleWall;
        public Vector2 Size = new Vector2(320f, 170f);
        public bool Cleared { get; private set; }
        public bool PermanentlySafe { get; private set; }

        public string RequiredTag => Kind switch
        {
            GateKind.FireVent => LevelCatalog.Douse,
            GateKind.RubbleWall => LevelCatalog.Slam,
            GateKind.SonicLock => LevelCatalog.Resonate,
            _ => LevelCatalog.Bulwark
        };

        public event Action? GateCleared;

        private GodotStaticBody2D? _solid;
        private GodotArea2D? _hurt;
        private GodotCollisionShape2D? _shape;
        private GodotCanvasItem? _canvasItem;
        private Vector2 _position;
        private float _time, _douseRemaining, _hurtCooldown, _alpha = 1f;
        private bool _built;

        public Vector2 Position
        {
            get => _solid != null ? _solid.Position : _hurt != null ? _hurt.Position : _position;
            set => SetSpawnPosition(value);
        }

        /// <summary>
        /// Every live gate, the counterpart of Godot's <c>ability_gates</c> group: <see cref="CyberShogun"/> tells each of
        /// them when a signature ability is used, so no mission has to register its gates by hand.
        /// </summary>
        public static readonly System.Collections.Generic.List<AbilityGate> All = new();

        private void Awake()
        {
            if (!All.Contains(this)) All.Add(this);
            EnsureBuilt();
        }

        private void OnDestroy() => All.Remove(this);

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var colGo = transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            if (colGo.transform.parent != transform) colGo.transform.SetParent(transform, false);
            _shape = colGo.GetComponent<GodotCollisionShape2D>() ?? colGo.AddComponent<GodotCollisionShape2D>();
            _shape.Kind = GodotShapeKind.Rectangle;
            _shape.Position = new Vector2(0f, -Size.y * 0.5f);

            if (Kind == GateKind.RubbleWall || Kind == GateKind.SonicLock)
            {
                _solid = GetComponent<GodotStaticBody2D>() ?? gameObject.AddComponent<GodotStaticBody2D>();
                _solid.Body.CollisionLayer = 1u;
                _solid.Body.CollisionMask = 0u;
                _shape.Size = Size;
                _solid.RebuildShapes();
                _solid.Position = _position;
            }
            else
            {
                _hurt = GetComponent<GodotArea2D>() ?? gameObject.AddComponent<GodotArea2D>();
                _hurt.Body.CollisionLayer = 0u;
                _hurt.Body.CollisionMask = 1u;
                _shape.Size = Size * 0.9f;
                _hurt.RebuildShapes();
                _hurt.Position = _position;
            }

            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        public void SetSpawnPosition(Vector2 pos)
        {
            _position = pos;
            if (_solid != null) _solid.Position = pos;
            if (_hurt != null) _hurt.Position = pos;
        }

        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            _time += dt;
            _hurtCooldown -= dt;
            if (Kind == GateKind.FireVent && Cleared && !PermanentlySafe)
            {
                _douseRemaining -= dt;
                if (_douseRemaining <= 0f) Cleared = false;
            }
            if (_hurt != null && !Cleared && _hurtCooldown <= 0f)
            {
                foreach (var body in _hurt.GetOverlappingBodies())
                {
                    var player = body != null ? body.GetComponent<CyberShogun>() : null;
                    if (player == null) continue;
                    player.TakeDamage(Kind == GateKind.HeatVent ? 45f : 30f, new Vector2(-player.FacingSign * 260f, -160f));
                    _hurtCooldown = 0.45f;
                }
            }
            Redraw();
        }

        public bool SecureForEvacuation()
        {
            if (!Cleared) return false;
            PermanentlySafe = true;
            return true;
        }

        public bool ReceiveAbility(string tag, Vector2 origin, float facing)
        {
            if (Acceptance?.Invoke() == false) return false;
            if (Cleared && Kind != GateKind.FireVent) return false;
            if (tag != RequiredTag) return false;
            Vector2 pos = Position;
            float left = pos.x - Size.x * 0.5f;
            float top = pos.y - Size.y;
            float right = pos.x + Size.x * 0.5f;
            float bottom = pos.y;
            Vector2 nearest = new Vector2(Mathf.Clamp(origin.x, left, right), Mathf.Clamp(origin.y, top, bottom));
            float distance = Vector2.Distance(origin, nearest);
            switch (Kind)
            {
                case GateKind.FireVent:
                    float ahead = (nearest.x - origin.x) * facing;
                    if (ahead < -20f || distance > 320f) return false;
                    Cleared = true;
                    _douseRemaining = 8f;
                    break;
                case GateKind.RubbleWall:
                    if (distance > 280f) return false;
                    Break();
                    break;
                case GateKind.SonicLock:
                    if (distance > 360f) return false;
                    Break();
                    break;
                default:
                    return false;
            }
            GateCleared?.Invoke();
            return true;
        }

        private void Break()
        {
            Cleared = true;
            if (_shape != null)
            {
                _shape.Disabled = true;
                _solid?.RebuildShapes();
            }
            if (gameObject.activeInHierarchy) StartCoroutine(FadeAlpha(0f, 0.5f));
            else gameObject.SetActive(false);
        }

        private IEnumerator FadeAlpha(float target, float duration)
        {
            float start = _alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
                Redraw();
                yield return null;
            }
            _alpha = target;
            Redraw();
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(GodotCanvas _canvas)
        {
            if (_alpha <= 0.001f) return;

            float w = Size.x, h = Size.y;
            switch (Kind)
            {
                case GateKind.RubbleWall:
                    _canvas.DrawRect(-w / 2f, -h, w, h, Hex("#3d3a44", _alpha));
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -w / 2f + (i % 3) * w / 3f, y = -h + (i / 3) * h / 3f;
                        _canvas.DrawRect(x + 3f, y + 3f, w / 3f - 6f, h / 3f - 6f, Hex(i % 2 == 0 ? "#5a5663" : "#4a4652", _alpha));
                    }
                    _canvas.DrawLine(-w / 2f, -h, w / 2f, -h + 14f, Hex("#262330", _alpha), 5f);
                    break;
                case GateKind.SonicLock:
                    _canvas.DrawRect(-w / 2f, -h, w, h, Hex("#1f2b3b", _alpha));
                    _canvas.DrawRect(-w / 2f, -h, 8f, h, Hex("#77efff", 0.5f * _alpha));
                    _canvas.DrawRect(w / 2f - 8f, -h, 8f, h, Hex("#77efff", 0.5f * _alpha));
                    for (int r = 0; r < 3; r++)
                        _canvas.DrawArc(0f, -h / 2f, 18f + r * 12f + Mathf.Sin(_time * 3f + r) * 3f, 0f, Mathf.PI * 2f, 28, Hex("#8ab7ff", (0.8f - r * 0.2f) * _alpha), 3f);
                    break;
                default:
                    _canvas.DrawRect(-w / 2f, -10f, w, 10f, Hex("#26303b", _alpha));
                    if (Cleared)
                    {
                        _canvas.DrawCircle(0f, -14f, 10f + Mathf.Sin(_time * 8f) * 2f, Hex("#7ec8ff", 0.6f * _alpha));
                        break;
                    }
                    string hotHex = Kind == GateKind.HeatVent ? "#ffcf6a" : "#ff6a2e";
                    CanvasColor hot = Hex(hotHex, 0.85f * _alpha);
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -w / 2f + (i + 0.5f) * w / 7f;
                        float flame = h * (0.55f + 0.4f * Mathf.Abs(Mathf.Sin(_time * 5f + i * 1.7f)));
                        _canvas.DrawColoredPolygon(new[] { x - w / 16f, -10f, x, -10f - flame, x + w / 16f, -10f }, hot);
                    }
                    break;
            }
        }

        private static CanvasColor Hex(string hex, float a = 1f) => Phase11Helper.Hex(hex, a);
    }
}
