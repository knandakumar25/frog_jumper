#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Indestructible archive recovery terminal with holographic slate projection.</summary>
    public sealed class RecoveryTerminal : MonoBehaviour
    {
        public string Objective = "";
        public NamesWithoutNumbersMission Mission = null!;
        public string Caption = "Recover original records";

        public bool InRange => Mission != null && Mission.Player != null &&
            Vector2.Distance(Mission.Player.GlobalPosition, Position + new Vector2(0f, -46f)) < 135f;

        private Vector2 _position;
        private float _holoTimer;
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

        private void Update()
        {
            StepVisual(Time.deltaTime);
            HandleInput();
        }

        /// <summary>
        /// Uses the console on the attack action, or on a click or tap on it, while the player is in range. Godot split
        /// this between the mission (attack) and the terminal (pointer and touch).
        /// </summary>
        private void HandleInput()
        {
            if (Mission == null || Mission.GameplaySuspended || !InRange) return;
            var actions = InputPromptService.Instance?.Actions;
            if ((actions != null && actions.WasPressed("attack")) || WorldTap.PressedOn(transform, new Rect(-70f, -155f, 140f, 175f)))
                TryInteract();
        }

        public void StepVisual(float dt)
        {
            _holoTimer += dt;
            _canvasItem?.QueueRedraw();
        }

        public bool TryInteract() =>
            Mission != null && !Mission.GameplaySuspended && InRange && Mission.CommitObjective(Objective);

        private void DrawCanvas(GodotCanvas canvas)
        {
            bool done = Mission != null && Mission.Progress.Has(Objective);
            bool ready = Mission != null && Mission.Progress.CanComplete(Objective);
            CanvasColor stateColor = done ? Phase11Helper.Hex("#85dacb") : ready ? Phase11Helper.ToCanvasColor(Color.white) : Phase11Helper.Hex("#e6a650");

            canvas.DrawRect(-34f, -108f, 68f, 108f, Phase11Helper.Hex("#101c29"));
            canvas.DrawRect(-27f, -96f, 54f, 40f, stateColor);
            canvas.DrawLine(-45f, 0f, 45f, 0f, stateColor, 5f);
            canvas.DrawRect(-38f, -12f, 76f, 12f, Phase11Helper.Hex("#182635"));
            canvas.DrawLine(-34f, -108f, 34f, -108f, stateColor.WithAlpha(0.8f), 2f);

            float floatOffset = Mathf.Sin(_holoTimer * 3.0f) * 3.0f;
            float cy = -145f + floatOffset;

            if (done)
            {
                canvas.DrawArc(0f, cy, 24f, 0f, Mathf.PI * 2f, 24, Phase11Helper.Hex("#85dacb", 0.7f), 2f);
                canvas.DrawLine(-10f, cy, -2f, cy + 8f, Phase11Helper.Hex("#85dacb"), 2.5f);
                canvas.DrawLine(-2f, cy + 8f, 12f, cy - 8f, Phase11Helper.Hex("#85dacb"), 2.5f);
            }
            else if (ready)
            {
                float pulse = 0.6f + 0.4f * Mathf.Sin(_holoTimer * 6.0f);
                CanvasColor cyan = Phase11Helper.ToCanvasColor(0f, 0.94f, 1f, pulse);
                canvas.DrawArc(0f, cy, 22f, -0.8f, 0.8f, 16, cyan, 2f);
                canvas.DrawArc(0f, cy, 22f, Mathf.PI - 0.8f, Mathf.PI + 0.8f, 16, cyan, 2f);
                canvas.DrawCircle(0f, cy, 5f, Phase11Helper.ToCanvasColor(1f, 1f, 1f, pulse));
            }
            else
            {
                canvas.DrawArc(0f, cy, 18f, 0f, Mathf.PI * 2f, 6, Phase11Helper.Hex("#e6a650", 0.75f), 2f);
                canvas.DrawRect(-6f, cy - 6f, 12f, 12f, Phase11Helper.Hex("#e6a650", 0.5f));
            }
        }
    }
}
