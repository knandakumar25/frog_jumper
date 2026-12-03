using System;
using AxiomForce.GodotCompat;
using AxiomForce.GodotCompat.Physics;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The game's one Godot viewport as cameras see it: the Core <see cref="GodotCameraViewport2D"/> plus the Unity
    /// camera that shows it. Whenever the current <see cref="GodotCamera2D"/> sets the canvas transform, the Unity
    /// camera is moved, sized and stretched to the same view.
    /// </summary>
    /// <remarks>
    /// Phase 5 camera rig. Godot's <c>canvas_items</c> / <c>expand</c> stretch gives the visible size
    /// (<see cref="GodotCanvasLayer.ViewportSize"/>). The view is the inverse of the canvas transform: its origin is the
    /// view's top-left world corner and its basis the zoom scale (1 / zoom). The Unity camera sits on the view centre,
    /// its orthographic size is half the view height, and its aspect is the view's width over its height, so a zoom
    /// with different x and y stretches the picture as Godot does. Negative zoom (a mirrored view) is not supported;
    /// the game never uses it. <see cref="Reset"/> gives tests and scene loads a fresh viewport.
    /// </remarks>
    public static class GodotViewport
    {
        private static GodotCameraViewport2D? _main;
        private static Camera? _unityCamera;
        private static Vector2Int? _pixelSize;

        /// <summary>The viewport the cameras enter (created on first use).</summary>
        public static GodotCameraViewport2D Main
        {
            get
            {
                if (_main != null) return _main;
                _main = new GodotCameraViewport2D { VisibleSize = ComputeVisibleSize() };
                _main.CanvasTransformChanged += Apply;
                return _main;
            }
        }

        /// <summary>The Unity camera that shows the viewport; assigning it places it at once.</summary>
        public static Camera? UnityCamera
        {
            get => _unityCamera;
            set { _unityCamera = value; RefreshVisibleSize(); Apply(); }
        }

        /// <summary>
        /// The window size in pixels, when it is not the Unity camera's (the parity runner renders into a texture whose
        /// size it sets here before building a scene). Null uses the camera's pixel size, or the screen's.
        /// </summary>
        public static Vector2Int? PixelSize
        {
            get => _pixelSize;
            set { _pixelSize = value; RefreshVisibleSize(); }
        }

        /// <summary>Drops the viewport, its cameras and the Unity camera link (a new scene, or the next test).</summary>
        public static void Reset()
        {
            if (_main != null) _main.CanvasTransformChanged -= Apply;
            _main = null;
            _unityCamera = null;
            _pixelSize = null;
        }

        /// <summary>Recomputes the visible size from the window (call once a frame; cheap).</summary>
        public static void RefreshVisibleSize()
        {
            if (_main != null) _main.VisibleSize = ComputeVisibleSize();
        }

        /// <summary>The Godot visible size for the current window: 1920 x 1080 widened or heightened by the expand rule.</summary>
        private static GVector2 ComputeVisibleSize()
        {
            Vector2Int px = _pixelSize ?? (_unityCamera != null
                ? new Vector2Int(_unityCamera.pixelWidth, _unityCamera.pixelHeight)
                : new Vector2Int(Screen.width, Screen.height));
            if (px.x <= 0 || px.y <= 0) return new GVector2(GodotCanvasLayer.BaseWidth, GodotCanvasLayer.BaseHeight);
            Vector2 v = GodotCanvasLayer.ViewportSize(px.x, px.y);
            return new GVector2(v.x, v.y);
        }

        /// <summary>Moves, sizes and stretches the Unity camera to the viewport's current canvas transform.</summary>
        public static void Apply()
        {
            if (_unityCamera == null || _main == null) return;
            GTransform2D view = _main.CanvasTransform.AffineInverse();
            float sx = view.Col0.X, sy = view.Col1.Y;   // the zoom scale (no rotation is ported)
            GVector2 size = _main.VisibleSize;
            var center = new Vector2(view.Origin.X + sx * size.X * 0.5f, view.Origin.Y + sy * size.Y * 0.5f);
            Transform t = _unityCamera.transform;
            Vector3 u = GodotSpace.ToUnity(center);
            t.position = new Vector3(u.x, u.y, t.position.z);
            _unityCamera.orthographic = true;
            _unityCamera.orthographicSize = sy * size.Y * 0.5f / GodotSpace.PixelsPerUnit;
            // A uniform zoom keeps the window's own aspect, untouched, so screen-space layers place exactly as before.
            if (sx == sy) _unityCamera.ResetAspect();
            else _unityCamera.aspect = sx * size.X / (sy * size.Y);
        }
    }

    /// <summary>
    /// The Unity twin of a Godot <c>Camera2D</c> node: a <see cref="GodotCamera2DState"/> (the exact Godot camera
    /// logic) that follows this GameObject and, while it is the viewport's current camera, drives the Unity camera
    /// through <see cref="GodotViewport"/>.
    /// </summary>
    /// <remarks>
    /// Phase 5 camera rig. Configure the camera before enabling it, as Godot code sets properties before
    /// <c>add_child</c>: enabling it enters the tree, which makes it current when the viewport has none and snaps it to
    /// the node. The node's global position comes from, in order: <see cref="GlobalPositionSource"/> if set, the exact
    /// pose of a <see cref="GodotCollisionNode2D"/> parent, or the Unity transform. In the game the camera updates
    /// once per frame in <c>LateUpdate</c> (Godot's idle step); parity scenes turn <see cref="DriveFromUpdate"/> off
    /// and call <see cref="Process"/> where Godot runs it, after the recorder's trace and before the frame is drawn.
    /// The node's own scale does not change the view (Godot ignores it too).
    /// </remarks>
    public sealed class GodotCamera2D : MonoBehaviour
    {
        private GodotCamera2DState? _state;
        private Vector2 _position;
        private bool _poseKnown;
        private Vector3 _writtenLocal;

        /// <summary>Call <see cref="Process"/> from <c>LateUpdate</c> (true) or leave it to the caller (false, parity scenes).</summary>
        public bool DriveFromUpdate = true;

        /// <summary>Optional exact global position in Godot pixels, for a parent that keeps its own exact pose.</summary>
        public Func<Vector2>? GlobalPositionSource;

        /// <summary>The Godot camera logic.</summary>
        public GodotCamera2DState State => _state ??= new GodotCamera2DState(ReadGlobalPosition);

        /// <summary>Godot <c>position</c> (local, pixels, Y down).</summary>
        public Vector2 Position
        {
            get { SyncFromUnity(); return _position; }
            set
            {
                _position = value;
                _poseKnown = true;
                Vector3 u = GodotSpace.ToUnity(_position);
                transform.localPosition = new Vector3(u.x, u.y, transform.localPosition.z);
                _writtenLocal = transform.localPosition;
            }
        }

        /// <summary>Godot <c>global_position</c>.</summary>
        public Vector2 GlobalPosition
        {
            get { GVector2 g = ReadGlobalPosition(); return new Vector2(g.X, g.Y); }
        }

        /// <summary>Godot <c>is_current</c>.</summary>
        public bool IsCurrent => State.IsCurrent;

        /// <summary>Godot <c>enabled</c>.</summary>
        public bool Enabled { get => State.Enabled; set => State.Enabled = value; }

        /// <summary>Godot <c>offset</c>.</summary>
        public Vector2 Offset { get => ToUnity(State.Offset); set => State.Offset = ToCore(value); }

        /// <summary>Godot <c>zoom</c>.</summary>
        public Vector2 Zoom { get => ToUnity(State.Zoom); set => State.Zoom = ToCore(value); }

        /// <summary>Godot <c>anchor_mode</c>.</summary>
        public GodotCameraAnchorMode AnchorMode { get => State.AnchorMode; set => State.AnchorMode = value; }

        /// <summary>Godot <c>limit_enabled</c>.</summary>
        public bool LimitEnabled { get => State.LimitEnabled; set => State.LimitEnabled = value; }

        /// <summary>Godot <c>limit_left</c>.</summary>
        public int LimitLeft { get => State.LimitLeft; set => State.LimitLeft = value; }

        /// <summary>Godot <c>limit_top</c>.</summary>
        public int LimitTop { get => State.LimitTop; set => State.LimitTop = value; }

        /// <summary>Godot <c>limit_right</c>.</summary>
        public int LimitRight { get => State.LimitRight; set => State.LimitRight = value; }

        /// <summary>Godot <c>limit_bottom</c>.</summary>
        public int LimitBottom { get => State.LimitBottom; set => State.LimitBottom = value; }

        /// <summary>Godot <c>limit_smoothing_enabled</c>.</summary>
        public bool LimitSmoothingEnabled { get => State.LimitSmoothingEnabled; set => State.LimitSmoothingEnabled = value; }

        /// <summary>Godot <c>position_smoothing_enabled</c>.</summary>
        public bool PositionSmoothingEnabled { get => State.PositionSmoothingEnabled; set => State.PositionSmoothingEnabled = value; }

        /// <summary>Godot <c>position_smoothing_speed</c>.</summary>
        public float PositionSmoothingSpeed { get => State.PositionSmoothingSpeed; set => State.PositionSmoothingSpeed = value; }

        /// <summary>Godot <c>process_callback</c>.</summary>
        public GodotCameraProcessCallback ProcessCallback { get => State.ProcessCallback; set => State.ProcessCallback = value; }

        /// <summary>Godot <c>drag_horizontal_enabled</c>.</summary>
        public bool DragHorizontalEnabled { get => State.DragHorizontalEnabled; set => State.DragHorizontalEnabled = value; }

        /// <summary>Godot <c>drag_vertical_enabled</c>.</summary>
        public bool DragVerticalEnabled { get => State.DragVerticalEnabled; set => State.DragVerticalEnabled = value; }

        /// <summary>Godot <c>get_screen_center_position</c>.</summary>
        public Vector2 GetScreenCenterPosition() => ToUnity(State.ScreenCenterPosition);

        /// <summary>Godot <c>make_current</c>.</summary>
        public void MakeCurrent() => State.MakeCurrent();

        /// <summary>Godot <c>reset_smoothing</c>.</summary>
        public void ResetSmoothing() => State.ResetSmoothing();

        /// <summary>Godot <c>force_update_scroll</c>.</summary>
        public void ForceUpdateScroll() => State.ForceUpdateScroll();

        /// <summary>One idle step (Godot <c>NOTIFICATION_INTERNAL_PROCESS</c>); the game calls it from <c>LateUpdate</c>.</summary>
        public void Process() => State.Process();

        /// <summary>Godot <c>NOTIFICATION_ENTER_TREE</c>.</summary>
        private void OnEnable()
        {
            SyncFromUnity();
            State.EnterTree(GodotViewport.Main);
        }

        /// <summary>Godot <c>NOTIFICATION_EXIT_TREE</c>.</summary>
        private void OnDisable() => State.ExitTree();

        /// <summary>The idle update, after every script's <c>Update</c> (Godot runs it in the idle step).</summary>
        private void LateUpdate()
        {
            if (!DriveFromUpdate) return;
            GodotViewport.RefreshVisibleSize();
            GodotViewport.Main.ProcessDelta = Time.deltaTime;
            Process();
        }

        /// <summary>The node's global position in Godot pixels (see the class remarks for the sources).</summary>
        private GVector2 ReadGlobalPosition()
        {
            if (GlobalPositionSource != null)
            {
                Vector2 g = GlobalPositionSource();
                return new GVector2(g.x, g.y);
            }
            SyncFromUnity();
            var local = new GVector2(_position.x, _position.y);
            if (transform.parent != null && transform.parent.TryGetComponent<GodotCollisionNode2D>(out var body))
                return body.GodotGlobalTransform.Xform(local);
            return ParentTransform().Xform(local);
        }

        /// <summary>Reads the local position from the Unity transform when it was changed there (or never set here).</summary>
        private void SyncFromUnity()
        {
            if (_poseKnown && transform.localPosition == _writtenLocal) return;
            Vector3 lp = transform.localPosition;
            var g = GodotSpace.PointToGodot(lp.x, lp.y);
            _position = new Vector2(g.X, g.Y);
            _poseKnown = true;
            _writtenLocal = lp;
        }

        /// <summary>The parent's global transform in Godot pixels (exactly the identity for a parent at the origin).</summary>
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

        private static GVector2 ToCore(Vector2 v) => new GVector2(v.x, v.y);
        private static Vector2 ToUnity(GVector2 v) => new Vector2(v.X, v.Y);
    }
}
