using System;
using System.Collections.Generic;
using AxiomForce.GodotCompat.Physics;

namespace AxiomForce.GodotCompat
{
    /// <summary>Godot <c>Camera2D.AnchorMode</c>.</summary>
    public enum GodotCameraAnchorMode
    {
        /// <summary>The node's position is the view's top-left corner.</summary>
        FixedTopLeft = 0,

        /// <summary>The node's position is the view's centre (Godot's default).</summary>
        DragCenter = 1,
    }

    /// <summary>Godot <c>Camera2D.Camera2DProcessCallback</c>: which step's delta the position smoothing uses.</summary>
    public enum GodotCameraProcessCallback
    {
        /// <summary>Smooth in the physics step.</summary>
        Physics = 0,

        /// <summary>Smooth in the idle step (Godot's default).</summary>
        Idle = 1,
    }

    /// <summary>
    /// The part of a Godot <c>Viewport</c> that cameras talk to: the visible size, the current camera slot
    /// (<c>camera_2d</c>), the camera group used to pick the next camera, and the canvas transform.
    /// </summary>
    /// <remarks>
    /// Phase 5 camera rig. Engine-free. The Unity side reads <see cref="Current"/> and <see cref="CanvasTransform"/> to
    /// place the Unity camera. The group keeps the order in which cameras entered the tree; Godot sorts it by tree
    /// order, which is the same unless a camera enters the tree above one that entered earlier. That order only
    /// matters when the current camera leaves and Godot picks the next enabled one.
    /// </remarks>
    public sealed class GodotCameraViewport2D
    {
        private readonly List<GodotCamera2DState> _group = new List<GodotCamera2DState>();

        /// <summary>Godot <c>get_visible_rect().size</c>: the viewport size in Godot pixels after the stretch rule.</summary>
        public GVector2 VisibleSize { get; set; } = new GVector2(1920f, 1080f);

        /// <summary>Godot <c>get_process_delta_time()</c> (seconds, double as in Godot).</summary>
        public double ProcessDelta { get; set; } = 1.0 / 60.0;

        /// <summary>Godot <c>get_physics_process_delta_time()</c> (seconds).</summary>
        public double PhysicsDelta { get; set; } = 1.0 / 60.0;

        /// <summary>Godot <c>get_camera_2d()</c>: the current camera, or null.</summary>
        public GodotCamera2DState? Current { get; private set; }

        /// <summary>Godot <c>canvas_transform</c>: maps world pixels to viewport pixels (the inverse of the camera's view transform).</summary>
        public GTransform2D CanvasTransform { get; private set; } = GTransform2D.Identity;

        /// <summary>Raised after <see cref="CanvasTransform"/> is set (Godot <c>set_canvas_transform</c>).</summary>
        public event Action? CanvasTransformChanged;

        /// <summary>The cameras in the viewport's camera group, in the order they entered the tree.</summary>
        public IReadOnlyList<GodotCamera2DState> Cameras => _group;

        /// <summary>Godot <c>set_canvas_transform</c>.</summary>
        public void SetCanvasTransform(GTransform2D t)
        {
            CanvasTransform = t;
            CanvasTransformChanged?.Invoke();
        }

        /// <summary>Godot <c>_camera_2d_set</c>.</summary>
        internal void SetCurrent(GodotCamera2DState? cam) => Current = cam;

        /// <summary>Godot <c>add_to_group(group_name)</c> on enter tree.</summary>
        internal void AddToGroup(GodotCamera2DState cam)
        {
            if (!_group.Contains(cam)) _group.Add(cam);
        }

        /// <summary>Godot <c>remove_from_group(group_name)</c> on exit tree.</summary>
        internal void RemoveFromGroup(GodotCamera2DState cam) => _group.Remove(cam);

        /// <summary>
        /// Godot <c>assign_next_enabled_camera_2d</c>: the first enabled camera of the group becomes current; with none,
        /// the canvas transform goes back to the identity.
        /// </summary>
        internal void AssignNextEnabledCamera()
        {
            GodotCamera2DState? next = null;
            foreach (var cam in _group)
                if (cam.Enabled) { next = cam; break; }
            SetCurrent(next);
            if (Current == null) SetCanvasTransform(GTransform2D.Identity);
        }
    }

    /// <summary>
    /// Godot 4.7.2 <c>Camera2D</c> (<c>scene/2d/camera_2d.cpp</c>), ported statement by statement: the view transform
    /// (<c>get_camera_transform</c>) with drag margins, limits (hard and smoothed), position smoothing, offset and zoom,
    /// <c>_update_scroll</c>, the setters that update at once, entering and leaving the tree, and making a camera
    /// current. Engine-free: the node supplies its global position and calls the notifications.
    /// </summary>
    /// <remarks>
    /// Phase 5 camera rig. Kept exactly as Godot has it, including its known quirk (Godot's own FIXME): smoothing runs
    /// inside <see cref="GetCameraTransform"/>, so every immediate update (setting the offset, zoom or a limit, making
    /// the camera current) takes one more smoothing step; the setters then restore the smoothed position, but the
    /// screen centre they computed stays until the next update. Godot types: positions, sizes and the smoothing
    /// step delta are float (<c>real_t</c>; the viewport's double delta is narrowed first), and the drag-margin terms are computed in double because Godot writes
    /// them with a double literal. Every multi-operation float expression rounds each step with <c>(float)</c> (the
    /// Phase 5c rule: Unity's Mono JIT would otherwise keep doubles).
    /// Not ported (the game never uses them): rotation (<c>ignore_rotation</c> is always true, its default), rotation
    /// smoothing, physics interpolation, custom viewports and the editor drawing.
    /// </remarks>
    public sealed class GodotCamera2DState
    {
        /// <summary>Godot's side indices for the limit and drag-margin arrays.</summary>
        public const int SideLeft = 0, SideTop = 1, SideRight = 2, SideBottom = 3;

        private readonly Func<GVector2> _globalPosition;
        private GodotCameraViewport2D? _viewport;

        private GVector2 _cameraPos, _smoothedCameraPos, _offset, _zoom = new GVector2(1f, 1f), _zoomScale = new GVector2(1f, 1f);
        private GVector2 _cameraScreenCenter;
        private bool _first = true;
        private bool _enabled = true;
        private bool _limitEnabled = true, _limitSmoothingEnabled;
        private readonly int[] _limit = { -10000000, -10000000, 10000000, 10000000 };
        private readonly float[] _dragMargin = { 0.2f, 0.2f, 0.2f, 0.2f };
        private float _dragHorizontalOffset, _dragVerticalOffset;
        private bool _dragHorizontalOffsetChanged, _dragVerticalOffsetChanged;
        private float _positionSmoothingSpeed = 5f;
        private GodotCameraAnchorMode _anchorMode = GodotCameraAnchorMode.DragCenter;

        /// <summary>Creates a camera that reads its node's global position (Godot pixels) through <paramref name="globalPosition"/>.</summary>
        public GodotCamera2DState(Func<GVector2> globalPosition)
        {
            _globalPosition = globalPosition ?? throw new ArgumentNullException(nameof(globalPosition));
        }

        /// <summary>True between <see cref="EnterTree"/> and <see cref="ExitTree"/>.</summary>
        public bool IsInsideTree => _viewport != null;

        /// <summary>Godot <c>is_current</c>.</summary>
        public bool IsCurrent => _viewport != null && _viewport.Current == this;

        /// <summary>Godot <c>get_screen_center_position</c>: the view centre from the last update (world pixels).</summary>
        public GVector2 ScreenCenterPosition => _cameraScreenCenter;

        /// <summary>Godot <c>get_target_position</c> / <c>get_camera_position</c>: the unsmoothed position the camera heads for.</summary>
        public GVector2 CameraPosition => _cameraPos;

        /// <summary>The smoothed position (the view's anchor before limits and offset).</summary>
        public GVector2 SmoothedPosition => _smoothedCameraPos;

        /// <summary>The scale from viewport pixels to world pixels (1 / <see cref="Zoom"/>).</summary>
        public GVector2 ZoomScale => _zoomScale;

        /// <summary>Godot <c>enabled</c>.</summary>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                if (_viewport == null) return;
                if (_enabled && _viewport.Current == null) MakeCurrent();
                else if (!_enabled && IsCurrent) ClearCurrent();
            }
        }

        /// <summary>Godot <c>offset</c>: added to the view after the limits (it can push the view past them).</summary>
        public GVector2 Offset
        {
            get => _offset;
            set
            {
                if (_offset == value) return;
                _offset = value;
                GVector2 old = _smoothedCameraPos;
                UpdateScroll();
                _smoothedCameraPos = old;
            }
        }

        /// <summary>Godot <c>zoom</c> (above 1 shows less). Zero components are refused, as in Godot.</summary>
        public GVector2 Zoom
        {
            get => _zoom;
            set
            {
                if (GMath.IsZeroApprox(value.X) || GMath.IsZeroApprox(value.Y))
                    throw new ArgumentException("Zoom level must be different from 0 (can be negative).");
                // No equality check: Godot updates on every set_zoom call.
                _zoom = value;
                _zoomScale = new GVector2(1f / _zoom.X, 1f / _zoom.Y);
                GVector2 old = _smoothedCameraPos;
                UpdateScroll();
                _smoothedCameraPos = old;
            }
        }

        /// <summary>Godot <c>anchor_mode</c>.</summary>
        public GodotCameraAnchorMode AnchorMode
        {
            get => _anchorMode;
            set { if (_anchorMode == value) return; _anchorMode = value; UpdateScroll(); }
        }

        /// <summary>Godot <c>limit_enabled</c>.</summary>
        public bool LimitEnabled
        {
            get => _limitEnabled;
            set { if (_limitEnabled == value) return; _limitEnabled = value; UpdateScroll(); }
        }

        /// <summary>Godot <c>limit_smoothing_enabled</c>: limits move the target, so smoothing eases into them.</summary>
        public bool LimitSmoothingEnabled
        {
            get => _limitSmoothingEnabled;
            set { if (_limitSmoothingEnabled == value) return; _limitSmoothingEnabled = value; UpdateScroll(); }
        }

        /// <summary>Godot <c>position_smoothing_enabled</c> (no immediate update, as in Godot).</summary>
        public bool PositionSmoothingEnabled { get; set; }

        /// <summary>Godot <c>position_smoothing_speed</c> (clamped at 0; no immediate update).</summary>
        public float PositionSmoothingSpeed
        {
            get => _positionSmoothingSpeed;
            set => _positionSmoothingSpeed = MathF.Max(0f, value);
        }

        /// <summary>Godot <c>process_callback</c>: which delta smoothing uses.</summary>
        public GodotCameraProcessCallback ProcessCallback { get; set; } = GodotCameraProcessCallback.Idle;

        /// <summary>Godot <c>drag_horizontal_enabled</c>.</summary>
        public bool DragHorizontalEnabled { get; set; }

        /// <summary>Godot <c>drag_vertical_enabled</c>.</summary>
        public bool DragVerticalEnabled { get; set; }

        /// <summary>Godot <c>drag_horizontal_offset</c> (-1 to 1).</summary>
        public float DragHorizontalOffset
        {
            get => _dragHorizontalOffset;
            set
            {
                if (_dragHorizontalOffset == value) return;
                _dragHorizontalOffset = value;
                _dragHorizontalOffsetChanged = true;
                GVector2 old = _smoothedCameraPos;
                UpdateScroll();
                _smoothedCameraPos = old;
            }
        }

        /// <summary>Godot <c>drag_vertical_offset</c> (-1 to 1).</summary>
        public float DragVerticalOffset
        {
            get => _dragVerticalOffset;
            set
            {
                if (_dragVerticalOffset == value) return;
                _dragVerticalOffset = value;
                _dragVerticalOffsetChanged = true;
                GVector2 old = _smoothedCameraPos;
                UpdateScroll();
                _smoothedCameraPos = old;
            }
        }

        /// <summary>Godot <c>get_limit</c>.</summary>
        public int GetLimit(int side) => _limit[side];

        /// <summary>Godot <c>set_limit</c>: updates at once, keeping the smoothed position.</summary>
        public void SetLimit(int side, int value)
        {
            if (_limit[side] == value) return;
            _limit[side] = value;
            GVector2 old = _smoothedCameraPos;
            UpdateScroll();
            _smoothedCameraPos = old;
        }

        /// <summary>Godot <c>limit_left</c>.</summary>
        public int LimitLeft { get => _limit[SideLeft]; set => SetLimit(SideLeft, value); }

        /// <summary>Godot <c>limit_top</c>.</summary>
        public int LimitTop { get => _limit[SideTop]; set => SetLimit(SideTop, value); }

        /// <summary>Godot <c>limit_right</c>.</summary>
        public int LimitRight { get => _limit[SideRight]; set => SetLimit(SideRight, value); }

        /// <summary>Godot <c>limit_bottom</c>.</summary>
        public int LimitBottom { get => _limit[SideBottom]; set => SetLimit(SideBottom, value); }

        /// <summary>Godot <c>get_drag_margin</c>.</summary>
        public float GetDragMargin(int side) => _dragMargin[side];

        /// <summary>Godot <c>set_drag_margin</c> (no update, only a redraw in Godot).</summary>
        public void SetDragMargin(int side, float value) => _dragMargin[side] = value;

        /// <summary>
        /// Godot <c>NOTIFICATION_ENTER_TREE</c>: joins the viewport's camera group, becomes current if enabled and the
        /// viewport has no camera, then snaps to the node (<c>first</c>) and updates.
        /// </summary>
        public void EnterTree(GodotCameraViewport2D viewport)
        {
            _viewport = viewport ?? throw new ArgumentNullException(nameof(viewport));
            viewport.AddToGroup(this);
            if (_enabled && viewport.Current == null) MakeCurrent();
            _first = true;
            UpdateScroll();
        }

        /// <summary>Godot <c>NOTIFICATION_EXIT_TREE</c>: leaves the group and hands the viewport to the next enabled camera.</summary>
        public void ExitTree()
        {
            if (_viewport == null) return;
            _viewport.RemoveFromGroup(this);
            if (IsCurrent) ClearCurrent();
            _viewport = null;
        }

        /// <summary>
        /// Godot <c>make_current</c>: this camera takes the viewport (the group call <c>_make_current</c>), then
        /// updates. Godot refuses it for a disabled camera or one outside the tree.
        /// </summary>
        public void MakeCurrent()
        {
            // Godot: ERR_FAIL_COND, an error message and no change.
            if (!_enabled || _viewport == null) return;
            // _make_current on every camera of the group: only the previous and the new current change anything.
            GodotCamera2DState? was = _viewport.Current;
            if (was != null && was != this) _viewport.SetCurrent(null);
            _viewport.SetCurrent(this);
            UpdateScroll();
        }

        /// <summary>Godot <c>clear_current</c>: the next enabled camera of the group takes the viewport.</summary>
        public void ClearCurrent()
        {
            if (!IsCurrent) return;   // Godot: ERR_FAIL_COND, an error message and no change.
            _viewport!.AssignNextEnabledCamera();
        }

        /// <summary>Godot <c>reset_smoothing</c>: updates, then jumps the smoothed position to the target.</summary>
        public void ResetSmoothing()
        {
            UpdateScroll();
            _smoothedCameraPos = _cameraPos;
        }

        /// <summary>Godot <c>force_update_scroll</c>.</summary>
        public void ForceUpdateScroll() => UpdateScroll();

        /// <summary>
        /// Godot <c>NOTIFICATION_INTERNAL_PROCESS</c> (idle callback) or <c>_PHYSICS_PROCESS</c> (physics callback): one
        /// update per step. Call it from the step that matches <see cref="ProcessCallback"/>.
        /// </summary>
        public void Process() => UpdateScroll();

        /// <summary>
        /// Godot <c>NOTIFICATION_TRANSFORM_CHANGED</c> (sent at the next transform flush after the node moves): updates
        /// at once only without position smoothing.
        /// </summary>
        public void TransformChanged()
        {
            if (!PositionSmoothingEnabled) UpdateScroll();
        }

        /// <summary>Godot <c>_update_scroll</c>: the current camera sets the viewport's canvas transform.</summary>
        private void UpdateScroll()
        {
            if (_viewport == null) return;
            if (IsCurrent)
            {
                GTransform2D xform = GetCameraTransform();
                _viewport.SetCanvasTransform(xform);
            }
        }

        /// <summary>
        /// Godot <c>get_camera_transform</c>: the canvas transform for the current node position, advancing the drag,
        /// limit smoothing and position smoothing state by one step (Godot does this on every call).
        /// </summary>
        public GTransform2D GetCameraTransform()
        {
            if (_viewport == null) return GTransform2D.Identity;
            GVector2 screenSize = _viewport.VisibleSize;
            GVector2 newCameraPos = _globalPosition();
            GVector2 retCameraPos;

            if (!_first)
            {
                if (_anchorMode == GodotCameraAnchorMode.DragCenter)
                {
                    // Godot writes these terms with the double literal 0.5, so they are computed in double.
                    float cx = _cameraPos.X, cy = _cameraPos.Y;
                    if (DragHorizontalEnabled && !_dragHorizontalOffsetChanged)
                    {
                        cx = (float)Math.Min(cx, (double)newCameraPos.X + (double)screenSize.X * 0.5 * _zoomScale.X * _dragMargin[SideLeft]);
                        cx = (float)Math.Max(cx, (double)newCameraPos.X - (double)screenSize.X * 0.5 * _zoomScale.X * _dragMargin[SideRight]);
                    }
                    else
                    {
                        cx = _dragHorizontalOffset < 0
                            ? (float)((double)newCameraPos.X + (double)screenSize.X * 0.5 * _dragMargin[SideRight] * _dragHorizontalOffset)
                            : (float)((double)newCameraPos.X + (double)screenSize.X * 0.5 * _dragMargin[SideLeft] * _dragHorizontalOffset);
                        _dragHorizontalOffsetChanged = false;
                    }

                    if (DragVerticalEnabled && !_dragVerticalOffsetChanged)
                    {
                        cy = (float)Math.Min(cy, (double)newCameraPos.Y + (double)screenSize.Y * 0.5 * _zoomScale.Y * _dragMargin[SideTop]);
                        cy = (float)Math.Max(cy, (double)newCameraPos.Y - (double)screenSize.Y * 0.5 * _zoomScale.Y * _dragMargin[SideBottom]);
                    }
                    else
                    {
                        cy = _dragVerticalOffset < 0
                            ? (float)((double)newCameraPos.Y + (double)screenSize.Y * 0.5 * _dragMargin[SideBottom] * _dragVerticalOffset)
                            : (float)((double)newCameraPos.Y + (double)screenSize.Y * 0.5 * _dragMargin[SideTop] * _dragVerticalOffset);
                        _dragVerticalOffsetChanged = false;
                    }
                    _cameraPos = new GVector2(cx, cy);
                }
                else if (_anchorMode == GodotCameraAnchorMode.FixedTopLeft)
                {
                    _cameraPos = newCameraPos;
                }

                GVector2 so = _anchorMode == GodotCameraAnchorMode.DragCenter ? Mul(Mul(screenSize, 0.5f), _zoomScale) : GVector2.Zero;
                var limitRect = new GRect2(-so + _cameraPos, Mul(screenSize, _zoomScale));

                if (_limitEnabled && _limitSmoothingEnabled)
                {
                    float px = limitRect.Position.X, py = limitRect.Position.Y, sx = limitRect.Size.X, sy = limitRect.Size.Y;
                    float cx = _cameraPos.X, cy = _cameraPos.Y;
                    // Horizontal: split the difference when the view is wider than the limits, else push off one side.
                    if (_limit[SideLeft] > (float)(_limit[SideRight] - sx))
                        cx -= (float)(px + (float)((float)((float)(sx - _limit[SideRight]) - _limit[SideLeft]) / 2f));
                    else if (px < _limit[SideLeft])
                        cx -= (float)(px - _limit[SideLeft]);
                    else if ((float)(px + sx) > _limit[SideRight])
                        cx -= (float)((float)(px + sx) - _limit[SideRight]);

                    if (_limit[SideTop] > (float)(_limit[SideBottom] - sy))
                        cy -= (float)(py + (float)((float)((float)(sy - _limit[SideBottom]) - _limit[SideTop]) / 2f));
                    else if (py < _limit[SideTop])
                        cy -= (float)(py - _limit[SideTop]);
                    else if ((float)(py + sy) > _limit[SideBottom])
                        cy -= (float)((float)(py + sy) - _limit[SideBottom]);
                    _cameraPos = new GVector2(cx, cy);
                }

                if (PositionSmoothingEnabled)
                {
                    // Godot stores the step delta in a real_t (float) before multiplying.
                    float delta = (float)(ProcessCallback == GodotCameraProcessCallback.Physics ? _viewport.PhysicsDelta : _viewport.ProcessDelta);
                    float c = _positionSmoothingSpeed * delta;
                    _smoothedCameraPos = ((_cameraPos - _smoothedCameraPos) * c) + _smoothedCameraPos;
                    retCameraPos = _smoothedCameraPos;
                }
                else
                {
                    retCameraPos = _smoothedCameraPos = _cameraPos;
                }
            }
            else
            {
                retCameraPos = _smoothedCameraPos = _cameraPos = newCameraPos;
                _first = false;
            }

            GVector2 screenOffset = _anchorMode == GodotCameraAnchorMode.DragCenter ? Mul(Mul(screenSize, 0.5f), _zoomScale) : GVector2.Zero;
            // ignore_rotation is true (the only mode ported), so the offset is not rotated.
            var screenRect = new GRect2(-screenOffset + retCameraPos, Mul(screenSize, _zoomScale));
            float rx = screenRect.Position.X, ry = screenRect.Position.Y;

            if (_limitEnabled && (!PositionSmoothingEnabled || !_limitSmoothingEnabled))
            {
                GVector2 bottomRight = screenRect.Position + 2.0f * (retCameraPos - screenRect.Position);
                float w = (float)(bottomRight.X - rx), h = (float)(bottomRight.Y - ry);
                if (_limit[SideLeft] > (float)(_limit[SideRight] - w))
                    rx = (float)((float)(_limit[SideLeft] + _limit[SideRight]) - w) / 2f;   // int sum first, as in Godot
                else if (rx < _limit[SideLeft])
                    rx = _limit[SideLeft];
                else if (bottomRight.X > _limit[SideRight])
                    rx = (float)(_limit[SideRight] - w);

                if (_limit[SideTop] > (float)(_limit[SideBottom] - h))
                    ry = (float)((float)(_limit[SideTop] + _limit[SideBottom]) - h) / 2f;
                else if (ry < _limit[SideTop])
                    ry = _limit[SideTop];
                else if (bottomRight.Y > _limit[SideBottom])
                    ry = (float)(_limit[SideBottom] - h);
            }

            var origin = new GVector2(rx, ry);
            if (_offset != GVector2.Zero) origin += _offset;

            // xform = scale_basis(zoom_scale), origin set; its inverse is the canvas transform.
            var xform = new GTransform2D(new GVector2(_zoomScale.X, 0f), new GVector2(0f, _zoomScale.Y), origin);
            _cameraScreenCenter = xform.Xform(0.5f * screenSize);
            return xform.AffineInverse();
        }

        /// <summary>Godot <c>Vector2 * Vector2</c> (component-wise).</summary>
        private static GVector2 Mul(GVector2 a, GVector2 b) => new GVector2(a.X * b.X, a.Y * b.Y);

        /// <summary>Godot <c>Vector2 * real_t</c>.</summary>
        private static GVector2 Mul(GVector2 a, float s) => new GVector2(a.X * s, a.Y * s);
    }
}
