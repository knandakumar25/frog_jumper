#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Authored shelling lanes only; impact coordinates lock at warning time.</summary>
    public sealed class WildfireArtillery : MonoBehaviour
    {
        public ConcreteWildfireMission Mission = null!;
        public Rect[] Lanes = Array.Empty<Rect>();
        public bool Stopped { get; private set; }
        public float WarningRemaining { get; private set; }
        public Vector2 LockedTarget { get; private set; }

        private float _cooldown = 3f, _flash;
        private GodotCanvasItem? _canvasItem;

        private void Awake()
        {
            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
        }

        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (Stopped || Mission == null || Mission.GameplaySuspended) return;
            _flash = Mathf.Max(0f, _flash - dt);
            if (WarningRemaining > 0f)
            {
                WarningRemaining -= dt;
                if (WarningRemaining <= 0f)
                {
                    _flash = 0.3f;
                    Vector2 offset = Mission.Player.GlobalPosition - (LockedTarget + new Vector2(0f, -46f));
                    if (Mathf.Abs(offset.x) < 125f && Mathf.Abs(offset.y) < 150f) Mission.Player.TakeDamage(32f);
                    _cooldown = 3.5f;
                }
            }
            else
            {
                _cooldown -= dt;
                if (_cooldown <= 0f) TryWarn(Mission.Player.GlobalPosition);
            }
            Redraw();
        }

        public bool TryWarn(Vector2 position)
        {
            if (Stopped || WarningRemaining > 0f || Mission == null || Mission.GameplaySuspended) return false;
            foreach (var lane in Lanes)
            {
                if (!lane.Contains(position)) continue;
                LockedTarget = new Vector2(Mathf.Clamp(position.x, lane.xMin + 120f, lane.xMax - 120f), lane.yMax);
                WarningRemaining = 2.4f;
                Redraw();
                return true;
            }
            return false;
        }

        public void CancelPending()
        {
            WarningRemaining = 0f;
            _flash = 0f;
            _cooldown = 3f;
            Redraw();
        }

        public void StopForever()
        {
            Stopped = true;
            CancelPending();
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(GodotCanvas _canvas)
        {
            if (WarningRemaining <= 0f && _flash <= 0f) return;
            CanvasColor orange = Phase11Helper.ToCanvasColor(1f, 0.596f, 0.31f, 1f);
            Vector2 p = LockedTarget;
            _canvas.DrawRect(p.x - 100f, p.y - 8f, 200f, 8f, orange);
            _canvas.DrawArc(p.x, p.y - 15f, 100f, Mathf.PI, Mathf.PI * 2f, 40, orange, 4f, true);
            for (int i = -1; i <= 1; i++)
                _canvas.DrawPolyline(new[] { p.x + i * 48f - 12f, p.y - 100f, p.x + i * 48f, p.y - 78f, p.x + i * 48f + 12f, p.y - 100f }, orange, 4f, true);
            if (_flash > 0f)
                _canvas.DrawCircle(p.x, p.y - 40f, 110f, Phase11Helper.ToCanvasColor(1f, 0.45f, 0.12f, _flash * 2f));
        }
    }
}
