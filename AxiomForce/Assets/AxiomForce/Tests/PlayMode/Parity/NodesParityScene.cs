using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_nodes.tscn</c> (Phase 5b, slice 4): <see cref="GodotLine2D"/> and
    /// <see cref="GodotPolygon2D"/> nodes created in the same order, at the same places, with the same values as
    /// <c>p5_draw_nodes.gd</c>.
    /// </summary>
    public sealed class NodesParityScene : IParityScene
    {
        private int _order;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private static Color C8(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        /// <summary>Builds the camera and every node.</summary>
        public NodesParityScene()
        {
            Root = new GameObject("P5DrawNodes");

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

            Poly(V(0, 0), new[] { V(-900, -500), V(900, -500), V(900, 500), V(-900, 500) }, C8(20, 24, 40));

            Color orange = C8(255, 153, 51), cyan = C8(0, 220, 255), pink = C8(255, 60, 140), white = C8(240, 240, 240);
            Vector2[] zig = { V(0, 40), V(40, -20), V(80, 40), V(120, -20), V(160, 40) };

            // Row 1: trails and beams.
            Line(V(-800, -400), new[] { V(-6, 0), V(-26, 0) }, 3f, orange);
            Line(V(-700, -400), new[] { V(0, 0), V(0, 120) }, 6f, cyan);
            var beam = Line(V(-600, -400), new[] { V(0, 0), V(0, 120) }, 3.5f, new Color(0f, 0.94f, 1f, 0.95f));
            beam.BeginCapMode = LineCapMode.Round; beam.EndCapMode = LineCapMode.Round;
            var box = Line(V(-500, -400), new[] { V(0, 0), V(0, 120) }, 14f, pink);
            box.BeginCapMode = LineCapMode.Box; box.EndCapMode = LineCapMode.Box;
            var thick = Line(V(-400, -400), new[] { V(0, 0), V(120, 40) }, 24f, white);
            thick.BeginCapMode = LineCapMode.Round; thick.EndCapMode = LineCapMode.Box;
            var fine = Line(V(-240, -400), new[] { V(0, 0), V(100, 90) }, 1f, white);
            fine.EndCapMode = LineCapMode.Round;

            // Row 2: joints.
            var sharp = Line(V(-800, -150), zig, 12f, cyan); sharp.JointMode = LineJointMode.Sharp;
            var bevel = Line(V(-580, -150), zig, 12f, orange); bevel.JointMode = LineJointMode.Bevel;
            var rnd = Line(V(-360, -150), zig, 12f, pink); rnd.JointMode = LineJointMode.Round;
            var rnd3 = Line(V(-140, -150), zig, 12f, white); rnd3.JointMode = LineJointMode.Round; rnd3.RoundPrecision = 3;
            var tight = Line(V(80, -150), new[] { V(0, 0), V(100, 10), V(0, 24) }, 10f, cyan); tight.JointMode = LineJointMode.Sharp;
            var capped = Line(V(260, -150), zig, 8f, orange);
            capped.JointMode = LineJointMode.Round; capped.BeginCapMode = LineCapMode.Round; capped.EndCapMode = LineCapMode.Round;
            var back = Line(V(500, -150), new[] { V(0, 0), V(80, 0), V(0, 0) }, 10f, pink); back.JointMode = LineJointMode.Round;

            // Row 3: closed lines and overlap.
            var square = Line(V(-800, 100), new[] { V(0, 0), V(90, 0), V(90, 90), V(0, 90) }, 10f, cyan); square.Closed = true;
            var tri = Line(V(-640, 100), new[] { V(0, 90), V(45, 0), V(90, 90) }, 10f, orange); tri.Closed = true; tri.JointMode = LineJointMode.Round;
            var triB = Line(V(-500, 100), new[] { V(0, 90), V(45, 0), V(90, 90) }, 10f, pink); triB.Closed = true; triB.JointMode = LineJointMode.Bevel;
            Line(V(-340, 100), new[] { V(0, 0), V(140, 80) }, 18f, new Color(0.67f, 0.34f, 0.93f, 0.4f));
            Line(V(-340, 100), new[] { V(0, 80), V(140, 0) }, 18f, new Color(1f, 0.6f, 0.2f, 0.4f));
            var spin = Line(V(-120, 140), new[] { V(-60, 0), V(60, 0) }, 8f, white); SetRotation(spin.gameObject, 0.5f);
            var squash = Line(V(120, 140), new[] { V(-60, -30), V(0, 30), V(60, -30) }, 8f, cyan);
            squash.transform.localScale = new Vector3(1.5f, 0.8f, 1f); squash.JointMode = LineJointMode.Round;

            // Row 4: polygons.
            Poly(V(-800, 280), new[] { V(0, 0), V(90, 0), V(45, 80) }, orange);
            Poly(V(-660, 280), new[] { V(0, 0), V(0, 80), V(40, 40), V(80, 80), V(80, 0) }, cyan);
            var off = Poly(V(-520, 280), new[] { V(0, 0), V(70, 0), V(70, 70), V(0, 70) }, pink); off.Offset = V(10, 5);
            var rot = Poly(V(-340, 320), new[] { V(-40, -20), V(40, -20), V(40, 20), V(-40, 20) }, white); SetRotation(rot.gameObject, 0.4f);
            var big = Poly(V(-180, 320), new[] { V(-30, -30), V(30, -30), V(30, 30), V(-30, 30) }, cyan);
            big.transform.localScale = new Vector3(2f, 0.5f, 1f);
            Poly(V(0, 280), new[] { V(0, 0), V(100, 60), V(0, 90) }, new Color(0.67f, 0.34f, 0.93f, 0.5f));
            Poly(V(160, 280), new[] { V(0, 0), V(80, 80), V(80, 0), V(0, 80) }, orange);
            Poly(V(300, 280), new[] { V(0, 0), V(60, 20), V(70, 80), V(20, 100), V(-20, 50) }, pink);
        }

        /// <summary>Godot rotation (radians, clockwise on a Y-down screen) as a Unity Z rotation.</summary>
        private static void SetRotation(GameObject go, float godotRadians)
            => go.transform.localRotation = Quaternion.Euler(0f, 0f, -godotRadians * Mathf.Rad2Deg);

        private GameObject NewNode(string name, Vector2 godotPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            Vector2 u = GodotSpace.ToUnity(godotPos);
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            return go;
        }

        private GodotLine2D Line(Vector2 pos, Vector2[] points, float width, Color color)
        {
            var go = NewNode("Line2D", pos);
            var l = go.AddComponent<GodotLine2D>();
            l.SetPoints(points);
            l.Width = width;
            l.DefaultColor = color;
            l.SortingOrder = _order++;
            return l;
        }

        private GodotPolygon2D Poly(Vector2 pos, Vector2[] polygon, Color color)
        {
            var go = NewNode("Polygon2D", pos);
            var p = go.AddComponent<GodotPolygon2D>();
            p.Polygon = polygon;
            p.Color = color;
            p.SortingOrder = _order++;
            return p;
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
