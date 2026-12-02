using System;
using System.Collections.Generic;

namespace AxiomForce.GodotCompat.Physics
{
    /// <summary>Godot <c>PhysicsServer2D::BodyMode</c> as the game uses it.</summary>
    public enum GodotBodyMode
    {
        /// <summary><c>StaticBody2D</c>.</summary>
        Static,
        /// <summary><c>AnimatableBody2D</c> and <c>CharacterBody2D</c> (moved by code).</summary>
        Kinematic,
    }

    /// <summary>One shape of a collision object (a <c>CollisionShape2D</c>, or a shape added in code).</summary>
    public sealed class GodotShapeEntry
    {
        /// <summary>The shape.</summary>
        public GodotShape2D Shape;
        /// <summary>The shape's transform relative to its object (the <c>CollisionShape2D</c>'s own position).</summary>
        public GTransform2D Transform = GTransform2D.Identity;
        /// <summary><c>disabled</c>.</summary>
        public bool Disabled;
        /// <summary><c>one_way_collision</c>.</summary>
        public bool OneWay;
        /// <summary><c>one_way_collision_margin</c> (Godot default 1).</summary>
        public float OneWayMargin = 1f;
        /// <summary><c>one_way_collision_direction</c> in the shape's space (Godot default down, (0, 1)).</summary>
        public GVector2 OneWayDirection = new GVector2(0f, 1f);

        /// <summary>Creates an entry.</summary>
        public GodotShapeEntry(GodotShape2D shape) { Shape = shape; }
    }

    /// <summary>
    /// A Godot physics object as the space sees it (<c>GodotCollisionObject2D</c> / <c>GodotBody2D</c>): the server's
    /// transform, shapes, collision layer and mask, exceptions, and the velocity a moving platform reports.
    /// </summary>
    /// <remarks>
    /// Godot keeps two transforms: the node's and the server's. A node move reaches the server only at the scene
    /// tree's transform flush (<see cref="QueueTransform"/>, applied by <see cref="GodotPhysicsSpace2D.FlushTransforms"/>).
    /// A kinematic body (CharacterBody2D, AnimatableBody2D) then only records the new transform as pending; the physics
    /// step turns the difference into its linear velocity and moves it. Static bodies and areas move at once.
    /// </remarks>
    public class GodotCollisionObject2D
    {
        /// <summary>The server's global transform (Godot pixels): what other bodies, areas and queries see.</summary>
        public GTransform2D Transform = GTransform2D.Identity;
        /// <summary>Shapes in order (their index is Godot's shape index).</summary>
        public readonly List<GodotShapeEntry> Shapes = new List<GodotShapeEntry>();
        /// <summary><c>collision_layer</c> (Godot default 1).</summary>
        public uint CollisionLayer = 1;
        /// <summary><c>collision_mask</c> (Godot default 1).</summary>
        public uint CollisionMask = 1;
        /// <summary>Body mode (ignored for areas).</summary>
        public GodotBodyMode Mode;
        /// <summary>Linear velocity in pixels per second, reported as <c>collider_velocity</c>. Kinematic bodies get it from the step.</summary>
        public GVector2 LinearVelocity;
        /// <summary><c>constant_linear_velocity</c>: added to a kinematic body's computed velocity (and the whole velocity of a static body).</summary>
        public GVector2 ConstantLinearVelocity;
        /// <summary>True for a <c>CharacterBody2D</c> (its velocity is never applied to a body touching its side).</summary>
        public bool IsCharacter;
        /// <summary><c>collision_priority</c> (Godot default 1).</summary>
        public float CollisionPriority = 1f;
        /// <summary>Bodies this one ignores (<c>add_collision_exception_with</c>).</summary>
        public readonly HashSet<GodotCollisionObject2D> Exceptions = new HashSet<GodotCollisionObject2D>();
        /// <summary>The node that owns this body (Godot's <c>collider</c> / instance id), for callers to identify hits.</summary>
        public object? Owner;
        /// <summary>
        /// Godot <c>body_set_state_sync_callback</c>: called by <see cref="GodotPhysicsSpace2D.FlushQueries"/> after a
        /// step moved this body (AnimatableBody2D with <c>sync_to_physics</c> uses it to show the new transform).
        /// </summary>
        public Action<GodotCollisionObject2D>? StateSyncCallback;

        /// <summary>True for an Area2D (<see cref="GodotAreaObject2D"/>).</summary>
        public virtual bool IsArea => false;

        internal GTransform2D NewTransform = GTransform2D.Identity;
        internal bool Active, FirstTimeKinematic = true, InSpace;
        private GTransform2D _queued;
        private bool _hasQueued;

        /// <summary>Godot <c>collides_with</c>: this body's mask against the other's layer.</summary>
        public bool CollidesWith(GodotCollisionObject2D other) => (other.CollisionLayer & CollisionMask) != 0;

        /// <summary>Godot <c>has_exception</c>.</summary>
        public bool HasException(GodotCollisionObject2D other) => Exceptions.Contains(other);

        /// <summary>The world box of shape <paramref name="i"/> with the object at <paramref name="xf"/>.</summary>
        public GRect2 ShapeAabb(int i, GTransform2D xf) => (xf * Shapes[i].Transform).Xform(Shapes[i].Shape.Aabb);

        /// <summary>
        /// Godot <c>body_set_state(BODY_STATE_TRANSFORM)</c> / <c>area_set_transform</c>: static bodies and areas move
        /// now; a kinematic body records a pending transform (moved now only the first time) and wakes up.
        /// </summary>
        public void SetTransform(GTransform2D t)
        {
            if (IsArea || Mode == GodotBodyMode.Static)
            {
                Transform = t;
                return;
            }
            NewTransform = t;
            Active = true;
            if (FirstTimeKinematic)
            {
                Transform = t;
                FirstTimeKinematic = false;
            }
        }

        /// <summary>The node moved: the server hears of it at the next <see cref="GodotPhysicsSpace2D.FlushTransforms"/> (or at once when added to a space).</summary>
        public void QueueTransform(GTransform2D t)
        {
            _queued = t;
            _hasQueued = true;
        }

        /// <summary>Applies a queued node transform, if any (Godot's <c>NOTIFICATION_TRANSFORM_CHANGED</c> at the flush).</summary>
        internal void ApplyQueued()
        {
            if (!_hasQueued) return;
            _hasQueued = false;
            SetTransform(_queued);
        }
    }

    /// <summary>Godot <c>PhysicsServer2D::MotionParameters</c>.</summary>
    public sealed class GodotMotionParameters
    {
        /// <summary>Start transform, motion and safe margin.</summary>
        public GTransform2D From;
        /// <summary>The motion to test, in pixels.</summary>
        public GVector2 Motion;
        /// <summary>Safe margin (<c>safe_margin</c>, Godot default 0.08).</summary>
        public float Margin = 0.08f;
        /// <summary>Report a collision found only by the recovery step.</summary>
        public bool RecoveryAsCollision;
        /// <summary>Bodies to ignore for this test (a platform the body moves with).</summary>
        public readonly HashSet<GodotCollisionObject2D> ExcludeBodies = new HashSet<GodotCollisionObject2D>();

        /// <summary>Creates parameters.</summary>
        public GodotMotionParameters(GTransform2D from, GVector2 motion, float margin) { From = from; Motion = motion; Margin = margin; }
    }

    /// <summary>Godot <c>PhysicsServer2D::MotionResult</c> (what <c>KinematicCollision2D</c> exposes).</summary>
    public struct GodotMotionResult
    {
        /// <summary>How far the body moved, and the motion it did not do.</summary>
        public GVector2 Travel, Remainder;
        /// <summary>Contact point, contact normal (pointing out of the collider) and the collider's velocity there.</summary>
        public GVector2 CollisionPoint, CollisionNormal, ColliderVelocity;
        /// <summary>Penetration depth and the safe and unsafe motion fractions.</summary>
        public float CollisionDepth, SafeFraction, UnsafeFraction;
        /// <summary>The body hit, its shape index and this body's shape index.</summary>
        public GodotCollisionObject2D? Collider;
        /// <summary>Shape indices.</summary>
        public int ColliderShape, LocalShape;

        /// <summary>Godot <c>get_angle</c>: angle between the contact normal and <paramref name="up"/>.</summary>
        public float GetAngle(GVector2 up) => GMath.Acos(CollisionNormal.Dot(up));
    }

    /// <summary>
    /// A Godot 4.7.2 2D physics space (<c>GodotSpace2D</c>) holding bodies, with Godot's <c>test_body_motion</c>: the
    /// query behind <c>move_and_collide</c>, <c>move_and_slide</c> and <c>test_move</c>.
    /// </summary>
    /// <remarks>
    /// Phase 5c. The game's bodies never use Unity physics: their motion comes from this port, so floor snapping,
    /// recovery from overlap, the safe margin and one-way platforms behave exactly as in Godot. Godot's BVH broadphase is
    /// replaced by a linear scan in registration order with the same box test; candidates only decide which shapes are
    /// tested, and the order changes results only below float rounding. The step, areas and queries are in
    /// <c>GodotPhysicsStep2D.cs</c>.
    /// </remarks>
    public sealed partial class GodotPhysicsSpace2D
    {
        /// <summary>Godot <c>TEST_MOTION_MARGIN_MIN_VALUE</c>.</summary>
        public const float TestMotionMarginMin = 0.0001f;
        /// <summary>Godot <c>TEST_MOTION_MIN_CONTACT_DEPTH_FACTOR</c>.</summary>
        public const float TestMotionMinContactDepthFactor = 0.05f;

        /// <summary>Godot <c>physics/2d/solver/contact_max_allowed_penetration</c> (default 0.3).</summary>
        public float ContactMaxAllowedPenetration = 0.3f;

        /// <summary>Godot's last physics step in seconds (1/60), used for the moving one-way platform allowance.</summary>
        public float LastStep = 1f / 60f;

        private readonly List<GodotCollisionObject2D> _objects = new List<GodotCollisionObject2D>();
        private readonly List<(GodotCollisionObject2D obj, int shape)> _cull = new List<(GodotCollisionObject2D, int)>();

        /// <summary>The bodies in the space, in the order they were added.</summary>
        public IReadOnlyList<GodotCollisionObject2D> Objects => _objects;

        /// <summary>
        /// Adds an object (Godot: the node enters the tree). Its queued node transform is applied at once, as Godot does
        /// on <c>NOTIFICATION_ENTER_TREE</c>; a kinematic body takes it directly (its first transform is never pending).
        /// </summary>
        public void Add(GodotCollisionObject2D o)
        {
            if (o.InSpace) return;
            o.InSpace = true;
            _objects.Add(o);
            o.FirstTimeKinematic = true;
            o.NewTransform = o.Transform;
            o.ApplyQueued();
            if (o.FirstTimeKinematic) o.SetTransform(o.Transform);   // nothing queued: take the transform it was built with
            if (o is GodotAreaObject2D a) a.Space = this;
        }

        /// <summary>Removes an object (Godot: the node leaves the tree); pairs and queued signals with it are dropped.</summary>
        public void Remove(GodotCollisionObject2D o)
        {
            if (!o.InSpace) return;
            o.InSpace = false;
            _objects.Remove(o);
            OnRemoved(o);
        }

        /// <summary>Godot <c>_cull_aabb_for_body</c>: shapes whose box meets <paramref name="aabb"/> and that the body can hit.</summary>
        private void CullForBody(GodotCollisionObject2D body, GRect2 aabb)
        {
            _cull.Clear();
            foreach (var o in _objects)
            {
                if (o == body || o.IsArea || !body.CollidesWith(o) || o.HasException(body) || body.HasException(o)) continue;
                for (int i = 0; i < o.Shapes.Count; i++)
                    if (!o.Shapes[i].Disabled && o.ShapeAabb(i, o.Transform).Intersects(aabb)) _cull.Add((o, i));
            }
        }

        /// <summary>Godot <c>GodotPhysicsServer2D::CollCbkData</c> with <c>_shape_col_cbk</c>: keeps the deepest contacts and filters one-way ones.</summary>
        private sealed class CollCbk : IGodotContactSink
        {
            public int Max, Amount, Passed, InvalidByDir;
            public GVector2[] Ptr = Array.Empty<GVector2>();
            public GVector2 ValidDir;
            public float ValidDepth;

            public void Contact(GVector2 a, GVector2 b)
            {
                if (Max == 0) return;
                GVector2 relDir = a - b;
                float relLength2 = relDir.LengthSquared();
                if (ValidDir != GVector2.Zero)
                {
                    if (ValidDepth < 10e20f)
                    {
                        if (relLength2 > (float)(ValidDepth * ValidDepth) || (relLength2 > 0.00001 && ValidDir.Dot(relDir.Normalized()) < 0.00001))   // CMP_EPSILON is a double
                        {
                            InvalidByDir++;
                            return;
                        }
                    }
                    else if (relLength2 > 0 && ValidDir.Dot(relDir.Normalized()) < 0.00001) return;
                }
                if (Amount == Max)
                {
                    float minDepth = 1e20f;
                    int minIdx = 0;
                    for (int i = 0; i < Amount; i++)
                    {
                        float d = Ptr[i * 2].DistanceSquaredTo(Ptr[i * 2 + 1]);
                        if (d < minDepth) { minDepth = d; minIdx = i; }
                    }
                    if (relLength2 < minDepth) return;
                    Ptr[minIdx * 2] = a;
                    Ptr[minIdx * 2 + 1] = b;
                    Passed++;
                }
                else
                {
                    Ptr[Amount * 2] = a;
                    Ptr[Amount * 2 + 1] = b;
                    Amount++;
                    Passed++;
                }
            }
        }

        /// <summary>Godot <c>_RestCallbackData2D</c> with <c>_rest_cbk_result</c>: the deepest valid contact.</summary>
        private sealed class RestCbk : IGodotContactSink
        {
            public GodotCollisionObject2D? Object, BestObject;
            public int LocalShape, BestLocalShape, Shape, BestShape;
            public GVector2 BestContact, BestNormal, ValidDir;
            public float BestLen, ValidDepth, MinAllowedDepth;

            public void Contact(GVector2 a, GVector2 b)
            {
                GVector2 rel = b - a;
                float len = rel.Length();
                if (len < MinAllowedDepth || len <= BestLen) return;
                GVector2 normal = rel / len;
                if (ValidDir != GVector2.Zero)
                {
                    if (len > ValidDepth) return;
                    if (ValidDir.Dot(normal) > -0.00001) return;
                }
                BestLen = len;
                BestContact = b;
                BestNormal = normal;
                BestObject = Object;
                BestShape = Shape;
                BestLocalShape = LocalShape;
            }
        }

        /// <summary>The one-way allowance Godot gives a moving platform: how far it moved this step against the one-way direction.</summary>
        private float OneWayDepth(GodotCollisionObject2D col, int shapeIdx, GVector2 validDir, float margin)
        {
            float depth = MathF.Max(col.Shapes[shapeIdx].OneWayMargin, margin);
            if (col.Mode == GodotBodyMode.Kinematic)
            {
                GVector2 motion = col.LinearVelocity * LastStep;
                float motionLen = motion.Length();
                motion = motion.Normalized();
                depth = (float)(depth + (float)(motionLen * MathF.Max(motion.Dot(-validDir), 0f)));
            }
            return depth;
        }

        /// <summary>
        /// Godot <c>GodotSpace2D::test_body_motion</c>: frees the body if it overlaps something (up to four recovery
        /// passes), finds how far it can move by bisection against every shape in its path, then reads the contact at
        /// the unsafe position. Returns true on a collision; <paramref name="r"/> holds the travel and the contact.
        /// </summary>
        public bool TestBodyMotion(GodotCollisionObject2D body, GodotMotionParameters p, out GodotMotionResult r)
        {
            r = default;
            GRect2 bodyAabb = default;
            bool shapesFound = false;
            for (int i = 0; i < body.Shapes.Count; i++)
            {
                if (body.Shapes[i].Disabled) continue;
                GRect2 a = body.ShapeAabb(i, p.From);
                bodyAabb = shapesFound ? bodyAabb.Merge(a) : a;
                shapesFound = true;
            }
            if (!shapesFound)
            {
                r.Travel = p.Motion;
                return false;
            }

            float margin = MathF.Max(p.Margin, TestMotionMarginMin);
            bodyAabb = bodyAabb.Grow(margin);
            var excluded = new List<(GodotShape2D local, GodotCollisionObject2D obj, int shape)>();
            float minContactDepth = margin * TestMotionMinContactDepthFactor;
            float motionLength = p.Motion.Length();
            GVector2 motionNormal = p.Motion / motionLength;
            GTransform2D bodyTransform = p.From;
            bool recovered = false;

            // Step 1: free the body if it is stuck.
            {
                const int maxResults = 32;
                var cbk = new CollCbk { Max = maxResults, Ptr = new GVector2[maxResults * 2] };
                var priorities = new float[maxResults];
                int recoverAttempts = 4;
                do
                {
                    cbk.Amount = 0; cbk.Passed = 0; cbk.InvalidByDir = 0;
                    excluded.Clear();   // only the last pass's exclusions count
                    int priorityAmount = 0;
                    bool collided = false;
                    CullForBody(body, bodyAabb);
                    for (int j = 0; j < body.Shapes.Count; j++)
                    {
                        if (body.Shapes[j].Disabled) continue;
                        GodotShape2D bodyShape = body.Shapes[j].Shape;
                        GTransform2D bodyShapeXf = bodyTransform * body.Shapes[j].Transform;
                        foreach (var (col, shapeIdx) in _cull)
                        {
                            if (p.ExcludeBodies.Contains(col)) continue;
                            var entry = col.Shapes[shapeIdx];
                            GTransform2D colXf = col.Transform * entry.Transform;
                            if (entry.OneWay)
                            {
                                cbk.ValidDir = colXf.BasisXform(entry.OneWayDirection).Normalized();
                                cbk.ValidDepth = OneWayDepth(col, shapeIdx, cbk.ValidDir, margin);
                                cbk.InvalidByDir = 0;
                            }
                            else
                            {
                                cbk.ValidDir = GVector2.Zero;
                                cbk.ValidDepth = 0;
                                cbk.InvalidByDir = 0;
                            }
                            int currentPassed = cbk.Passed;
                            bool didCollide = false;
                            if (GodotCollisionSolver2D.Solve(bodyShape, bodyShapeXf, GVector2.Zero, entry.Shape, colXf, GVector2.Zero, cbk, null, margin))
                                didCollide = cbk.Passed > currentPassed;   // more contacts passed: a real collision
                            while (cbk.Amount > priorityAmount) priorities[priorityAmount++] = col.CollisionPriority;
                            if (!didCollide && cbk.InvalidByDir > 0 && excluded.Count < 32) excluded.Add((bodyShape, col, shapeIdx));
                            if (didCollide) collided = true;
                        }
                    }
                    if (!collided) break;

                    float invTotalWeight = 0f;
                    for (int i = 0; i < cbk.Amount; i++) invTotalWeight += priorities[i];
                    invTotalWeight = GMath.IsZeroApprox(invTotalWeight) ? 1f : cbk.Amount / invTotalWeight;
                    recovered = true;
                    GVector2 recoverMotion = GVector2.Zero;
                    for (int i = 0; i < cbk.Amount; i++)
                    {
                        GVector2 a = cbk.Ptr[i * 2], b = cbk.Ptr[i * 2 + 1];
                        GVector2 n = (a - b).Normalized();   // plane on b facing a
                        float d = n.Dot(b);
                        float depth = n.Dot(a + recoverMotion) - d;
                        if (depth > minContactDepth + 0.00001)   // real_t + CMP_EPSILON: compared in double
                            // Vector times scalar, left to right, each step in float (Godot's Vector2 * real_t).
                            recoverMotion = recoverMotion - n * (depth - minContactDepth) * 0.4f * priorities[i] * invTotalWeight;
                    }
                    if (recoverMotion == GVector2.Zero) break;
                    bodyTransform = bodyTransform.WithOrigin(bodyTransform.Origin + recoverMotion);
                    bodyAabb = bodyAabb.Offset(recoverMotion);
                    recoverAttempts--;
                } while (recoverAttempts > 0);
            }

            // Step 2: attempt the motion.
            float safe = 1f, unsafeF = 1f;
            int bestShape = -1;
            {
                GRect2 motionAabb = bodyAabb.Offset(p.Motion).Merge(bodyAabb);
                CullForBody(body, motionAabb);
                var sep = new GodotSepAxis();
                for (int bodyShapeIdx = 0; bodyShapeIdx < body.Shapes.Count; bodyShapeIdx++)
                {
                    if (body.Shapes[bodyShapeIdx].Disabled) continue;
                    GodotShape2D bodyShape = body.Shapes[bodyShapeIdx].Shape;
                    GTransform2D bodyShapeXf = bodyTransform * body.Shapes[bodyShapeIdx].Transform;
                    bool stuck = false;
                    float bestSafe = 1f, bestUnsafe = 1f;
                    foreach (var (col, colShapeIdx) in _cull)
                    {
                        if (p.ExcludeBodies.Contains(col)) continue;
                        var entry = col.Shapes[colShapeIdx];
                        if (IsExcluded(excluded, bodyShape, col, colShapeIdx)) continue;
                        GTransform2D colXf = col.Transform * entry.Transform;
                        // Does it collide if going all the way?
                        if (!GodotCollisionSolver2D.Solve(bodyShape, bodyShapeXf, p.Motion, entry.Shape, colXf, GVector2.Zero, null, null)) continue;
                        // Initial overlap?
                        if (GodotCollisionSolver2D.Solve(bodyShape, bodyShapeXf, GVector2.Zero, entry.Shape, colXf, GVector2.Zero, null, null))
                        {
                            if (entry.OneWay)
                            {
                                GVector2 direction = colXf.BasisXform(entry.OneWayDirection).Normalized();
                                if (motionNormal.Dot(direction) < 0) continue;
                            }
                            stuck = true;
                            break;
                        }
                        // Kinematic solving: 8 bisection steps, converging faster when the same answer repeats.
                        float low = 0f, hi = 1f, coeff = 0.5f;
                        for (int k = 0; k < 8; k++)
                        {
                            float fraction = (float)(low + (float)((float)(hi - low) * coeff));
                            sep.Value = motionNormal;
                            bool collided = GodotCollisionSolver2D.Solve(bodyShape, bodyShapeXf, p.Motion * fraction, entry.Shape, colXf, GVector2.Zero, null, sep);
                            if (collided)
                            {
                                hi = fraction;
                                coeff = (k == 0 || low > 0f) ? 0.5f : 0.25f;
                            }
                            else
                            {
                                low = fraction;
                                coeff = (k == 0 || hi < 1f) ? 0.5f : 0.75f;
                            }
                        }
                        if (entry.OneWay)
                        {
                            var cbk = new CollCbk { Max = 1, Ptr = new GVector2[2], ValidDir = colXf.BasisXform(entry.OneWayDirection).Normalized(), ValidDepth = 10e20f };
                            sep.Value = motionNormal;
                            bool collided = GodotCollisionSolver2D.Solve(bodyShape, bodyShapeXf, p.Motion * (hi + ContactMaxAllowedPenetration), entry.Shape, colXf, GVector2.Zero, cbk, sep);
                            if (!collided || cbk.Amount == 0) continue;
                        }
                        if (low < bestSafe) { bestSafe = low; bestUnsafe = hi; }
                    }
                    if (stuck)
                    {
                        safe = 0; unsafeF = 0;
                        bestShape = bodyShapeIdx;
                        break;
                    }
                    if (bestSafe == 1f) continue;
                    if (bestSafe < safe)
                    {
                        safe = bestSafe;
                        unsafeF = bestUnsafe;
                        bestShape = bodyShapeIdx;
                    }
                }
            }

            // Step 3: rest information at the unsafe position.
            bool hit = false;
            if ((p.RecoveryAsCollision && recovered) || safe < 1)
            {
                if (safe >= 1) bestShape = -1;
                GTransform2D ugt = bodyTransform.WithOrigin(bodyTransform.Origin + p.Motion * unsafeF);
                var rcd = new RestCbk { MinAllowedDepth = MathF.Min(motionLength, minContactDepth) };
                bodyAabb = bodyAabb.Offset(p.Motion * unsafeF);
                CullForBody(body, bodyAabb);
                int fromShape = bestShape != -1 ? bestShape : 0;
                int toShape = bestShape != -1 ? bestShape + 1 : body.Shapes.Count;
                for (int j = fromShape; j < toShape; j++)
                {
                    if (body.Shapes[j].Disabled) continue;
                    GTransform2D bodyShapeXf = ugt * body.Shapes[j].Transform;
                    GodotShape2D bodyShape = body.Shapes[j].Shape;
                    foreach (var (col, shapeIdx) in _cull)
                    {
                        if (p.ExcludeBodies.Contains(col)) continue;
                        var entry = col.Shapes[shapeIdx];
                        if (IsExcluded(excluded, bodyShape, col, shapeIdx)) continue;
                        GTransform2D colXf = col.Transform * entry.Transform;
                        if (entry.OneWay)
                        {
                            rcd.ValidDir = colXf.BasisXform(entry.OneWayDirection).Normalized();
                            rcd.ValidDepth = OneWayDepth(col, shapeIdx, rcd.ValidDir, margin);
                        }
                        else
                        {
                            rcd.ValidDir = GVector2.Zero;
                            rcd.ValidDepth = 0;
                        }
                        rcd.Object = col;
                        rcd.Shape = shapeIdx;
                        rcd.LocalShape = j;
                        GodotCollisionSolver2D.Solve(bodyShape, bodyShapeXf, GVector2.Zero, entry.Shape, colXf, GVector2.Zero, rcd, null, margin);
                    }
                }
                if (rcd.BestLen != 0)
                {
                    var col = rcd.BestObject!;
                    r.Collider = col;
                    r.ColliderShape = rcd.BestShape;
                    r.LocalShape = rcd.BestLocalShape;
                    r.CollisionNormal = rcd.BestNormal;
                    r.CollisionPoint = rcd.BestContact;
                    r.CollisionDepth = rcd.BestLen;
                    r.SafeFraction = safe;
                    r.UnsafeFraction = unsafeF;
                    r.ColliderVelocity = col.LinearVelocity;   // no angular velocity in the game's bodies
                    r.Travel = p.Motion * safe;
                    r.Remainder = p.Motion - p.Motion * safe;
                    r.Travel = r.Travel + (bodyTransform.Origin - p.From.Origin);
                    hit = true;
                }
            }
            if (!hit)
            {
                r.Travel = p.Motion;
                r.Remainder = GVector2.Zero;
                r.Travel = r.Travel + (bodyTransform.Origin - p.From.Origin);
            }
            return hit;
        }

        private static bool IsExcluded(List<(GodotShape2D local, GodotCollisionObject2D obj, int shape)> excluded, GodotShape2D local, GodotCollisionObject2D obj, int shape)
        {
            foreach (var e in excluded)
                if (e.local == local && e.obj == obj && e.shape == shape) return true;
            return false;
        }
    }
}
