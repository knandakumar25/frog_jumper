using System;
using System.Collections.Generic;
using System.Linq;

namespace AxiomForce.GodotCompat.Physics
{
    /// <summary>Godot <c>CharacterBody2D.MotionMode</c>.</summary>
    public enum GodotMotionMode
    {
        /// <summary>Platformer motion with floors, walls and ceilings (default).</summary>
        Grounded,
        /// <summary>Top-down motion: every contact is a wall (the open world's player).</summary>
        Floating,
    }

    /// <summary>Godot <c>CharacterBody2D.PlatformOnLeave</c>.</summary>
    public enum GodotPlatformOnLeave
    {
        /// <summary>Add the platform's velocity when leaving it (default).</summary>
        AddVelocity,
        /// <summary>Add it, but not its downward part.</summary>
        AddUpwardVelocity,
        /// <summary>Add nothing.</summary>
        DoNothing,
    }

    /// <summary>
    /// Godot 4.7.2 <c>CharacterBody2D</c> and <c>PhysicsBody2D</c> motion (<c>scene/2d/physics/character_body_2d.cpp</c>
    /// and <c>physics_body_2d.cpp</c>), engine-free: <c>move_and_slide</c> in both motion modes, <c>move_and_collide</c>,
    /// <c>test_move</c>, floor snapping, wall and ceiling detection and moving-platform velocity.
    /// </summary>
    /// <remarks>
    /// Phase 5c. Ported line by line in single precision; comparisons against Godot's <c>FLOOR_ANGLE_THRESHOLD</c> and
    /// <c>CMP_EPSILON</c>, which are double macros in Godot, are made in double as the C++ promotes them. The body's
    /// position lives in <see cref="Body"/>'s transform: the Unity node copies its position in before moving and reads
    /// it back afterwards.
    /// </remarks>
    public sealed class GodotCharacterBody2D
    {
        private const double FloorAngleThreshold = 0.01;   // Godot FLOOR_ANGLE_THRESHOLD
        private const double CmpEpsilon = 0.00001;          // Godot CMP_EPSILON as a double

        /// <summary>The space the body moves in.</summary>
        public GodotPhysicsSpace2D Space { get; }

        /// <summary>The body as the space sees it (transform, shapes, layers).</summary>
        public GodotCollisionObject2D Body { get; } = new GodotCollisionObject2D { Mode = GodotBodyMode.Kinematic, IsCharacter = true };

        /// <summary>Godot <c>velocity</c>, pixels per second.</summary>
        public GVector2 Velocity;
        /// <summary>Godot <c>motion_mode</c>.</summary>
        public GodotMotionMode MotionMode = GodotMotionMode.Grounded;
        /// <summary>Godot <c>up_direction</c>.</summary>
        public GVector2 UpDirection = new GVector2(0f, -1f);
        /// <summary>Godot <c>floor_stop_on_slope</c>, <c>floor_constant_speed</c>, <c>floor_block_on_wall</c>, <c>slide_on_ceiling</c>.</summary>
        public bool FloorStopOnSlope = true, FloorConstantSpeed, FloorBlockOnWall = true, SlideOnCeiling = true;
        /// <summary>Godot <c>max_slides</c>.</summary>
        public int MaxSlides = 4;
        /// <summary>Godot <c>floor_max_angle</c> (radians; default 45 degrees as Godot computes it in float).</summary>
        public float FloorMaxAngle = 45f * (float)(Math.PI / 180.0);
        /// <summary>Godot <c>floor_snap_length</c>.</summary>
        public float FloorSnapLength = 1f;
        /// <summary>Godot <c>wall_min_slide_angle</c> (floating mode; default 15 degrees).</summary>
        public float WallMinSlideAngle = 15f * (float)(Math.PI / 180.0);
        /// <summary>Godot <c>platform_on_leave</c>.</summary>
        public GodotPlatformOnLeave PlatformOnLeave = GodotPlatformOnLeave.AddVelocity;
        /// <summary>Godot <c>platform_floor_layers</c> and <c>platform_wall_layers</c>.</summary>
        public uint PlatformFloorLayers = uint.MaxValue, PlatformWallLayers;
        /// <summary>Godot <c>safe_margin</c>.</summary>
        public float Margin = 0.08f;

        private bool _onFloor, _onWall, _onCeiling;
        private GVector2 _floorNormal, _wallNormal, _platformVelocity, _previousPosition, _realVelocity, _lastMotion;
        private GodotCollisionObject2D? _platform;
        private uint _platformLayer;
        private readonly List<GodotMotionResult> _motionResults = new List<GodotMotionResult>();

        /// <summary>Creates a body in <paramref name="space"/> (not yet added: call <see cref="GodotPhysicsSpace2D.Add"/>).</summary>
        public GodotCharacterBody2D(GodotPhysicsSpace2D space) { Space = space; }

        private GTransform2D _node = GTransform2D.Identity;

        /// <summary>
        /// The node's global transform (Godot <c>get_global_transform</c>). Setting it queues the move for the server, as
        /// a Godot node move does: other bodies and areas see it after the next transform flush and step.
        /// </summary>
        public GTransform2D NodeTransform
        {
            get => _node;
            set { _node = value; Body.QueueTransform(value); }
        }

        /// <summary>The body's global position (the node transform's origin).</summary>
        public GVector2 Position
        {
            get => _node.Origin;
            set => NodeTransform = _node.WithOrigin(value);
        }

        /// <summary>Godot <c>is_on_floor</c>, <c>is_on_wall</c>, <c>is_on_ceiling</c>.</summary>
        public bool IsOnFloor => _onFloor;
        /// <inheritdoc cref="IsOnFloor"/>
        public bool IsOnWall => _onWall;
        /// <inheritdoc cref="IsOnFloor"/>
        public bool IsOnCeiling => _onCeiling;
        /// <summary>Godot <c>is_on_floor_only</c>, <c>is_on_wall_only</c>, <c>is_on_ceiling_only</c>.</summary>
        public bool IsOnFloorOnly => _onFloor && !_onWall && !_onCeiling;
        /// <inheritdoc cref="IsOnFloorOnly"/>
        public bool IsOnWallOnly => _onWall && !_onFloor && !_onCeiling;
        /// <inheritdoc cref="IsOnFloorOnly"/>
        public bool IsOnCeilingOnly => _onCeiling && !_onFloor && !_onWall;
        /// <summary>Godot <c>get_floor_normal</c> and <c>get_wall_normal</c>.</summary>
        public GVector2 FloorNormal => _floorNormal;
        /// <inheritdoc cref="FloorNormal"/>
        public GVector2 WallNormal => _wallNormal;
        /// <summary>Godot <c>get_platform_velocity</c>, <c>get_real_velocity</c>, <c>get_last_motion</c>.</summary>
        public GVector2 PlatformVelocity => _platformVelocity;
        /// <inheritdoc cref="PlatformVelocity"/>
        public GVector2 RealVelocity => _realVelocity;
        /// <inheritdoc cref="PlatformVelocity"/>
        public GVector2 LastMotion => _lastMotion;
        /// <summary>Godot <c>get_position_delta</c>.</summary>
        public GVector2 PositionDelta => Position - _previousPosition;
        /// <summary>Godot <c>get_floor_angle</c>.</summary>
        public float FloorAngle(GVector2 up) => GMath.Acos(_floorNormal.Dot(up));
        /// <summary>Godot <c>get_slide_collision_count</c> and <c>get_slide_collision</c>.</summary>
        public IReadOnlyList<GodotMotionResult> SlideCollisions => _motionResults;

        private bool AngleWithin(in GodotMotionResult r, GVector2 up) => r.GetAngle(up) <= FloorMaxAngle + FloorAngleThreshold;

        /// <summary>
        /// Godot <c>PhysicsBody2D::move_and_collide</c> (the internal form): tests the motion and, unless
        /// <paramref name="testOnly"/>, moves the body by the travel. With <paramref name="cancelSliding"/>, a shallow
        /// sideways recovery is removed so standing bodies do not creep.
        /// </summary>
        public bool MoveAndCollide(GodotMotionParameters p, out GodotMotionResult r, bool testOnly, bool cancelSliding)
        {
            bool colliding = Space.TestBodyMotion(Body, p, out r);
            if (cancelSliding)
            {
                float motionLength = p.Motion.Length();
                float precision = 0.001f;
                if (colliding)
                {
                    // Depth is measured on the unsafe motion, so resting contacts can be slightly deeper than the margin.
                    precision = (float)(precision + (float)(motionLength * (float)(r.UnsafeFraction - r.SafeFraction)));
                    if (r.CollisionDepth > (float)(p.Margin + precision)) cancelSliding = false;
                }
                if (cancelSliding)
                {
                    GVector2 motionNormal = GVector2.Zero;
                    if (motionLength > CmpEpsilon) motionNormal = p.Motion / motionLength;
                    float projectedLength = r.Travel.Dot(motionNormal);
                    GVector2 recovery = r.Travel - motionNormal * projectedLength;
                    float recoveryLength = recovery.Length();
                    if (recoveryLength < (float)(p.Margin + precision))
                    {
                        r.Travel = motionNormal * projectedLength;
                        r.Remainder = p.Motion - r.Travel;
                    }
                }
            }
            if (!testOnly) NodeTransform = p.From.WithOrigin(p.From.Origin + r.Travel);
            return colliding;
        }

        /// <summary>Godot's script <c>move_and_collide(motion, test_only, safe_margin, recovery_as_collision)</c>: the collision, or null.</summary>
        public GodotMotionResult? MoveAndCollide(GVector2 motion, bool testOnly = false, float safeMargin = 0.08f, bool recoveryAsCollision = false)
        {
            var p = new GodotMotionParameters(NodeTransform, motion, safeMargin) { RecoveryAsCollision = recoveryAsCollision };
            return MoveAndCollide(p, out var r, testOnly, false) ? r : (GodotMotionResult?)null;
        }

        /// <summary>Godot <c>test_move</c>: whether moving from <paramref name="from"/> by <paramref name="motion"/> would collide.</summary>
        public bool TestMove(GTransform2D from, GVector2 motion, out GodotMotionResult r, float safeMargin = 0.08f, bool recoveryAsCollision = false)
        {
            var p = new GodotMotionParameters(from, motion, safeMargin) { RecoveryAsCollision = recoveryAsCollision };
            return Space.TestBodyMotion(Body, p, out r);
        }

        /// <summary>Godot <c>move_and_slide</c> with the physics step <paramref name="delta"/> (1/60 s): true when anything was hit.</summary>
        public bool MoveAndSlide(double delta)
        {
            GVector2 currentPlatformVelocity = _platformVelocity;
            GTransform2D gt = NodeTransform;
            _previousPosition = gt.Origin;

            if ((_onFloor || _onWall) && _platform != null)
            {
                bool excluded = false;
                if (_onFloor) excluded = (PlatformFloorLayers & _platformLayer) == 0;
                else if (_onWall) excluded = (PlatformWallLayers & _platformLayer) == 0;
                if (!excluded)
                {
                    if (Space.Objects.Contains(_platform)) currentPlatformVelocity = _platform.LinearVelocity;
                    else { currentPlatformVelocity = GVector2.Zero; _platform = null; }   // platform removed
                }
                else currentPlatformVelocity = GVector2.Zero;
            }

            _motionResults.Clear();
            _lastMotion = GVector2.Zero;
            bool wasOnFloor = _onFloor;
            _onFloor = false;
            _onCeiling = false;
            _onWall = false;

            if (!currentPlatformVelocity.IsZeroApprox())
            {
                var p = new GodotMotionParameters(NodeTransform, currentPlatformVelocity * (float)delta, Margin) { RecoveryAsCollision = true };
                if (_platform != null) p.ExcludeBodies.Add(_platform);
                if (MoveAndCollide(p, out var floorResult, false, false))
                {
                    _motionResults.Add(floorResult);
                    SetCollisionDirection(floorResult);
                }
            }

            if (MotionMode == GodotMotionMode.Grounded) MoveAndSlideGrounded(delta, wasOnFloor);
            else MoveAndSlideFloating(delta);

            _realVelocity = PositionDelta / (float)delta;

            if (PlatformOnLeave != GodotPlatformOnLeave.DoNothing && !_onFloor && !_onWall)
            {
                if (PlatformOnLeave == GodotPlatformOnLeave.AddUpwardVelocity && currentPlatformVelocity.Dot(UpDirection) < 0)
                    currentPlatformVelocity = currentPlatformVelocity.Slide(UpDirection);
                Velocity = Velocity + currentPlatformVelocity;
            }
            return _motionResults.Count > 0;
        }

        private void MoveAndSlideGrounded(double delta, bool wasOnFloor)
        {
            GVector2 motion = Velocity * (float)delta;
            GVector2 motionSlideUp = motion.Slide(UpDirection);
            GVector2 prevFloorNormal = _floorNormal;
            _platform = null;
            _floorNormal = GVector2.Zero;
            _platformVelocity = GVector2.Zero;

            bool slidingEnabled = !FloorStopOnSlope;   // no sliding on the first attempt keeps floor motion stable
            bool canApplyConstantSpeed = slidingEnabled;
            bool applyCeilingVelocity = false;
            bool firstSlide = true;
            bool velDirFacingUp = Velocity.Dot(UpDirection) > 0;
            GVector2 lastTravel = GVector2.Zero;

            for (int iteration = 0; iteration < MaxSlides; ++iteration)
            {
                var p = new GodotMotionParameters(NodeTransform, motion, Margin) { RecoveryAsCollision = true };
                GVector2 prevPosition = p.From.Origin;
                bool collided = MoveAndCollide(p, out var result, false, !slidingEnabled);
                _lastMotion = result.Travel;

                if (collided)
                {
                    _motionResults.Add(result);
                    SetCollisionDirection(result);

                    // A ceiling platform moving down pushes the body down at least as fast.
                    if (_onCeiling && result.ColliderVelocity != GVector2.Zero && result.ColliderVelocity.Dot(UpDirection) < 0)
                    {
                        if (!SlideOnCeiling || motion.Dot(UpDirection) < 0 || (result.CollisionNormal + UpDirection).Length() < 0.01)
                        {
                            applyCeilingVelocity = true;
                            GVector2 ceilingVertical = UpDirection * UpDirection.Dot(result.ColliderVelocity);
                            GVector2 motionVertical = UpDirection * UpDirection.Dot(Velocity);
                            if (motionVertical.Dot(UpDirection) > 0 || ceilingVertical.LengthSquared() > motionVertical.LengthSquared())
                                Velocity = ceilingVertical + Velocity.Slide(UpDirection);
                        }
                    }

                    if (_onFloor && FloorStopOnSlope && (Velocity.Normalized() + UpDirection).Length() < 0.01)
                    {
                        if (result.Travel.Length() <= Margin + CmpEpsilon) Position = Position - result.Travel;
                        Velocity = GVector2.Zero;
                        _lastMotion = GVector2.Zero;
                        motion = GVector2.Zero;
                        break;
                    }

                    if (result.Remainder.IsZeroApprox())
                    {
                        motion = GVector2.Zero;
                        break;
                    }

                    if (FloorBlockOnWall && _onWall && motionSlideUp.Dot(result.CollisionNormal) <= 0)
                    {
                        if (wasOnFloor && !_onFloor && !velDirFacingUp)
                        {
                            // Cancel the motion if it is small, then stay on the ground.
                            if (result.Travel.Length() <= Margin + CmpEpsilon) Position = Position - result.Travel;
                            SnapOnFloor(true, false, true);
                            Velocity = GVector2.Zero;
                            _lastMotion = GVector2.Zero;
                            motion = GVector2.Zero;
                            break;
                        }
                        else if (!_onFloor)
                        {
                            // Do not climb a slope while pushing into a wall.
                            motion = UpDirection * UpDirection.Dot(result.Remainder);
                            motion = motion.Slide(result.CollisionNormal);
                        }
                        else motion = result.Remainder;
                    }
                    else if (FloorConstantSpeed && IsOnFloorOnly && canApplyConstantSpeed && wasOnFloor && motion.Dot(result.CollisionNormal) < 0)
                    {
                        canApplyConstantSpeed = false;
                        GVector2 motionSlideNorm = result.Remainder.Slide(result.CollisionNormal).Normalized();
                        motion = motionSlideNorm * (float)((float)(motionSlideUp.Length() - result.Travel.Slide(UpDirection).Length()) - lastTravel.Slide(UpDirection).Length());
                    }
                    else if ((slidingEnabled || !_onFloor) && (!_onCeiling || SlideOnCeiling || !velDirFacingUp) && !applyCeilingVelocity)
                    {
                        GVector2 slideMotion = result.Remainder.Slide(result.CollisionNormal);
                        motion = slideMotion.Dot(Velocity) > 0f ? slideMotion : GVector2.Zero;
                        if (SlideOnCeiling && _onCeiling)
                        {
                            if (velDirFacingUp) Velocity = Velocity.Slide(result.CollisionNormal);
                            else Velocity = UpDirection * UpDirection.Dot(Velocity);   // no acceleration on a slope when falling
                        }
                    }
                    else
                    {
                        motion = result.Remainder;
                        if (_onCeiling && !SlideOnCeiling && velDirFacingUp)
                        {
                            Velocity = Velocity.Slide(UpDirection);
                            motion = motion.Slide(UpDirection);
                        }
                    }
                    lastTravel = result.Travel;
                }
                else if (FloorConstantSpeed && firstSlide && OnFloorIfSnapped(wasOnFloor, velDirFacingUp))
                {
                    // Moving forward down a slope leaves the floor; keep constant speed if a snap would land.
                    canApplyConstantSpeed = false;
                    slidingEnabled = true;
                    Position = prevPosition;
                    GVector2 motionSlideNorm = motion.Slide(prevFloorNormal).Normalized();
                    motion = motionSlideNorm * motionSlideUp.Length();
                    collided = true;
                }

                canApplyConstantSpeed = !canApplyConstantSpeed && !slidingEnabled;
                slidingEnabled = true;
                firstSlide = false;
                if (!collided || motion.IsZeroApprox()) break;
            }

            SnapOnFloor(wasOnFloor, velDirFacingUp);

            // Scale the horizontal velocity by the wall's slope.
            if (IsOnWallOnly && motionSlideUp.Dot(_motionResults[0].CollisionNormal) < 0)
            {
                GVector2 slideMotion = Velocity.Slide(_motionResults[0].CollisionNormal);
                if (motionSlideUp.Dot(slideMotion) < 0) Velocity = UpDirection * UpDirection.Dot(Velocity);
                else Velocity = UpDirection * UpDirection.Dot(Velocity) + slideMotion.Slide(UpDirection);
            }

            // Reset gravity accumulation on the ground.
            if (_onFloor && !velDirFacingUp) Velocity = Velocity.Slide(UpDirection);
        }

        private void MoveAndSlideFloating(double delta)
        {
            GVector2 motion = Velocity * (float)delta;
            _platform = null;
            _floorNormal = GVector2.Zero;
            _platformVelocity = GVector2.Zero;
            bool firstSlide = true;
            for (int iteration = 0; iteration < MaxSlides; ++iteration)
            {
                var p = new GodotMotionParameters(NodeTransform, motion, Margin) { RecoveryAsCollision = true };
                bool collided = MoveAndCollide(p, out var result, false, false);
                _lastMotion = result.Travel;
                if (collided)
                {
                    _motionResults.Add(result);
                    SetCollisionDirection(result);
                    if (result.Remainder.IsZeroApprox())
                    {
                        motion = GVector2.Zero;
                        break;
                    }
                    if (WallMinSlideAngle != 0 && result.GetAngle(-Velocity.Normalized()) < WallMinSlideAngle + FloorAngleThreshold)
                        motion = GVector2.Zero;
                    else if (firstSlide)
                    {
                        GVector2 motionSlideNorm = result.Remainder.Slide(result.CollisionNormal).Normalized();
                        motion = motionSlideNorm * (motion.Length() - result.Travel.Length());
                    }
                    else motion = result.Remainder.Slide(result.CollisionNormal);
                    if (motion.Dot(Velocity) <= 0f) motion = GVector2.Zero;
                }
                if (!collided || motion.IsZeroApprox()) break;
                firstSlide = false;
            }
        }

        /// <summary>Godot <c>apply_floor_snap</c>.</summary>
        public void ApplyFloorSnap() => ApplyFloorSnapInternal(false);

        private void ApplyFloorSnapInternal(bool wallAsFloor)
        {
            if (_onFloor) return;
            float length = MathF.Max(FloorSnapLength, Margin);   // at least the margin, to keep the floor state stable
            var p = new GodotMotionParameters(NodeTransform, -UpDirection * length, Margin) { RecoveryAsCollision = true };
            if (MoveAndCollide(p, out var result, true, false))
            {
                if (AngleWithin(result, UpDirection) || (wallAsFloor && result.GetAngle(-UpDirection) > FloorMaxAngle + FloorAngleThreshold))
                {
                    _onFloor = true;
                    _floorNormal = result.CollisionNormal;
                    SetPlatformData(result);
                    // Move only along the up axis: getting unstuck may have strayed the body sideways.
                    result.Travel = result.Travel.Length() > Margin ? UpDirection * UpDirection.Dot(result.Travel) : GVector2.Zero;
                    NodeTransform = p.From.WithOrigin(p.From.Origin + result.Travel);
                }
            }
        }

        private void SnapOnFloor(bool wasOnFloor, bool velDirFacingUp, bool wallAsFloor = false)
        {
            if (_onFloor || !wasOnFloor || velDirFacingUp) return;
            ApplyFloorSnapInternal(wallAsFloor);
        }

        private bool OnFloorIfSnapped(bool wasOnFloor, bool velDirFacingUp)
        {
            if (UpDirection == GVector2.Zero || _onFloor || !wasOnFloor || velDirFacingUp) return false;
            float length = MathF.Max(FloorSnapLength, Margin);
            var p = new GodotMotionParameters(NodeTransform, -UpDirection * length, Margin) { RecoveryAsCollision = true };
            return MoveAndCollide(p, out var result, true, false) && AngleWithin(result, UpDirection);
        }

        private void SetCollisionDirection(in GodotMotionResult r)
        {
            if (MotionMode == GodotMotionMode.Grounded && AngleWithin(r, UpDirection))
            {
                _onFloor = true;
                _floorNormal = r.CollisionNormal;
                SetPlatformData(r);
            }
            else if (MotionMode == GodotMotionMode.Grounded && AngleWithin(r, -UpDirection)) _onCeiling = true;
            else
            {
                _onWall = true;
                _wallNormal = r.CollisionNormal;
                if (r.Collider == null || !r.Collider.IsCharacter) SetPlatformData(r);   // a character's velocity is never applied
            }
        }

        private void SetPlatformData(in GodotMotionResult r)
        {
            if (r.Collider == null) return;
            _platform = r.Collider;
            _platformVelocity = r.ColliderVelocity;
            _platformLayer = r.Collider.CollisionLayer;
        }
    }
}
