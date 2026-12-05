#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Telegraphed local cyber scanner hazard: pulsating amber warning sweep, laser beam, and dark crossing window.</summary>
    public sealed class RegistryScanner : MonoBehaviour
    {
        public NamesWithoutNumbersMission Mission = null!;
        public float Offset;

        private Vector2 _position;
        private float _clock, _cooldown;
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
            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            _canvasItem.QueueRedraw();
        }

        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (Mission == null || Mission.GameplaySuspended || Mission.Progress.Has("signal")) return;
            _clock += dt;
            _cooldown -= dt;
            float phase = (_clock + Offset) % 6f;

            if (Mission.Player != null)
            {
                Vector2 point = Mission.Player.GlobalPosition - Position;
                if (phase >= 1.5f && phase < 2.7f && _cooldown <= 0f && Mathf.Abs(point.x) < 42f && point.y > -430f && point.y < 30f)
                {
                    Mission.Player.TakeDamage(18f, new Vector2(-Mission.Player.FacingSign * 140f, -80f));
                    _cooldown = 0.8f;
                }
            }
            _canvasItem?.QueueRedraw();
        }

        private void DrawCanvas(GodotCanvas canvas)
        {
            float phase = (_clock + Offset) % 6f;
            bool safe = (Mission != null && Mission.Progress.Has("signal")) || phase >= 2.7f;
            CanvasColor baseColor = safe ? Phase11Helper.Hex("#85dacb") : phase < 1.5f ? Phase11Helper.Hex("#e6a650") : Phase11Helper.ToCanvasColor(Color.white);

            canvas.DrawRect(-60f, -450f, 120f, 22f, Phase11Helper.Hex("#141e28"));
            canvas.DrawRect(-45f, -446f, 90f, 14f, baseColor);
            canvas.DrawLine(-65f, -428f, 65f, -428f, baseColor, 2f);

            if (!safe)
            {
                if (phase < 1.5f)
                {
                    float warningPulse = 0.35f + 0.25f * Mathf.Sin(_clock * 12.0f);
                    canvas.DrawRect(-4f, -428f, 8f, 428f, baseColor.WithAlpha(warningPulse));
                    for (int pip = 0; pip < 4; pip++)
                    {
                        float y = -428f + ((_clock * 180f + pip * 110f) % 428f);
                        canvas.DrawLine(-16f, y, 16f, y, baseColor.WithAlpha(0.7f), 2f);
                    }
                    canvas.DrawLine(-70f, 0f, 70f, 0f, baseColor.WithAlpha(warningPulse), 3f);
                }
                else
                {
                    canvas.DrawRect(-24f, -428f, 48f, 428f, Phase11Helper.ToCanvasColor(0f, 0.94f, 1f, 0.25f));
                    canvas.DrawRect(-10f, -428f, 20f, 428f, Phase11Helper.ToCanvasColor(1f, 1f, 1f, 0.9f));
                    canvas.DrawRect(-3f, -428f, 6f, 428f, Phase11Helper.ToCanvasColor(Color.white));
                    float floorPulse = 0.7f + 0.3f * Mathf.Sin(_clock * 24.0f);
                    canvas.DrawLine(-80f, 0f, 80f, 0f, Phase11Helper.ToCanvasColor(1f, 1f, 1f, floorPulse), 4f);
                }
            }
            else
            {
                canvas.DrawLine(-70f, 0f, 70f, 0f, baseColor, 3f);
                canvas.DrawCircle(0f, -428f, 4f, baseColor);
            }
        }
    }
}
