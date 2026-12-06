#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Interactive objective marker in <see cref="IsometricMission"/> (beacon, data-blade, fragment, extraction).
    /// </summary>
    public sealed class IsometricLevelObjective : MonoBehaviour
    {
        public string ObjectiveId = "";
        public bool Completed { get; private set; }
        public event Action<IsometricLevelObjective>? Triggered;

        private GodotCanvasItem? _canvas;

        public Vector2 Position
        {
            get => new Vector2(transform.localPosition.x * 100f, -transform.localPosition.y * 100f);
            set => transform.localPosition = AxiomForce.Parity.GodotSpace.ToUnity(value);
        }

        private void Awake()
        {
            _canvas = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvas.Draw = c =>
            {
                if (Completed) return;
                c.DrawCircle(0f, 0f, 22f, CanvasColor.FromFloat(0f, 0.94f, 1f, 0.35f));
                c.DrawArc(0f, 0f, 22f, 0f, Mathf.PI * 2f, 24, CanvasColor.FromFloat(0f, 0.94f, 1f, 0.95f), 2f);
            };
            _canvas.QueueRedraw();
        }

        public void Activate()
        {
            if (Completed) return;
            Completed = true;
            _canvas?.QueueRedraw();
            Triggered?.Invoke(this);
        }
    }
}
