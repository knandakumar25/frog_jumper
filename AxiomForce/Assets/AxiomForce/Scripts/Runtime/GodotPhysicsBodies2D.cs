using System;
using System.Collections.Generic;
using AxiomForce.GodotCompat.Physics;
using AxiomForce.Parity;
using UnityEngine;
using CoreCharacter = AxiomForce.GodotCompat.Physics.GodotCharacterBody2D;

namespace AxiomForce
{
    /// <summary>
    /// The game's single Godot physics space (Godot's default 2D world), its per-tick order, and the direct space
    /// state queries (<c>intersect_ray</c>, <c>intersect_shape</c>).
    /// </summary>
    /// <remarks>
    /// Phase 5c. Godot's physics runs in Core (<see cref="GodotPhysicsSpace2D"/>), not in Unity Physics2D, so motion
    /// matches Godot exactly. A Godot physics frame is: flush queries (area signals, AnimatableBody2D sync), the
    /// transform flush, every <c>_physics_process</c>, the transform flush again, then the physics step. Call
    /// <see cref="BeginTick"/> before the tick's scripts and <see cref="EndTick"/> after them. <see cref="Reset"/> gives
    /// tests and scene loads an empty space.
    /// </remarks>
    public static class GodotPhysicsWorld
    {
        /// <summary>Godot's physics step as <c>real_t</c>: 1/60 s computed in double, then narrowed.</summary>
        public static readonly float StepSeconds = (float)(1.0 / 60.0);

        private static GodotPhysicsSpace2D? _space;

        /// <summary>The space (created on first use).</summary>
        public static GodotPhysicsSpace2D Space => _space ??= new GodotPhysicsSpace2D();

        /// <summary>Drops every body: the next use starts an empty space.</summary>
        public static void Reset() => _space = null;

        /// <summary>Start of a physics tick: area signals and platform syncs from the last step, then pending node moves.</summary>
        public static void BeginTick()
        {
            Space.FlushQueries();
            Space.FlushTransforms();
        }

        /// <summary>End of a physics tick: node moves reach the server, then the physics step runs.</summary>
        public static void EndTick()
        {
            Space.FlushTransforms();
            Space.Step(StepSeconds);
        }

        /// <summary>A ray hit as the game reads it (<c>position</c>, <c>normal</c>, <c>collider</c>, <c>shape</c>).</summary>
        public readonly struct RayHit
        {
            /// <summary>Hit point and normal in Godot pixels.</summary>
            public readonly Vector2 Position, Normal;
            /// <summary>The component hit (null for an object with no component).</summary>
            public readonly GodotCollisionNode2D? Collider;
            /// <summary>Shape index.</summary>
            public readonly int Shape;

            internal RayHit(in GodotRayResult r)
            {
                Position = new Vector2(r.Position.X, r.Position.Y);
                Normal = new Vector2(r.Normal.X, r.Normal.Y);
                Collider = r.Collider.Owner as GodotCollisionNode2D;
                Shape = r.Shape;
            }
        }

        /// <summary>Godot <c>intersect_ray</c> (Godot pixels); null when nothing is hit.</summary>
        public static RayHit? IntersectRay(Vector2 from, Vector2 to, uint mask = uint.MaxValue, bool collideWithBodies = true,
            bool collideWithAreas = false, bool hitFromInside = false, IEnumerable<GodotCollisionNode2D>? exclude = null)
        {
            bool hit = Space.IntersectRay(new GVector2(from.x, from.y), new GVector2(to.x, to.y), mask, out var r,
                collideWithBodies, collideWithAreas, hitFromInside, Excluded(exclude));
            return hit ? new RayHit(r) : (RayHit?)null;
        }

        /// <summary>Godot <c>intersect_shape</c>: the components touched by <paramref name="shape"/> at <paramref name="godotTransform"/>.</summary>
        public static List<(GodotCollisionNode2D? collider, int shape)> IntersectShape(GodotShape2D shape, GTransform2D godotTransform,
            uint mask = uint.MaxValue, bool collideWithBodies = true, bool collideWithAreas = false,
            IEnumerable<GodotCollisionNode2D>? exclude = null, int maxResults = GodotPhysicsSpace2D.DefaultMaxResults)
        {
            var list = new List<(GodotCollisionNode2D?, int)>();
            foreach (var (o, s) in Space.IntersectShape(shape, godotTransform, mask, collideWithBodies, collideWithAreas, Excluded(exclude), maxResults))
                list.Add((o.Owner as GodotCollisionNode2D, s));
            return list;
        }

        private static HashSet<GodotCollisionObject2D>? Excluded(IEnumerable<GodotCollisionNode2D>? exclude)
        {
            if (exclude == null) return null;
            var set = new HashSet<GodotCollisionObject2D>();
            foreach (var n in exclude) if (n != null) set.Add(n.Body);
            return set;
        }
    }

    /// <summary>The shape kinds a <see cref="GodotCollisionShape2D"/> can hold (the ones the game uses).</summary>
    public enum GodotShapeKind
    {
        /// <summary><c>RectangleShape2D</c> (<see cref="GodotCollisionShape2D.Size"/>).</summary>
        Rectangle,
        /// <summary><c>CircleShape2D</c> (<see cref="GodotCollisionShape2D.Radius"/>).</summary>
        Circle,
        /// <summary><c>SegmentShape2D</c> (<see cref="GodotCollisionShape2D.A"/> to <see cref="GodotCollisionShape2D.B"/>).</summary>
        Segment,
    }

    /// <summary>
    /// The Unity twin of a Godot <c>CollisionShape2D</c> with its shape resource. Put it on a child of a
    /// <see cref="GodotCollisionNode2D"/>; the object reads it when it is enabled (Godot: when it enters the tree).
    /// </summary>
    /// <remarks>
    /// Phase 5c. All values are Godot pixels. <see cref="Position"/> is the node's own position relative to the object,
    /// held exactly rather than read back from the Unity transform (which stores units and would round).
    /// </remarks>
    public sealed class GodotCollisionShape2D : MonoBehaviour
    {
        /// <summary>Which shape resource this is.</summary>
        public GodotShapeKind Kind = GodotShapeKind.Rectangle;
        /// <summary>Rectangle size (Godot default 20 x 20).</summary>
        public Vector2 Size = new Vector2(20f, 20f);
        /// <summary>Circle radius (Godot default 10).</summary>
        public float Radius = 10f;
        /// <summary>Segment end points.</summary>
        public Vector2 A, B = new Vector2(0f, 10f);
        /// <summary>Position relative to the object, in Godot pixels.</summary>
        public Vector2 Position;
        /// <summary>Godot <c>disabled</c>.</summary>
        public bool Disabled;
        /// <summary>Godot <c>one_way_collision</c> and <c>one_way_collision_margin</c>.</summary>
        public bool OneWayCollision;
        /// <inheritdoc cref="OneWayCollision"/>
        public float OneWayCollisionMargin = 1f;

        /// <summary>The shape resource alone (a new object each call).</summary>
        public GodotShape2D BuildShape() => Kind switch
        {
            GodotShapeKind.Circle => new GodotCircleShape2D(Radius),
            GodotShapeKind.Segment => new GodotSegmentShape2D(new GVector2(A.x, A.y), new GVector2(B.x, B.y)),
            _ => new GodotRectangleShape2D(new GVector2(Size.x, Size.y)),   // the shape takes the full size, as RectangleShape2D.size
        };

        /// <summary>The space's view of this shape.</summary>
        public GodotShapeEntry Build() => new GodotShapeEntry(BuildShape())
        {
            Transform = GTransform2D.Translation(new GVector2(Position.x, Position.y)),
            Disabled = Disabled,
            OneWay = OneWayCollision,
            OneWayMargin = OneWayCollisionMargin,
        };
    }

    /// <summary>
    /// Base of the Unity twins of Godot's collision objects (<c>CollisionObject2D</c>): owns the object the space sees,
    /// keeps its exact Godot transform, and shows it on the Unity transform.
    /// </summary>
    /// <remarks>
    /// Phase 5c. The Godot position, rotation and scale live here in Godot units and are the source of truth; the
    /// Unity transform is written from them. A move made directly on the Unity transform is read back before the next
    /// physics use (<see cref="SyncFromUnity"/>), at the cost of the unit rounding. Configure a new object (position,
    /// layers, shapes) before enabling it, as Godot nodes are configured before <c>add_child</c>: enabling adds it to
    /// the space with that transform at once, while later moves reach the space at the next transform flush.
    /// Objects are expected under a parent at the world origin; a moved parent is taken into account through its Unity
    /// transform.
    /// </remarks>
    public abstract class GodotCollisionNode2D : MonoBehaviour
    {
        private Vector2 _position, _scale = Vector2.one;
        private float _rotation;
        private Vector3 _writtenLocal;
        private Vector3 _writtenWorld;
        /// <summary>Every enabled collision node, so the in-game driver can notice parents that moved.</summary>
        private static readonly HashSet<GodotCollisionNode2D> Live = new HashSet<GodotCollisionNode2D>();

        /// <summary>
        /// Sends every move made on a Unity transform, including a parent's, to the physics world. Godot did this through
        /// transform-changed notifications; a hazard placed after creation would otherwise keep its trigger at the old spot.
        /// </summary>
        public static void SyncAll()
        {
            foreach (var node in Live) node.SyncFromUnity();
        }
        private bool _poseKnown;

        /// <summary>The object the space sees.</summary>
        public abstract GodotCollisionObject2D Body { get; }

        /// <summary>Godot <c>collision_layer</c>.</summary>
        public uint CollisionLayer { get => Body.CollisionLayer; set => Body.CollisionLayer = value; }

        /// <summary>Godot <c>collision_mask</c>.</summary>
        public uint CollisionMask { get => Body.CollisionMask; set => Body.CollisionMask = value; }

        /// <summary>Godot <c>position</c> (local, pixels, Y down).</summary>
        public Vector2 Position
        {
            get { SyncFromUnity(); return _position; }
            set { _position = value; _poseKnown = true; Apply(); }
        }

        /// <summary>Godot <c>rotation</c> (radians, clockwise).</summary>
        public float Rotation
        {
            get { SyncFromUnity(); return _rotation; }
            set { _rotation = value; _poseKnown = true; Apply(); }
        }

        /// <summary>Godot <c>scale</c>.</summary>
        public Vector2 Scale
        {
            get => _scale;
            set { _scale = value; _poseKnown = true; Apply(); }
        }

        /// <summary>Godot <c>global_position</c> (the node's, which can differ from the server's until the next flush).</summary>
        public Vector2 GlobalPosition
        {
            get { SyncFromUnity(); var o = GlobalTransform().Origin; return new Vector2(o.X, o.Y); }
        }

        /// <summary>
        /// The node's exact global transform in Godot pixels (no Unity unit rounding), for children that need the exact
        /// pose, such as a <see cref="GodotCamera2D"/> following a player.
        /// </summary>
        public GTransform2D GodotGlobalTransform
        {
            get { SyncFromUnity(); return GlobalTransform(); }
        }

        /// <summary>Reads the shapes from the children and adds the object to the space at its current transform.</summary>
        protected virtual void OnEnable()
        {
            if (!_poseKnown)
            {
                // Placed in the scene, not in code: take the start pose from the Unity transform.
                Vector3 lp = transform.localPosition;
                var g = GodotSpace.PointToGodot(lp.x, lp.y);
                _position = new Vector2(g.X, g.Y);
                _rotation = -transform.localEulerAngles.z * Mathf.Deg2Rad;
                _scale = new Vector2(transform.localScale.x, transform.localScale.y);
                _poseKnown = true;
            }
            Body.Owner = this;
            RebuildShapes();
            Apply();
            GodotPhysicsWorld.Space.Add(Body);
            Live.Add(this);
        }

        /// <summary>Takes the object out of the space (Godot: leaving the tree).</summary>
        protected virtual void OnDisable()
        {
            Live.Remove(this);
            GodotPhysicsWorld.Space.Remove(Body);
        }

        /// <summary>Re-reads the <see cref="GodotCollisionShape2D"/> children (call after adding or changing shapes).</summary>
        public void RebuildShapes()
        {
            Body.Shapes.Clear();
            var found = new List<GodotCollisionShape2D>();
            GetComponentsInChildren(true, found);
            foreach (var s in found) Body.Shapes.Add(s.Build());
        }

        /// <summary>Picks up a move made directly on the Unity transform since the last write.</summary>
        public void SyncFromUnity()
        {
            if (!_poseKnown) return;
            if (transform.localPosition == _writtenLocal)
            {
                if (transform.position != _writtenWorld) Apply();   // a parent moved
                return;
            }
            Vector3 lp = transform.localPosition;
            var g = GodotSpace.PointToGodot(lp.x, lp.y);
            _position = new Vector2(g.X, g.Y);
            Apply();
        }

        /// <summary>The node's global transform in Godot pixels.</summary>
        protected GTransform2D GlobalTransform()
        {
            GTransform2D local = _rotation == 0f && _scale == Vector2.one
                ? GTransform2D.Translation(new GVector2(_position.x, _position.y))   // exact basis, as Godot keeps it
                : GTransform2D.From(_rotation, new GVector2(_scale.x, _scale.y), new GVector2(_position.x, _position.y));
            return ParentTransform() * local;
        }

        /// <summary>Sends a node move to the space. Default: queued until the transform flush (Godot <c>NOTIFICATION_TRANSFORM_CHANGED</c>).</summary>
        protected virtual void PushGlobal(GTransform2D global) => Body.QueueTransform(global);

        /// <summary>Recomputes the global transform, sends it to the space and shows it.</summary>
        private void Apply()
        {
            PushGlobal(GlobalTransform());
            WriteUnity();
        }

        /// <summary>Shows a global position decided by the physics (a slide, a platform sync) without sending it back.</summary>
        protected void ShowGlobal(GVector2 godotGlobal)
        {
            GVector2 local = ParentTransform().AffineInverse().Xform(godotGlobal);
            _position = new Vector2(local.X, local.Y);
            WriteUnity();
        }

        private void WriteUnity()
        {
            Vector3 u = GodotSpace.ToUnity(_position);
            transform.localPosition = new Vector3(u.x, u.y, transform.localPosition.z);
            transform.localRotation = Quaternion.Euler(0f, 0f, -_rotation * Mathf.Rad2Deg);
            transform.localScale = new Vector3(_scale.x, _scale.y, 1f);
            _writtenLocal = transform.localPosition;
            _writtenWorld = transform.position;
        }

        /// <summary>The parent's global transform in Godot pixels (identity for a parent at the world origin).</summary>
        private GTransform2D ParentTransform()
        {
            Transform? p = transform.parent;
            if (p == null || (p.position == Vector3.zero && p.rotation == Quaternion.identity && p.lossyScale == Vector3.one))
                return GTransform2D.Identity;
            Matrix4x4 m = p.localToWorldMatrix;
            // Unity units (Y up) to Godot pixels (Y down): flip Y on both sides of the basis, scale the origin.
            var x = new GVector2(m.m00, -m.m10);
            var y = new GVector2(-m.m01, m.m11);
            var o = GodotSpace.PointToGodot(m.m03, m.m13);
            return new GTransform2D(x, y, new GVector2(o.X, o.Y));
        }
    }

    /// <summary>The Unity twin of a Godot <c>StaticBody2D</c>: shapes that do not move on their own.</summary>
    /// <remarks>Phase 5c. <see cref="ConstantLinearVelocity"/> is reported to bodies standing on it, as in Godot.</remarks>
    public sealed class GodotStaticBody2D : GodotCollisionNode2D
    {
        private readonly GodotCollisionObject2D _body = new GodotCollisionObject2D { Mode = GodotBodyMode.Static };

        /// <inheritdoc />
        public override GodotCollisionObject2D Body => _body;

        /// <summary>Godot <c>constant_linear_velocity</c> (for a static body, also its reported velocity).</summary>
        public Vector2 ConstantLinearVelocity
        {
            get => new Vector2(_body.ConstantLinearVelocity.X, _body.ConstantLinearVelocity.Y);
            set => _body.LinearVelocity = _body.ConstantLinearVelocity = new GVector2(value.x, value.y);
        }
    }

    /// <summary>
    /// The Unity twin of a Godot <c>AnimatableBody2D</c>: a kinematic body moved by setting its position, whose
    /// velocity (from the move) carries bodies standing on it. With <see cref="SyncToPhysics"/> (Godot's default), a
    /// move is sent to the physics at once but the node keeps showing the last physics position until the next tick's
    /// sync, exactly as Godot's node does.
    /// </summary>
    /// <remarks>Phase 5c. Used by the palace moving platform.</remarks>
    public sealed class GodotAnimatableBody2D : GodotCollisionNode2D
    {
        private readonly GodotCollisionObject2D _body = new GodotCollisionObject2D { Mode = GodotBodyMode.Kinematic };
        private GTransform2D _lastValid;
        private bool _inSpace;

        /// <summary>Godot <c>sync_to_physics</c> (default true).</summary>
        public bool SyncToPhysics = true;

        /// <inheritdoc />
        public override GodotCollisionObject2D Body => _body;

        /// <summary>Godot <c>constant_linear_velocity</c>.</summary>
        public Vector2 ConstantLinearVelocity
        {
            get => new Vector2(_body.ConstantLinearVelocity.X, _body.ConstantLinearVelocity.Y);
            set => _body.LinearVelocity = _body.ConstantLinearVelocity = new GVector2(value.x, value.y);
        }

        /// <inheritdoc />
        protected override void OnEnable()
        {
            _inSpace = false;
            _body.StateSyncCallback = OnStateSync;
            base.OnEnable();
            _lastValid = _body.Transform;
            _inSpace = true;
        }

        /// <inheritdoc />
        protected override void OnDisable()
        {
            _inSpace = false;
            base.OnDisable();
        }

        /// <summary>
        /// With sync: Godot's <c>NOTIFICATION_LOCAL_TRANSFORM_CHANGED</c> sends the new transform to the physics as a
        /// pending move, then puts the node back where the physics last had it. Without sync: an ordinary queued move.
        /// </summary>
        protected override void PushGlobal(GTransform2D global)
        {
            if (!SyncToPhysics || !_inSpace)
            {
                base.PushGlobal(global);
                return;
            }
            _body.SetTransform(global);
            // Back to where the physics last had it; Apply writes the Unity transform from this afterwards.
            ShowGlobal(_lastValid.Origin);
        }

        private void OnStateSync(GodotCollisionObject2D o)
        {
            _lastValid = o.Transform;
            ShowGlobal(o.Transform.Origin);
        }
    }

    /// <summary>
    /// The Unity twin of a Godot <c>Area2D</c>: <c>monitoring</c>, <c>monitorable</c>, the entered and exited signals
    /// (raised at the start of the tick after the overlap began or ended, as in Godot) and the overlap lists.
    /// </summary>
    /// <remarks>Phase 5c. Signals pass the other object's component (null for an object without one).</remarks>
    public sealed class GodotArea2D : GodotCollisionNode2D
    {
        private readonly GodotAreaObject2D _area = new GodotAreaObject2D();

        /// <summary>Godot <c>body_entered</c>, <c>body_exited</c>, <c>area_entered</c>, <c>area_exited</c>.</summary>
        public event Action<GodotCollisionNode2D?>? BodyEntered, BodyExited, AreaEntered, AreaExited;

        /// <inheritdoc />
        public override GodotCollisionObject2D Body => _area;

        /// <summary>The Core area (overlap lists, signals).</summary>
        public GodotAreaObject2D Area => _area;

        /// <summary>Godot <c>monitoring</c> and <c>monitorable</c>.</summary>
        public bool Monitoring { get => _area.Monitoring; set => _area.Monitoring = value; }
        /// <inheritdoc cref="Monitoring"/>
        public bool Monitorable { get => _area.Monitorable; set => _area.Monitorable = value; }

        private void Awake()
        {
            _area.BodyEntered += o => BodyEntered?.Invoke(o.Owner as GodotCollisionNode2D);
            _area.BodyExited += o => BodyExited?.Invoke(o.Owner as GodotCollisionNode2D);
            _area.AreaEntered += o => AreaEntered?.Invoke(o.Owner as GodotCollisionNode2D);
            _area.AreaExited += o => AreaExited?.Invoke(o.Owner as GodotCollisionNode2D);
        }

        /// <summary>Godot <c>get_overlapping_bodies</c> and <c>get_overlapping_areas</c>.</summary>
        public List<GodotCollisionNode2D?> GetOverlappingBodies() => Owners(_area.GetOverlappingBodies());
        /// <inheritdoc cref="GetOverlappingBodies"/>
        public List<GodotCollisionNode2D?> GetOverlappingAreas() => Owners(_area.GetOverlappingAreas());

        private static List<GodotCollisionNode2D?> Owners(List<GodotCollisionObject2D> list)
        {
            var r = new List<GodotCollisionNode2D?>(list.Count);
            foreach (var o in list) r.Add(o.Owner as GodotCollisionNode2D);
            return r;
        }
    }

    /// <summary>
    /// The Unity twin of a Godot <c>CharacterBody2D</c>: <c>velocity</c>, <c>move_and_slide</c>,
    /// <c>move_and_collide</c> and the floor, wall and ceiling queries, through Godot's own algorithm in Core.
    /// </summary>
    /// <remarks>
    /// Phase 5c. Call <see cref="MoveAndSlide"/> from the fixed 60 Hz tick, as Godot scripts call it from
    /// <c>_physics_process</c>. Properties are named as in Godot's C# API.
    /// </remarks>
    public sealed class GodotCharacterBody2D : GodotCollisionNode2D
    {
        /// <summary>Godot's physics step (1/60 s), used when no delta is given.</summary>
        public const double PhysicsDelta = 1.0 / 60.0;

        private CoreCharacter? _core;

        /// <summary>The Core motion code (created on first use, in <see cref="GodotPhysicsWorld.Space"/>).</summary>
        public CoreCharacter Core => _core ??= new CoreCharacter(GodotPhysicsWorld.Space);

        /// <inheritdoc />
        public override GodotCollisionObject2D Body => Core.Body;

        /// <summary>The node transform lives in Core (move_and_slide reads and writes it); the server hears at the flush.</summary>
        protected override void PushGlobal(GTransform2D global) => Core.NodeTransform = global;

        /// <summary>Godot <c>velocity</c> (pixels per second).</summary>
        public Vector2 Velocity
        {
            get => new Vector2(Core.Velocity.X, Core.Velocity.Y);
            set => Core.Velocity = new GVector2(value.x, value.y);
        }

        /// <summary>Godot <c>motion_mode</c>.</summary>
        public GodotMotionMode MotionMode { get => Core.MotionMode; set => Core.MotionMode = value; }
        /// <summary>Godot <c>floor_block_on_wall</c>.</summary>
        public bool FloorBlockOnWall { get => Core.FloorBlockOnWall; set => Core.FloorBlockOnWall = value; }
        /// <summary>Godot <c>floor_stop_on_slope</c>.</summary>
        public bool FloorStopOnSlope { get => Core.FloorStopOnSlope; set => Core.FloorStopOnSlope = value; }
        /// <summary>Godot <c>floor_constant_speed</c>.</summary>
        public bool FloorConstantSpeed { get => Core.FloorConstantSpeed; set => Core.FloorConstantSpeed = value; }
        /// <summary>Godot <c>floor_snap_length</c>.</summary>
        public float FloorSnapLength { get => Core.FloorSnapLength; set => Core.FloorSnapLength = value; }
        /// <summary>Godot <c>floor_max_angle</c> (radians).</summary>
        public float FloorMaxAngle { get => Core.FloorMaxAngle; set => Core.FloorMaxAngle = value; }
        /// <summary>Godot <c>up_direction</c>.</summary>
        public Vector2 UpDirection
        {
            get => new Vector2(Core.UpDirection.X, Core.UpDirection.Y);
            set => Core.UpDirection = new GVector2(value.x, value.y);
        }

        /// <summary>Godot <c>is_on_floor</c>, <c>is_on_wall</c>, <c>is_on_ceiling</c>.</summary>
        public bool IsOnFloor() => Core.IsOnFloor;
        /// <inheritdoc cref="IsOnFloor"/>
        public bool IsOnWall() => Core.IsOnWall;
        /// <inheritdoc cref="IsOnFloor"/>
        public bool IsOnCeiling() => Core.IsOnCeiling;
        /// <summary>Godot <c>get_wall_normal</c>, <c>get_floor_normal</c>, <c>get_platform_velocity</c>.</summary>
        public Vector2 GetWallNormal() => new Vector2(Core.WallNormal.X, Core.WallNormal.Y);
        /// <inheritdoc cref="GetWallNormal"/>
        public Vector2 GetFloorNormal() => new Vector2(Core.FloorNormal.X, Core.FloorNormal.Y);
        /// <inheritdoc cref="GetWallNormal"/>
        public Vector2 GetPlatformVelocity() => new Vector2(Core.PlatformVelocity.X, Core.PlatformVelocity.Y);
        /// <summary>Godot <c>get_slide_collision_count</c>; the collisions are in <see cref="SlideCollisions"/>.</summary>
        public int GetSlideCollisionCount() => Core.SlideCollisions.Count;
        /// <summary>The last <see cref="MoveAndSlide"/>'s collisions (Godot <c>get_slide_collision</c>).</summary>
        public IReadOnlyList<GodotMotionResult> SlideCollisions => Core.SlideCollisions;

        /// <summary>Godot <c>move_and_slide</c>: moves by <see cref="Velocity"/> over one physics step; true when anything was hit.</summary>
        public bool MoveAndSlide(double delta = PhysicsDelta)
        {
            SyncFromUnity();
            bool hit = Core.MoveAndSlide(delta);
            ShowGlobal(Core.Position);
            return hit;
        }

        /// <summary>Godot <c>move_and_collide</c>: the collision, or null.</summary>
        public GodotMotionResult? MoveAndCollide(Vector2 motion, bool testOnly = false, float safeMargin = 0.08f, bool recoveryAsCollision = false)
        {
            SyncFromUnity();
            var r = Core.MoveAndCollide(new GVector2(motion.x, motion.y), testOnly, safeMargin, recoveryAsCollision);
            if (!testOnly) ShowGlobal(Core.Position);
            return r;
        }

        /// <summary>Godot <c>test_move</c> from the current global transform.</summary>
        public bool TestMove(Vector2 motion, float safeMargin = 0.08f)
        {
            SyncFromUnity();
            return Core.TestMove(Core.NodeTransform, new GVector2(motion.x, motion.y), out _, safeMargin);
        }
    }
}
