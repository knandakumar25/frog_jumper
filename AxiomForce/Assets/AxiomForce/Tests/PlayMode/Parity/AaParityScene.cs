using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_aa.tscn</c> (Phase 5b, slice 2): anti-aliased lines, arcs and
    /// polylines, drawn in the same order with the same arguments as <c>p5_draw_aa.gd</c>.
    /// </summary>
    public sealed class AaParityScene : IParityScene
    {
        private const float Pi = (float)System.Math.PI;
        private const float Tau = (float)(System.Math.PI * 2);

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the root canvas item and the camera at the origin.</summary>
        public AaParityScene()
        {
            Root = new GameObject("P5DrawAa");
            var item = Root.AddComponent<GodotCanvasItem>();
            item.Draw = DrawAll;
            item.SortingOrder = 0;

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

        private static float[] P(params float[] xy) => xy;

        private static CanvasColor Rgba(float r, float g, float b, float a)
            => new CanvasColor((byte)System.Math.Round(r * 255f), (byte)System.Math.Round(g * 255f), (byte)System.Math.Round(b * 255f), (byte)System.Math.Round(a * 255f));

        /// <summary>Same calls, same order and same numbers as <c>_draw</c> in <c>p5_draw_aa.gd</c>.</summary>
        private static void DrawAll(GodotCanvas c)
        {
            c.DrawRect(-900, -500, 1800, 1000, new CanvasColor(20, 24, 40));
            var white = new CanvasColor(240, 240, 240);
            var cyan = new CanvasColor(0, 220, 255);
            var orange = new CanvasColor(255, 153, 51);
            var pink = new CanvasColor(255, 60, 140);
            var soft = Rgba(0.67f, 0.34f, 0.93f, 0.32f);

            c.DrawLine(-780, -400, -620, -400, white, 3f, true);
            c.DrawLine(-780, -380.5f, -620, -380.5f, white, 3f, true);
            c.DrawLine(-780, -360.25f, -620, -360.25f, white, 3f, true);
            c.DrawLine(-780, -340, -620, -340, cyan, 1.5f, true);
            c.DrawLine(-780, -320, -620, -320, cyan, 6f, true);
            c.DrawLine(-780, -290, -620, -290, orange, 12f, true);
            c.DrawLine(-780, -260, -620, -260, soft, 16f, true);
            c.DrawLine(-560, -410, -560, -250, white, 3f, true);
            c.DrawLine(-530.5f, -410, -530.5f, -250, white, 3f, true);
            c.DrawLine(-500, -410, -500, -250, pink, 8f, true);
            c.DrawLine(-440, -410, -340, -250, orange, 3f, true);
            c.DrawLine(-300, -410, -200, -250, cyan, 8f, true);
            c.DrawLine(-160, -250, -60, -410, pink, 4f, true);
            c.DrawLine(-20, -410, 100, -380, white, 1.5f, true);

            c.DrawArc(-720, -120, 50, 0f, Tau, 32, cyan, 2f, true);
            c.DrawArc(-590, -120, 50, 0f, Tau, 32, orange, 4f, true);
            c.DrawArc(-460, -120, 50, 0.2f, 4.0f, 20, pink, 5f, true);
            c.DrawArc(-330, -120, 50, 0f, Pi, 12, white, 6f, true);
            c.DrawArc(-200, -120, 40, 0f, Tau, 48, Rgba(0.55f, 0.9f, 1.0f, 0.65f), 3f, true);

            c.DrawPolyline(P(-780, 100, -720, 40, -660, 100, -600, 40, -540, 100), cyan, 3f, true);
            c.DrawPolyline(P(-480, 100, -420, 40, -360, 100), orange, 8f, true);
            c.DrawPolyline(P(-300, 40, -220, 40, -220, 100, -300, 100, -300, 40), pink, 4f, true);
            c.DrawPolyline(P(-160, 100, -100, 60, -40, 100, 20, 50), white, 2.5f, true);
        }
    }
}
