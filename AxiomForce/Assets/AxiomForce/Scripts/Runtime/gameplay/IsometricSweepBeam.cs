#nullable enable
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Rotating security sweep beam in <see cref="IsometricMission"/>.
    /// </summary>
    public sealed class IsometricSweepBeam : MonoBehaviour
    {
        public float SweepLength = 320f;
        public float SweepSpeed = 0.8f;
        public float Angle { get; private set; }

        private AxCanvasItem? _canvas;

        private void Awake()
        {
            _canvas = GetComponent<AxCanvasItem>() ?? gameObject.AddComponent<AxCanvasItem>();
            _canvas.Draw = c =>
            {
                float ex = Mathf.Cos(Angle) * SweepLength;
                float ey = Mathf.Sin(Angle) * SweepLength;
                c.DrawLine(0f, 0f, ex, ey, CanvasColor.FromFloat(1f, 0.25f, 0.35f, 0.75f), 4f);
            };
            _canvas.QueueRedraw();
        }

        private void Update()
        {
            Angle = (Angle + Time.deltaTime * SweepSpeed) % (Mathf.PI * 2f);
            _canvas?.QueueRedraw();
        }
    }
}
