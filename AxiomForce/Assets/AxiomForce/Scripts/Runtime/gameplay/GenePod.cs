#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Subterranean bio-synthetic gene-warping incubation pod.</summary>
    public sealed class GenePod : MonoBehaviour
    {
        public string Objective = "";
        public CyberGraveMission Mission = null!;
        public string Caption = "Liberate captive operative";

        public bool InRange => Mission != null && Mission.Player != null &&
            Vector2.Distance(Mission.Player.GlobalPosition, Position + new Vector2(0f, -46f)) < 140f;

        private Vector2 _position;
        private float _timer;
        private GodotCanvasItem? _canvasItem;
        private readonly float[] _bubbleYs = { -30f, -60f, -90f, -120f };
        private readonly float[] _bubbleXs = { -10f, 8f, -6f, 12f };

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

        /// <summary>Frees the captive on the attack action, or on a click or tap on the pod, while the player is in range.</summary>
        private void HandleInput()
        {
            if (Mission == null || Mission.GameplaySuspended || !InRange) return;
            var actions = InputPromptService.Instance?.Actions;
            if ((actions != null && actions.WasPressed("attack")) || WorldTap.PressedOn(transform, new Rect(-45f, -150f, 90f, 160f)))
                TryLiberate();
        }

        public void StepVisual(float dt)
        {
            _timer += dt;
            for (int i = 0; i < _bubbleYs.Length; i++)
            {
                _bubbleYs[i] -= dt * (25f + i * 10f);
                if (_bubbleYs[i] < -135f) _bubbleYs[i] = -25f;
            }
            _canvasItem?.QueueRedraw();
        }

        public bool TryLiberate()
        {
            if (Mission == null || Mission.GameplaySuspended || !InRange) return false;
            return Mission.CommitObjective(Objective);
        }

        private void DrawCanvas(GodotCanvas canvas)
        {
            bool done = Mission != null && Mission.Progress.Has(Objective);
            bool ready = Mission != null && Mission.Progress.CanComplete(Objective);

            CanvasColor fluidColor = done
                ? Phase11Helper.ToCanvasColor(0.2f, 0.9f, 0.7f, 0.35f)
                : ready
                    ? Phase11Helper.ToCanvasColor(0f, 1f, 0.6f, 0.55f)
                    : Phase11Helper.ToCanvasColor(0.9f, 0.4f, 0.1f, 0.45f);
            CanvasColor metalColor = Phase11Helper.Hex("#14222e");
            CanvasColor rimColor = done ? Phase11Helper.Hex("#85dacb") : ready ? Phase11Helper.Hex("#00ff99") : Phase11Helper.Hex("#e6a650");

            canvas.DrawRect(-42f, -16f, 84f, 16f, metalColor);
            canvas.DrawLine(-46f, 0f, 46f, 0f, rimColor, 4f);
            canvas.DrawRect(-32f, -135f, 64f, 120f, Phase11Helper.ToCanvasColor(0.05f, 0.15f, 0.18f, 0.75f));
            canvas.DrawRect(-32f, -135f, 64f, 120f, fluidColor);
            canvas.DrawRect(-38f, -150f, 76f, 16f, metalColor);
            canvas.DrawLine(-36f, -150f, 36f, -150f, rimColor, 2f);

            for (int y = -110; y <= -50; y += 30)
                canvas.DrawLine(-34f, y, 34f, y, rimColor.WithAlpha(0.7f), 2.5f);

            if (!done)
            {
                for (int i = 0; i < _bubbleYs.Length; i++)
                    canvas.DrawCircle(_bubbleXs[i], _bubbleYs[i], 2.5f, Phase11Helper.ToCanvasColor(1f, 1f, 1f, 0.6f));
                CampaignArtwork.DrawCivilian(canvas, new Vector2(0f, -58f), 49f);
            }
            else
            {
                canvas.DrawLine(-18f, -120f, 12f, -70f, Phase11Helper.ToCanvasColor(1f, 1f, 1f, 0.8f), 1.5f);
                canvas.DrawLine(12f, -70f, -4f, -40f, Phase11Helper.ToCanvasColor(1f, 1f, 1f, 0.7f), 1.5f);
                canvas.DrawArc(0f, -75f, 18f, 0f, Mathf.PI * 2f, 20, Phase11Helper.Hex("#85dacb"), 2f);
            }
        }
    }
}
