using System;
using System.Collections.Generic;

namespace AxiomForce.GodotCompat.Physics
{
    /// <summary>Godot <c>PhysicsDirectSpaceState2D::RayResult</c>.</summary>
    public struct GodotRayResult
    {
        /// <summary>Hit point and surface normal (zero when the ray started inside, with <c>hit_from_inside</c>).</summary>
        public GVector2 Position, Normal;
        /// <summary>The object hit and its shape index.</summary>
        public GodotCollisionObject2D Collider;
        /// <summary>Shape index.</summary>
        public int Shape;
    }

    /// <summary>
    /// A Godot <c>Area2D</c>: the server's area (<c>GodotArea2D</c>: monitored pairs and the query lists flushed at the
    /// start of a tick) and the scene node's bookkeeping (<c>scene/2d/physics/area_2d.cpp</c>: per-object shape counts,
    /// <c>body_entered</c>/<c>body_exited</c>, <c>area_entered</c>/<c>area_exited</c>, overlap lists, monitoring).
    /// </summary>
    /// <remarks>
    /// Phase 5c. Both halves live here, engine-free, so the Unity component only forwards signals. Like the Godot node,
    /// an area monitors from creation and is monitorable. Space overrides (gravity, damping) and the
    /// <c>*_shape_entered</c> signals are not ported: the game uses neither.
    /// </remarks>
    public sealed class GodotAreaObject2D : GodotCollisionObject2D
    {
        /// <inheritdoc />
        public override bool IsArea => true;

        internal GodotPhysicsSpace2D? Space;
        internal bool InQueryList;
        internal readonly OrderedCounts MonitoredBodies = new OrderedCounts(), MonitoredAreas = new OrderedCounts();

        private bool _monitoring = true, _monitorable = true, _locked;
        private readonly List<NodeEntry> _bodyMap = new List<NodeEntry>(), _areaMap = new List<NodeEntry>();

        /// <summary>Godot <c>body_entered</c>, <c>body_exited</c>, <c>area_entered</c>, <c>area_exited</c>.</summary>
        public event Action<GodotCollisionObject2D>? BodyEntered, BodyExited, AreaEntered, AreaExited;

        /// <summary>
        /// Godot <c>monitoring</c>. Turning it off emits the exits of everything inside at once; turning it on finds the
        /// overlaps again at the next step (signals at the next flush). Changing it inside a signal is refused, as in
        /// Godot (which tells the script to use <c>set_deferred</c>).
        /// </summary>
        public bool Monitoring
        {
            get => _monitoring;
            set
            {
                if (value == _monitoring || _locked) return;
                Space?.ResetPairs(this);   // Godot re-registers the shapes: every pair with this area starts again
                _monitoring = value;
                MonitoredBodies.Clear();
                MonitoredAreas.Clear();
                if (!value) ClearMonitoring();
            }
        }

        /// <summary>Godot <c>monitorable</c>: whether other monitoring areas see this one.</summary>
        public bool Monitorable
        {
            get => _monitorable;
            set
            {
                if (value == _monitorable || _locked) return;
                Space?.ResetPairs(this);
                _monitorable = value;
            }
        }

        /// <summary>Godot <c>get_overlapping_bodies</c>, in the order they entered.</summary>
        public List<GodotCollisionObject2D> GetOverlappingBodies()
        {
            var r = new List<GodotCollisionObject2D>();
            foreach (var e in _bodyMap) if (e.InTree) r.Add(e.Obj);
            return r;
        }

        /// <summary>Godot <c>get_overlapping_areas</c>, in the order they entered.</summary>
        public List<GodotCollisionObject2D> GetOverlappingAreas()
        {
            var r = new List<GodotCollisionObject2D>();
            foreach (var e in _areaMap) if (e.InTree) r.Add(e.Obj);
            return r;
        }

        /// <summary>Godot <c>has_overlapping_bodies</c> and <c>overlaps_body</c>.</summary>
        public bool HasOverlappingBodies() => _bodyMap.Count > 0;
        /// <inheritdoc cref="HasOverlappingBodies"/>
        public bool OverlapsBody(GodotCollisionObject2D o) => Find(_bodyMap, o) >= 0;

        /// <summary>Godot <c>GodotArea2D::call_queries</c>: hands the counted changes to the node, oldest first, then forgets them.</summary>
        internal void CallQueries()
        {
            if (_monitoring && MonitoredBodies.Count > 0)
                foreach (var (key, state) in MonitoredBodies.Drain())
                    if (state != 0) Inout(_bodyMap, state > 0, key.Obj, key.ObjShape, key.SelfShape, BodyEntered, BodyExited);
            if (_monitoring && MonitoredAreas.Count > 0)
                foreach (var (key, state) in MonitoredAreas.Drain())
                    if (state != 0) Inout(_areaMap, state > 0, key.Obj, key.ObjShape, key.SelfShape, AreaEntered, AreaExited);
        }

        /// <summary>Godot <c>Area2D::_body_inout</c> / <c>_area_inout</c>: counts shapes per object; the first shape in enters, the last out exits.</summary>
        private void Inout(List<NodeEntry> map, bool added, GodotCollisionObject2D obj, int objShape, int selfShape,
            Action<GodotCollisionObject2D>? entered, Action<GodotCollisionObject2D>? exited)
        {
            int i = Find(map, obj);
            if (!added && i < 0) return;   // already gone (it left the tree)
            _locked = true;
            try
            {
                if (added)
                {
                    if (i < 0)
                    {
                        map.Add(new NodeEntry(obj) { InTree = obj.InSpace });
                        i = map.Count - 1;
                        if (map[i].InTree) entered?.Invoke(obj);
                    }
                    map[i].Rc++;
                    map[i].Shapes.Add((objShape, selfShape));
                }
                else
                {
                    var e = map[i];
                    e.Rc--;
                    e.Shapes.Remove((objShape, selfShape));
                    if (e.Rc == 0)
                    {
                        map.RemoveAt(i);
                        if (e.InTree) exited?.Invoke(obj);
                    }
                }
            }
            finally { _locked = false; }
        }

        /// <summary>Godot <c>Area2D::_clear_monitoring</c>: forgets everything inside, emitting each exit (bodies, then areas).</summary>
        internal void ClearMonitoring()
        {
            var bodies = _bodyMap.ToArray();
            var areas = _areaMap.ToArray();
            _bodyMap.Clear();
            _areaMap.Clear();
            foreach (var e in bodies) if (e.InTree) BodyExited?.Invoke(e.Obj);
            foreach (var e in areas) if (e.InTree) AreaExited?.Invoke(e.Obj);
        }

        /// <summary>Godot <c>_body_exit_tree</c> / <c>_area_exit_tree</c>: an object inside left the tree, so its exit is emitted now.</summary>
        internal void ObjectLeftTree(GodotCollisionObject2D o)
        {
            int i = Find(_bodyMap, o);
            if (i >= 0 && _bodyMap[i].InTree) { _bodyMap[i].InTree = false; BodyExited?.Invoke(o); }
            i = Find(_areaMap, o);
            if (i >= 0 && _areaMap[i].InTree) { _areaMap[i].InTree = false; AreaExited?.Invoke(o); }
        }

        private static int Find(List<NodeEntry> map, GodotCollisionObject2D o)
        {
            for (int i = 0; i < map.Count; i++) if (map[i].Obj == o) return i;
            return -1;
        }

        /// <summary>The node's record of one object inside (Godot <c>BodyState</c> / <c>AreaState</c>).</summary>
        private sealed class NodeEntry
        {
            public readonly GodotCollisionObject2D Obj;
            public int Rc;
            public bool InTree;
            public readonly List<(int objShape, int selfShape)> Shapes = new List<(int, int)>();
            public NodeEntry(GodotCollisionObject2D o) { Obj = o; }
        }
    }

    /// <summary>One monitored shape pair, as Godot's <c>BodyKey</c>: the other object, its shape and this area's shape.</summary>
    internal readonly struct PairKey : IEquatable<PairKey>
    {
        public readonly GodotCollisionObject2D Obj;
        public readonly int ObjShape, SelfShape;
        public PairKey(GodotCollisionObject2D o, int objShape, int selfShape) { Obj = o; ObjShape = objShape; SelfShape = selfShape; }
        public bool Equals(PairKey k) => k.Obj == Obj && k.ObjShape == ObjShape && k.SelfShape == SelfShape;
        public override bool Equals(object? o) => o is PairKey k && Equals(k);
        public override int GetHashCode() => HashCode.Combine(Obj, ObjShape, SelfShape);
    }

    /// <summary>
    /// Godot's monitored map (<c>HashMap&lt;BodyKey, BodyState&gt;</c>): a counter per key, kept in insertion order (Godot's
    /// HashMap iterates in insertion order), so an enter and an exit in the same step cancel out.
    /// </summary>
    internal sealed class OrderedCounts
    {
        private readonly List<PairKey> _order = new List<PairKey>();
        private readonly Dictionary<PairKey, int> _state = new Dictionary<PairKey, int>();

        public int Count => _order.Count;

        public void Add(PairKey k, int delta)
        {
            if (!_state.TryGetValue(k, out int s)) _order.Add(k);
            _state[k] = s + delta;
        }

        public void Clear() { _order.Clear(); _state.Clear(); }

        /// <summary>Every entry in order, then empty.</summary>
        public List<(PairKey key, int state)> Drain()
        {
            var r = new List<(PairKey, int)>(_order.Count);
            foreach (var k in _order) r.Add((k, _state[k]));
            Clear();
            return r;
        }
    }

    public sealed partial class GodotPhysicsSpace2D
    {
        /// <summary>Godot <c>INTERSECTION_QUERY_MAX</c>-free default for <c>intersect_shape</c>'s <c>max_results</c>.</summary>
        public const int DefaultMaxResults = 32;

        /// <summary>Whether each directed area pair (area shape, other object shape) is touching (Godot's <c>colliding</c> per pair).</summary>
        private readonly Dictionary<(GodotAreaObject2D area, int areaShape, GodotCollisionObject2D other, int otherShape), bool> _pairs =
            new Dictionary<(GodotAreaObject2D, int, GodotCollisionObject2D, int), bool>();
        private readonly List<GodotCollisionObject2D> _stateQueries = new List<GodotCollisionObject2D>();
        private readonly List<GodotAreaObject2D> _monitorQueries = new List<GodotAreaObject2D>();

        /// <summary>Godot's <c>SceneTree::flush_transform_notifications</c>: node moves reach the server.</summary>
        public void FlushTransforms()
        {
            foreach (var o in _objects) o.ApplyQueued();
        }

        /// <summary>
        /// Godot <c>GodotStep2D::step</c> for this game's objects: kinematic bodies turn their pending move into a
        /// velocity (<c>integrate_forces</c>), area pairs are tested with every body where it was before this step
        /// (<c>setup</c>/<c>pre_solve</c> of the area pairs), then kinematic bodies take their new transforms
        /// (<c>integrate_velocities</c>) and stop when their velocity is zero.
        /// </summary>
        /// <param name="delta">The step in seconds, already narrowed to float as Godot's <c>real_t</c>.</param>
        public void Step(float delta)
        {
            LastStep = delta;
            foreach (var o in _objects)
            {
                if (o.IsArea || o.Mode != GodotBodyMode.Kinematic || !o.Active) continue;
                GVector2 motion = o.NewTransform.Origin - o.Transform.Origin;
                o.LinearVelocity = o.ConstantLinearVelocity + motion / delta;
            }

            UpdateAreaPairs();

            foreach (var o in _objects)
            {
                if (o.IsArea || o.Mode != GodotBodyMode.Kinematic || !o.Active) continue;
                if (o.StateSyncCallback != null && !_stateQueries.Contains(o)) _stateQueries.Add(o);
                o.Transform = o.NewTransform;
                if (o.LinearVelocity == GVector2.Zero) o.Active = false;
            }
        }

        /// <summary>
        /// Godot <c>GodotSpace2D::call_queries</c>, run at the start of a tick: first the state callbacks of bodies the
        /// step moved (AnimatableBody2D shows its new place), then each area's entered and exited signals.
        /// </summary>
        public void FlushQueries()
        {
            var states = _stateQueries.ToArray();
            _stateQueries.Clear();
            foreach (var o in states) o.StateSyncCallback?.Invoke(o);
            while (_monitorQueries.Count > 0)
            {
                var a = _monitorQueries[0];
                _monitorQueries.RemoveAt(0);
                a.InQueryList = false;
                a.CallQueries();
            }
        }

        /// <summary>
        /// The box Godot's broadphase pairs with: the shape's box grown by 5% of its mean side
        /// (<c>GodotCollisionObject2D::_update_shapes</c>), so shapes that only touch still become a pair and the SAT
        /// <c>solve</c>, which counts touching as overlapping, decides. A tight, strict box test would miss exact touches.
        /// </summary>
        private static GRect2 BroadphaseBox(GRect2 r) => r.Grow((float)((float)(r.Size.X + r.Size.Y) * 0.5f * 0.05f));

        /// <summary>
        /// Tests every area shape against every other object's shapes, in registration order, and records changes.
        /// Godot only re-tests pairs where something moved, which gives the same answers; pairs whose boxes stop
        /// overlapping are destroyed there and simply test false here.
        /// </summary>
        private void UpdateAreaPairs()
        {
            foreach (var o in _objects)
            {
                if (o is not GodotAreaObject2D area) continue;
                for (int ai = 0; ai < area.Shapes.Count; ai++)
                {
                    if (area.Shapes[ai].Disabled) continue;
                    GodotShape2D aShape = area.Shapes[ai].Shape;
                    GTransform2D aXf = area.Transform * area.Shapes[ai].Transform;
                    GRect2 aBox = BroadphaseBox(area.ShapeAabb(ai, area.Transform));
                    foreach (var other in _objects)
                    {
                        if (other == area) continue;
                        for (int oi = 0; oi < other.Shapes.Count; oi++)
                        {
                            if (other.Shapes[oi].Disabled) continue;
                            var key = (area, ai, other, oi);
                            _pairs.TryGetValue(key, out bool colliding);
                            bool result = false;
                            if (area.CollidesWith(other) && BroadphaseBox(other.ShapeAabb(oi, other.Transform)).Intersects(aBox))
                            {
                                GTransform2D oXf = other.Transform * other.Shapes[oi].Transform;
                                // Godot passes the body (or the first area of the pair) as shape A; the yes/no answer is the same.
                                result = GodotCollisionSolver2D.Solve(other.Shapes[oi].Shape, oXf, GVector2.Zero, aShape, aXf, GVector2.Zero, null, null);
                            }
                            if (result == colliding) continue;
                            if (result) _pairs[key] = true; else _pairs.Remove(key);
                            if (!area.Monitoring) continue;
                            if (other is GodotAreaObject2D otherArea)
                            {
                                if (!otherArea.Monitorable) continue;
                                area.MonitoredAreas.Add(new PairKey(other, oi, ai), result ? 1 : -1);
                            }
                            else area.MonitoredBodies.Add(new PairKey(other, oi, ai), result ? 1 : -1);
                            QueueMonitor(area);
                        }
                    }
                }
            }
        }

        private void QueueMonitor(GodotAreaObject2D a)
        {
            if (a.InQueryList) return;
            a.InQueryList = true;
            _monitorQueries.Add(a);
        }

        /// <summary>
        /// Destroys every pair with <paramref name="area"/> (Godot re-registers its shapes on a monitoring or monitorable
        /// change). As in the pair destructors, a monitoring side that was touching counts an exit.
        /// </summary>
        internal void ResetPairs(GodotAreaObject2D area)
        {
            var keys = new List<(GodotAreaObject2D area, int areaShape, GodotCollisionObject2D other, int otherShape)>();
            foreach (var k in _pairs.Keys) if (k.area == area || k.other == area) keys.Add(k);
            foreach (var k in keys)
            {
                _pairs.Remove(k);
                if (!k.area.Monitoring) continue;
                if (k.other is GodotAreaObject2D oa)
                {
                    if (!oa.Monitorable) continue;
                    k.area.MonitoredAreas.Add(new PairKey(k.other, k.otherShape, k.areaShape), -1);
                }
                else k.area.MonitoredBodies.Add(new PairKey(k.other, k.otherShape, k.areaShape), -1);
                QueueMonitor(k.area);
            }
        }

        /// <summary>An object left the space: areas holding it emit its exit now, its pairs end, its queued signals go.</summary>
        private void OnRemoved(GodotCollisionObject2D o)
        {
            foreach (var other in _objects)
                if (other is GodotAreaObject2D a) a.ObjectLeftTree(o);
            if (o is GodotAreaObject2D self)
            {
                ResetPairs(self);
                self.MonitoredBodies.Clear();
                self.MonitoredAreas.Clear();
                if (self.InQueryList) { _monitorQueries.Remove(self); self.InQueryList = false; }
                self.ClearMonitoring();
                self.Space = null;
            }
            var keys = new List<(GodotAreaObject2D area, int areaShape, GodotCollisionObject2D other, int otherShape)>();
            foreach (var k in _pairs.Keys) if (k.other == o) keys.Add(k);
            foreach (var k in keys)
            {
                _pairs.Remove(k);
                if (!k.area.Monitoring) continue;
                if (o is GodotAreaObject2D) k.area.MonitoredAreas.Add(new PairKey(o, k.otherShape, k.areaShape), -1);
                else k.area.MonitoredBodies.Add(new PairKey(o, k.otherShape, k.areaShape), -1);
                QueueMonitor(k.area);
            }
            _stateQueries.Remove(o);
        }

        private static bool CanCollideWith(GodotCollisionObject2D o, uint mask, bool bodies, bool areas) =>
            (o.CollisionLayer & mask) != 0 && (o.IsArea ? areas : bodies);

        /// <summary>
        /// Godot <c>intersect_ray</c>: the nearest shape the segment enters. A shape that contains the start is skipped,
        /// or, with <paramref name="hitFromInside"/>, returned at once with a zero normal.
        /// </summary>
        public bool IntersectRay(GVector2 from, GVector2 to, uint mask, out GodotRayResult result, bool collideWithBodies = true,
            bool collideWithAreas = false, bool hitFromInside = false, ICollection<GodotCollisionObject2D>? exclude = null)
        {
            result = default;
            GVector2 dir = (to - from).Normalized();
            bool collided = false;
            float minD = 1e10f;
            foreach (var o in _objects)
            {
                if (!CanCollideWith(o, mask, collideWithBodies, collideWithAreas)) continue;
                if (exclude != null && exclude.Contains(o)) continue;
                for (int i = 0; i < o.Shapes.Count; i++)
                {
                    if (o.Shapes[i].Disabled) continue;
                    GTransform2D invXf = o.Shapes[i].Transform.AffineInverse() * o.Transform.AffineInverse();
                    GVector2 localFrom = invXf.Xform(from), localTo = invXf.Xform(to);
                    GodotShape2D shape = o.Shapes[i].Shape;
                    if (shape.ContainsPoint(localFrom))
                    {
                        if (!hitFromInside) continue;
                        result = new GodotRayResult { Position = from, Normal = GVector2.Zero, Collider = o, Shape = i };
                        return true;
                    }
                    if (shape.IntersectSegment(localFrom, localTo, out GVector2 point, out GVector2 normal))
                    {
                        point = (o.Transform * o.Shapes[i].Transform).Xform(point);
                        float ld = dir.Dot(point);
                        if (ld < minD)
                        {
                            minD = ld;
                            result = new GodotRayResult { Position = point, Normal = invXf.BasisXformInv(normal).Normalized(), Collider = o, Shape = i };
                            collided = true;
                        }
                    }
                }
            }
            return collided;
        }

        /// <summary>
        /// Godot <c>intersect_shape</c>: the shapes that <paramref name="shape"/> at <paramref name="xf"/> (moving by
        /// <paramref name="motion"/>, grown by <paramref name="margin"/>) touches, at most <paramref name="maxResults"/>,
        /// in candidate order (registration order here; Godot's BVH order, which the game never depends on).
        /// </summary>
        public List<(GodotCollisionObject2D obj, int shape)> IntersectShape(GodotShape2D shape, GTransform2D xf, uint mask,
            bool collideWithBodies = true, bool collideWithAreas = false, ICollection<GodotCollisionObject2D>? exclude = null,
            int maxResults = DefaultMaxResults, GVector2 motion = default, float margin = 0f)
        {
            var results = new List<(GodotCollisionObject2D, int)>();
            if (maxResults <= 0) return results;
            GRect2 aabb = xf.Xform(shape.Aabb);
            aabb = aabb.Merge(new GRect2(aabb.Position + motion, aabb.Size)).Grow(margin);
            foreach (var o in _objects)
            {
                if (!CanCollideWith(o, mask, collideWithBodies, collideWithAreas)) continue;
                if (exclude != null && exclude.Contains(o)) continue;
                for (int i = 0; i < o.Shapes.Count; i++)
                {
                    if (results.Count >= maxResults) return results;
                    if (o.Shapes[i].Disabled || !BroadphaseBox(o.ShapeAabb(i, o.Transform)).Intersects(aabb)) continue;   // loose box, as Godot's BVH: SAT decides
                    if (!GodotCollisionSolver2D.Solve(shape, xf, motion, o.Shapes[i].Shape, o.Transform * o.Shapes[i].Transform, GVector2.Zero, null, null, margin)) continue;
                    results.Add((o, i));
                }
            }
            return results;
        }
    }
}
