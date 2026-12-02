using System.Collections.Generic;
using System.Globalization;
using AxiomForce.GodotCompat.Physics;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_physics_areas.tscn</c> (Phase 5c slice 2): AnimatableBody2D platforms
    /// carrying character bodies, Area2D signals (with monitoring switched off and on), and ray and shape queries.
    /// Built in the same order with the same values as <c>p5_physics_areas.gd</c>; signals and query results become
    /// <c>signal</c> and <c>query</c> events with the same string fields.
    /// </summary>
    public sealed class PhysicsAreasParityScene : IParityScene
    {
        private const double G = 2500.0;
        private const double Delta = 1.0 / 60.0;

        private int _order;
        private readonly List<ParityEvent> _events = new List<ParityEvent>();
        private readonly GodotAnimatableBody2D _lift, _elevator;
        private readonly GodotArea2D _zone, _probe;
        private readonly GodotCharacterBody2D _rider, _passenger;
        private readonly GodotCircleShape2D _queryCircle = new GodotCircleShape2D(120f);

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private static Color C8(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        /// <summary>Builds the scene in the Godot scene's child order: Camera, Floor, Lift, Elevator, Zone, Probe, Rider, Passenger.</summary>
        public PhysicsAreasParityScene()
        {
            GodotPhysicsWorld.Reset();
            Root = new GameObject("P5PhysicsAreas");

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

            var floor = Node<GodotStaticBody2D>("Floor", V(0, 400), out var floorGo);
            Rect(floorGo, V(1700, 40), C8(70, 80, 110));
            floorGo.SetActive(true);

            _lift = Node<GodotAnimatableBody2D>("Lift", V(-600, 200), out var liftGo);
            Rect(liftGo, V(200, 20), C8(110, 150, 90));
            liftGo.SetActive(true);

            _elevator = Node<GodotAnimatableBody2D>("Elevator", V(300, 300), out var elevGo);
            Rect(elevGo, V(160, 20), C8(110, 150, 90));
            elevGo.SetActive(true);

            _zone = Node<GodotArea2D>("Zone", V(-150, 150), out var zoneGo);
            _zone.CollisionLayer = 8;
            _zone.CollisionMask = 2 | 4 | 16;
            Rect(zoneGo, V(200, 200), C8(200, 70, 140));
            Track(zoneGo, "Area2D");
            zoneGo.SetActive(true);
            _zone.BodyEntered += o => Signal("Zone", "body_entered", o);
            _zone.BodyExited += o => Signal("Zone", "body_exited", o);
            _zone.AreaEntered += o => Signal("Zone", "area_entered", o);
            _zone.AreaExited += o => Signal("Zone", "area_exited", o);

            _probe = Node<GodotArea2D>("Probe", V(-400, 60), out var probeGo);
            _probe.CollisionLayer = 16;
            _probe.CollisionMask = 8;
            Shape(probeGo, GodotShapeKind.Circle, V(30, 0));
            PolyCircle(probeGo, 30f, C8(240, 220, 80));
            Track(probeGo, "Area2D");
            probeGo.SetActive(true);
            _probe.AreaEntered += o => Signal("Probe", "area_entered", o);
            _probe.AreaExited += o => Signal("Probe", "area_exited", o);

            _rider = Node<GodotCharacterBody2D>("Rider", V(-600, 160), out var riderGo);
            _rider.CollisionLayer = 2;
            Rect(riderGo, V(30, 50), C8(230, 120, 60));
            TrackBody(riderGo, _rider);
            riderGo.SetActive(true);

            _passenger = Node<GodotCharacterBody2D>("Passenger", V(300, 250), out var passGo);
            _passenger.CollisionLayer = 4;
            Shape(passGo, GodotShapeKind.Circle, V(20, 0));
            PolyCircle(passGo, 20f, C8(80, 200, 230));
            TrackBody(passGo, _passenger);
            passGo.SetActive(true);
            _ = floor;
        }

        /// <summary>A new inactive child with component <typeparamref name="T"/> at <paramref name="pos"/> (enabled by the caller once configured).</summary>
        private T Node<T>(string name, Vector2 pos, out GameObject go) where T : GodotCollisionNode2D
        {
            go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            go.SetActive(false);
            var c = go.AddComponent<T>();
            c.Position = pos;
            return c;
        }

        private static void Track(GameObject go, string type)
        {
            var node = go.AddComponent<ParityNode2D>();
            node.TypeName = type;
            node.ParityPath = go.name;
        }

        private static void TrackBody(GameObject go, GodotCharacterBody2D b)
        {
            var node = go.AddComponent<ParityNode2D>();
            node.TypeName = "CharacterBody2D";
            node.ParityPath = go.name;
            node.Extra = n =>
            {
                n.Extra["vel"] = b.Velocity;
                n.Extra["floor"] = b.IsOnFloor();
                n.Extra["wall"] = b.IsOnWall();
            };
        }

        /// <summary>A rectangle shape and a polygon of the same size (Godot's <c>_add_rect</c>).</summary>
        private void Rect(GameObject parent, Vector2 size, Color color)
        {
            Shape(parent, GodotShapeKind.Rectangle, size);
            Vector2 h = size / 2f;
            Poly(parent, new[] { V(-h.x, -h.y), V(h.x, -h.y), V(h.x, h.y), V(-h.x, h.y) }, color);
        }

        private static void Shape(GameObject parent, GodotShapeKind kind, Vector2 size)
        {
            var go = new GameObject("CollisionShape2D");
            go.transform.SetParent(parent.transform, false);
            var cs = go.AddComponent<GodotCollisionShape2D>();
            cs.Kind = kind;
            cs.Size = size;
            cs.Radius = size.x;
        }

        private void PolyCircle(GameObject parent, float r, Color color)
        {
            var pts = new Vector2[24];
            for (int i = 0; i < 24; i++)
            {
                double a = System.Math.PI * 2.0 * i / 24.0;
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

        private void Signal(string node, string sig, GodotCollisionNode2D? other)
        {
            var e = new ParityEvent { Type = "signal" };
            e.Fields["node"] = node;
            e.Fields["sig"] = sig;
            e.Fields["other"] = other != null ? other.gameObject.name : "";
            _events.Add(e);
        }

        /// <summary>GDScript's <c>"%.6f" % v</c> on the float widened to double (6 places, so float rounding differences show).</summary>
        private static string Fmt(float v) => v == 0f ? "0.000000" : ((double)v).ToString("F6", CultureInfo.InvariantCulture);

        private void Query(string kind, string hit, Vector2 pos, Vector2 normal)
        {
            var e = new ParityEvent { Type = "query" };
            e.Fields["q"] = kind;
            e.Fields["hit"] = hit;
            e.Fields["x"] = Fmt(pos.x);
            e.Fields["y"] = Fmt(pos.y);
            e.Fields["nx"] = Fmt(normal.x);
            e.Fields["ny"] = Fmt(normal.y);
            _events.Add(e);
        }

        /// <summary>0 to 1 and back over <paramref name="period"/> ticks, as the GDScript <c>_ping</c> (double division).</summary>
        private static double Ping(int t, int period)
        {
            int half = period / 2, m = t % period;
            return (double)(m <= half ? m : period - m) / half;
        }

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
            _lift.Position = new Vector2((float)(-600 + 400 * Ping(t, 200)), 200f);
            _elevator.Position = new Vector2(300f, (float)(300 - 200 * Ping(t, 160)));
            if (t == 265) _zone.Monitoring = false;
            else if (t == 272) _zone.Monitoring = true;
            _probe.Position = new Vector2(-400 + 4 * t, 60);

            if (!_rider.IsOnFloor()) Fall(_rider);
            Vector2 rv = _rider.Velocity;
            rv.x = t >= 220 ? 200f : 0f;
            _rider.Velocity = rv;
            _rider.MoveAndSlide(Delta);

            if (!_passenger.IsOnFloor()) Fall(_passenger);
            _passenger.MoveAndSlide(Delta);

            if (t % 5 == 0)
            {
                var hit = GodotPhysicsWorld.IntersectRay(V(300, -380), V(300, 380), 1 | 4);
                if (hit == null) Query("ray", "none", Vector2.zero, Vector2.zero);
                else Query("ray", hit.Value.Collider!.gameObject.name, hit.Value.Position, hit.Value.Normal);
                var inside = GodotPhysicsWorld.IntersectRay(V(0, 400), V(0, 500), 1, hitFromInside: true);
                if (inside == null) Query("ray_inside", "none", Vector2.zero, Vector2.zero);
                else Query("ray_inside", inside.Value.Collider!.gameObject.name, inside.Value.Position, inside.Value.Normal);
            }
            if (t % 10 == 0)
            {
                var names = new List<string>();
                foreach (var (c, _) in GodotPhysicsWorld.IntersectShape(_queryCircle, GTransform2D.Translation(new GVector2(-350f, 180f)), collideWithAreas: true))
                    names.Add(c != null ? c.gameObject.name : "");
                names.Sort(string.CompareOrdinal);
                var e = new ParityEvent { Type = "query" };
                e.Fields["q"] = "shape";
                e.Fields["hits"] = string.Join(",", names);
                _events.Add(e);
            }
            GodotPhysicsWorld.EndTick();
        }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var r = _events.ToArray();
            _events.Clear();
            return r;
        }
    }
}
