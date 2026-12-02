using System.Collections.Generic;
using AxiomForce.GodotCompat.Physics;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_physics_bodies.tscn</c> (Phase 5c slice 1): static bodies and five
    /// character bodies built in the same order with the same values as <c>p5_physics_bodies.gd</c>, moved each tick
    /// by the same script through <see cref="GodotCharacterBody2D.MoveAndSlide"/>.
    /// </summary>
    /// <remarks>
    /// Arithmetic copies GDScript's: script numbers are doubles and are narrowed to float when stored in a velocity
    /// component, so the gravity step is computed in double and then cast.
    /// </remarks>
    public sealed class PhysicsBodiesParityScene : IParityScene
    {
        private const double G = 2500.0;
        private const double Delta = 1.0 / 60.0;   // Godot's _physics_process delta (a double)

        private int _order;
        private readonly GodotCharacterBody2D _runner, _walker, _floater, _dropper;
        private double _runDir = 1.0;
        private bool _wallJumped;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private static Color C8(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        /// <summary>Builds the camera, the static geometry and the bodies, in the Godot scene's order.</summary>
        public PhysicsBodiesParityScene()
        {
            GodotPhysicsWorld.Reset();
            Root = new GameObject("P5PhysicsBodies");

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

            Static("Floor", V(0, 400), V(1700, 40), 0f, false);
            Static("WallLeft", V(-820, 0), V(40, 800), 0f, false);
            Static("WallRight", V(820, 0), V(40, 800), 0f, false);
            Static("Top", V(0, -420), V(1700, 40), 0f, false);
            Static("Pillar", V(200, 150), V(40, 460), 0f, false);
            Static("Ceiling", V(-700, 250), V(120, 20), 0f, false);
            Static("OneWay", V(-350, 200), V(400, 20), 0f, true);
            Static("Slope", V(550, 330), V(300, 40), -0.35f, false);
            Static("Box", V(100, -250), V(200, 60), 0f, false);

            _runner = Body("Runner", V(-750, 340), GodotShapeKind.Rectangle, V(40, 80), 2, 1);
            _runner.FloorBlockOnWall = false;
            _walker = Body("Walker", V(480, 150), GodotShapeKind.Circle, V(20, 0), 32, 1);
            _floater = Body("Floater", V(-200, -330), GodotShapeKind.Rectangle, V(30, 30), 16, 1);
            _floater.MotionMode = GodotMotionMode.Floating;
            Body("Sitter", V(-100, 360), GodotShapeKind.Rectangle, V(60, 40), 4, 0);
            _dropper = Body("Dropper", V(-100, 100), GodotShapeKind.Circle, V(15, 0), 8, 1 | 4);
        }

        /// <summary>A static body with one rectangle, drawn by a polygon of the same size.</summary>
        private void Static(string name, Vector2 pos, Vector2 size, float rot, bool oneWay)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            go.SetActive(false);   // configure first, as Godot configures a node before add_child
            var b = go.AddComponent<GodotStaticBody2D>();
            var cs = Shape(go, GodotShapeKind.Rectangle, size);
            if (oneWay)
            {
                cs.OneWayCollision = true;
                cs.OneWayCollisionMargin = 10f;
            }
            PolyRect(go, size, oneWay ? C8(110, 150, 90) : C8(70, 80, 110));
            b.Position = pos;
            b.Rotation = rot;
            go.SetActive(true);
        }

        /// <summary>A character body with one shape (size = rectangle size, or x = circle radius), traced as a CharacterBody2D.</summary>
        private GodotCharacterBody2D Body(string name, Vector2 pos, GodotShapeKind kind, Vector2 size, uint layer, uint mask)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            go.SetActive(false);   // configure first, as Godot configures a node before add_child
            var b = go.AddComponent<GodotCharacterBody2D>();
            b.Position = pos;
            b.CollisionLayer = layer;
            b.CollisionMask = mask;
            Shape(go, kind, size);
            if (kind == GodotShapeKind.Rectangle) PolyRect(go, size, C8(230, 120, 60));
            else PolyCircle(go, size.x, C8(80, 200, 230));
            var node = go.AddComponent<ParityNode2D>();
            node.TypeName = "CharacterBody2D";
            node.ParityPath = name;
            node.Extra = n =>
            {
                n.Extra["vel"] = b.Velocity;
                n.Extra["floor"] = b.IsOnFloor();
                n.Extra["wall"] = b.IsOnWall();
            };
            go.SetActive(true);
            return b;
        }

        private static GodotCollisionShape2D Shape(GameObject body, GodotShapeKind kind, Vector2 size)
        {
            var go = new GameObject("CollisionShape2D");
            go.transform.SetParent(body.transform, false);
            var cs = go.AddComponent<GodotCollisionShape2D>();
            cs.Kind = kind;
            cs.Size = size;
            cs.Radius = size.x;
            return cs;
        }

        private void PolyRect(GameObject parent, Vector2 size, Color color)
        {
            Vector2 h = size / 2f;
            Poly(parent, new[] { V(-h.x, -h.y), V(h.x, -h.y), V(h.x, h.y), V(-h.x, h.y) }, color);
        }

        /// <summary>A 24-point circle, with the points computed as GDScript does (double maths, stored as float).</summary>
        private void PolyCircle(GameObject parent, float r, Color color)
        {
            var pts = new Vector2[24];
            for (int i = 0; i < 24; i++)
            {
                double a = System.Math.PI * 2.0 * i / 24.0;
                // Vector2(cos(a), sin(a)) narrows each to float, then * r is a float multiply.
                pts[i] = new Vector2((float)System.Math.Cos(a) * r, (float)System.Math.Sin(a) * r);
            }
            Poly(parent, pts, color);
        }

        private void Poly(GameObject parent, Vector2[] polygon, Color color)
        {
            var go = new GameObject("Polygon2D");
            go.transform.SetParent(parent.transform, false);
            var p = go.AddComponent<GodotPolygon2D>();
            p.Polygon = polygon;
            p.Color = color;
            p.SortingOrder = _order++;
        }

        /// <summary>Adds gravity to the vertical velocity as GDScript does (<c>velocity.y += G * delta</c>).</summary>
        private static void Fall(GodotCharacterBody2D b)
        {
            Vector2 v = b.Velocity;
            v.y = (float)(v.y + G * Delta);
            b.Velocity = v;
        }

        /// <inheritdoc />
        public void Tick(int t)
        {
            GodotPhysicsWorld.BeginTick();
            // Runner.
            var r = _runner;
            if (!r.IsOnFloor()) Fall(r);
            Vector2 rv = r.Velocity;
            if (r.IsOnWall() && !r.IsOnFloor() && rv.y > 150.0) rv.y = 150f;
            rv.x = (float)(_runDir * 250.0);
            if ((t == 10 || t == 70 || t == 200) && r.IsOnFloor()) rv.y = -1100f;
            r.Velocity = rv;
            if (r.IsOnWall() && !r.IsOnFloor() && t >= 130 && !_wallJumped)
            {
                _wallJumped = true;
                _runDir = System.Math.Sign(r.GetWallNormal().x);
                r.Velocity = new Vector2((float)(_runDir * 250.0), -800f);
            }
            r.MoveAndSlide(Delta);

            // Walker.
            var w = _walker;
            if (!w.IsOnFloor()) Fall(w);
            Vector2 wv = w.Velocity;
            wv.x = t >= 60 && t < 120 ? 200f : t >= 180 && t < 240 ? -200f : 0f;
            w.Velocity = wv;
            w.MoveAndSlide(Delta);

            // Floater.
            var f = _floater;
            f.Velocity = t < 60 ? V(400, 150) : t < 150 ? V(-300, -400) : V(-500, 100);
            f.MoveAndSlide(Delta);

            // Dropper.
            var d = _dropper;
            if (!d.IsOnFloor()) Fall(d);
            Vector2 dv = d.Velocity;
            dv.x = t >= 90 ? 120f : 0f;
            d.Velocity = dv;
            d.MoveAndSlide(Delta);
            GodotPhysicsWorld.EndTick();
        }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
