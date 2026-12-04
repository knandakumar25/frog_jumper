using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_alpha_probe.tscn</c>: white over black at every half-way alpha
    /// <c>(k + 0.5) / 255</c>, nudged by nine small amounts, and a 0.2 green at the same alphas over a
    /// <c>Color8(0, 133, 0)</c> strip. It checks the shader's 8-bit conversion (<c>GodotBlend.cginc</c>) cell by cell.
    /// The alphas are computed in double precision and rounded to float, as Godot's <c>Color</c> does.
    /// </summary>
    public sealed class AlphaProbeParityScene : IParityScene
    {
        private static readonly double[] Nudges = { -1e-4, -1e-5, -1e-6, -1e-7, 0.0, 1e-7, 1e-6, 1e-5, 1e-4 };

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the drawing root and the camera at the origin.</summary>
        public AlphaProbeParityScene()
        {
            Root = new GameObject("P5AlphaProbe");
            Root.AddComponent<GodotCanvasItem>().Draw = DrawAll;

            var cam = new GameObject("Camera");
            cam.transform.SetParent(Root.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -10f);
            Camera = cam.AddComponent<Camera>();
            var camNode = cam.AddComponent<ParityNode2D>();
            camNode.TypeName = "Camera2D";
            camNode.ParityPath = "Camera";
            camNode.Extra = n =>
            {
                n.Extra["cam"] = true;
                n.Extra["zoom"] = Vector2.one;
                n.Extra["center"] = n.Pos;
            };
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();

        /// <summary>The same calls as <c>_draw</c> in <c>p5_alpha_probe.gd</c>.</summary>
        private static void DrawAll(GodotCanvas c)
        {
            c.SetTransform(-960, -540, 0, 1, 1);
            c.DrawRect(0, 100, 1920, 900, new CanvasColor(0, 0, 0));
            for (int r = 0; r < Nudges.Length; r++)
                for (int k = 0; k < 255; k++)
                {
                    float a = (float)((k + 0.5) / 255.0 + Nudges[r] / 255.0);
                    c.DrawRect(60 + k * 7, 120 + r * 40, 7, 40, CanvasColor.FromFloat(1, 1, 1, a));
                }
            c.DrawRect(60, 500, 1785, 40, new CanvasColor(0, 133, 0));
            for (int k = 0; k < 255; k++)
                c.DrawRect(60 + k * 7, 500, 7, 40, CanvasColor.FromFloat(0, 0.2f, 0, (float)((k + 0.5) / 255.0)));
        }
    }
}
