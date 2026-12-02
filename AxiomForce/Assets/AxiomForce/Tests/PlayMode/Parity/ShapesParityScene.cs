using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_shapes.tscn</c> (Phase 5b, slice 1): every shape primitive,
    /// drawn in the same order with the same arguments as <c>p5_draw_shapes.gd</c>.
    /// </summary>
    public sealed class ShapesParityScene : IParityScene
    {
        private const float Pi = (float)System.Math.PI;
        private const float Tau = (float)(System.Math.PI * 2);

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the root canvas item and the camera at the origin.</summary>
        public ShapesParityScene()
        {
            Root = new GameObject("P5DrawShapes");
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

        /// <summary>Same calls, same order and same numbers as <c>_draw</c> in <c>p5_draw_shapes.gd</c>.</summary>
        private static void DrawAll(GodotCanvas c)
        {
            c.DrawRect(-900, -500, 1800, 1000, new CanvasColor(20, 24, 40));
            var white = new CanvasColor(240, 240, 240);
            var cyan = new CanvasColor(0, 220, 255);
            var orange = new CanvasColor(255, 153, 51);
            var green = new CanvasColor(51, 204, 102, 160);
            var pink = new CanvasColor(255, 60, 140);

            c.DrawRect(-780, -420, 120, 70, cyan);
            c.DrawRect(-620, -420, 120, 70, green);
            c.DrawRectOutline(-460, -420, 120, 70, orange);
            c.DrawRectOutline(-300, -420, 120, 70, orange, 4f);
            c.DrawRectOutline(-140, -420, 120, 70, white, 1f);
            c.DrawRect(20.5f, -419.5f, 119, 69, pink);

            c.DrawLine(-780, -300, -620, -300, white);
            c.DrawLine(-780, -285, -620, -285, white, 1f);
            c.DrawLine(-780, -270, -620, -270, white, 2f);
            c.DrawLine(-780, -250, -620, -250, white, 5f);
            c.DrawLine(-780, -225, -620, -225, white, 12f);
            c.DrawLine(-580, -300, -580, -210, cyan, 1f);
            c.DrawLine(-560, -300, -560, -210, cyan, 3f);
            c.DrawLine(-530, -300, -530, -210, cyan, 8f);
            c.DrawLine(-480, -300, -380, -210, orange);
            c.DrawLine(-340, -300, -240, -210, orange, 3f);
            c.DrawLine(-200, -300, -100, -210, orange, 9f);
            c.DrawLine(-60, -210, 40, -300, pink, 4f);

            c.DrawCircle(-740, -120, 6, white);
            c.DrawCircle(-680, -120, 20, cyan);
            c.DrawCircle(-570, -120, 60, green);
            c.DrawCircle(-420, -120, 35, orange);
            c.DrawCircle(-330, -120, 12.5f, pink);

            c.DrawArc(-730, 20, 50, 0f, Pi, 8, cyan);
            c.DrawArc(-610, 20, 50, 0f, Pi, 32, cyan, 3f);
            c.DrawArc(-490, 20, 50, 0f, Tau, 64, orange, 6f);
            c.DrawArc(-370, 20, 50, 0.5f, 4.5f, 24, pink, 10f);
            c.DrawArc(-250, 20, 50, -1f, 1f, 16, white, 1f);

            c.DrawPolyline(P(-780, 200, -720, 140, -660, 200, -600, 140, -540, 200), cyan, 6f);
            c.DrawPolyline(P(-480, 200, -420, 140, -360, 200), orange);
            c.DrawColoredPolygon(P(-300, 140, -240, 130, -190, 170, -220, 210, -290, 200), green);
            c.DrawColoredPolygon(P(-140, 210, -140, 130, -100, 170, -60, 130, -60, 210), pink);
            c.DrawPolygon(P(0, 140, 80, 140, 80, 210, 0, 210),
                new[] { new CanvasColor(255, 0, 0), new CanvasColor(0, 255, 0), new CanvasColor(0, 0, 255), new CanvasColor(255, 255, 0) });

            c.SetTransform(-600, 330, 0.3f, 1.5f, 0.7f);
            c.DrawRect(-60, -30, 120, 60, cyan);
            c.DrawCircle(0, 0, 20, orange);
            c.DrawLine(-80, 0, 80, 0, white, 3f);
            c.SetTransform(-200, 330, -0.6f, 1f, 1f);
            c.DrawRect(-50, -25, 100, 50, pink);
            c.DrawArc(0, 0, 60, 0f, Pi, 16, white, 3f);
            c.SetTransform(0, 0, 0f, 1f, 1f);
        }
    }
}
