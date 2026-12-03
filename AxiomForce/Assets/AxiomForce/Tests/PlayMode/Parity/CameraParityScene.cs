using System;
using System.Collections.Generic;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_camera.tscn</c> (Phase 5 camera rig): a follow camera built like
    /// <c>CodeLevel.BuildPlayer</c> with offset, zoom, limit and smoothing-speed changes, then a cutscene rig driven
    /// like <c>deployment_stage.gd</c> from tick 180, and the follow camera current again from tick 260.
    /// </summary>
    /// <remarks>
    /// The player is a plain node in Godot; its exact float position is kept here and handed to the camera through
    /// <see cref="GodotCamera2D.GlobalPositionSource"/> (Unity units would round it). Cameras are configured while
    /// inactive and then activated, as Godot sets properties before <c>add_child</c>. Godot updates the current
    /// camera in the idle step, after the recorder's trace and before drawing, so that happens in
    /// <see cref="AfterTrace"/>. Each rectangle gets the next sorting order (Godot's tree order).
    /// </remarks>
    public sealed class CameraParityScene : IParityScene, IParityPostTrace
    {
        private int _order;
        private readonly GameObject _player;
        private readonly GodotCamera2D _cam;
        private GodotCamera2D? _rig;
        private Vector2 _playerPos;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the scene in the Godot scene's order.</summary>
        public CameraParityScene()
        {
            Root = new GameObject("P5Camera");

            var unityCam = new GameObject("UnityCamera");
            unityCam.transform.SetParent(Root.transform, false);
            unityCam.transform.localPosition = new Vector3(0f, 0f, -10f);
            Camera = unityCam.AddComponent<Camera>();
            Camera.orthographic = true;
            GodotViewport.UnityCamera = Camera;

            for (int gy = -2; gy < 9; gy++)
                for (int gx = -2; gx < 18; gx++)
                {
                    var c = new Color32((byte)(30 + (gx * 37 + 400) % 120), (byte)(40 + (gy * 53 + 400) % 120),
                        (byte)(60 + ((gx + gy) * 29 + 400) % 140), 255);
                    Rect(Root.transform, new Vector2(gx * 200, gy * 200), new Vector2(196, 196), c);
                }

            var hud = new GameObject("Hud");
            hud.transform.SetParent(Root.transform, false);
            var layer = hud.AddComponent<GodotCanvasLayer>();
            layer.Layer = 5;
            var hudNode = hud.AddComponent<ParityNode2D>();
            hudNode.TypeName = "CanvasLayer";
            hudNode.ParityPath = "Hud";
            hudNode.Extra = n => { n.Visible = layer.Visible; n.Extra["layer"] = layer.Layer; };
            Rect(hud.transform, new Vector2(20, 20), new Vector2(240, 60), new Color32(230, 230, 230, 255));

            _player = new GameObject("Player");
            _player.transform.SetParent(Root.transform, false);
            _player.transform.localScale = new Vector3(1.35f, 1.35f, 1f);
            MovePlayer(0);
            Rect(_player.transform, new Vector2(-20, -60), new Vector2(40, 60), new Color32(240, 80, 60, 255));

            // Configured while inactive, then activated (Godot: properties, add_child, make_current).
            var camGo = new GameObject("Camera2D");
            camGo.SetActive(false);
            camGo.transform.SetParent(_player.transform, false);
            camGo.transform.localScale = new Vector3(1f / 1.35f, 1f / 1.35f, 1f);
            _cam = camGo.AddComponent<GodotCamera2D>();
            _cam.DriveFromUpdate = false;
            _cam.GlobalPositionSource = () => _playerPos;
            _cam.LimitLeft = 0;
            _cam.LimitRight = 3200;
            _cam.LimitTop = -200;
            _cam.LimitBottom = 1300;
            _cam.PositionSmoothingEnabled = true;
            _cam.PositionSmoothingSpeed = 7f;
            _cam.Offset = new Vector2(0f, -80f);
            _cam.Zoom = Vector2.one * 0.95f;
            Track(camGo, _cam, "Player/Camera2D");
            camGo.SetActive(true);
            _cam.MakeCurrent();
        }

        /// <summary>The player's path, computed in double and stored in float as GDScript does.</summary>
        private static Vector2 PlayerPosition(int t) => new Vector2((float)(300.0 + 14.0 * t), (float)(760.0 - 420.0 * Math.Sin(t * 0.06)));

        /// <summary>Moves the player (exact position kept here, shown on the Unity transform).</summary>
        private void MovePlayer(int t)
        {
            _playerPos = PlayerPosition(t);
            Vector3 u = GodotSpace.ToUnity(_playerPos);
            _player.transform.localPosition = new Vector3(u.x, u.y, 0f);
        }

        /// <inheritdoc />
        public void Tick(int t)
        {
            MovePlayer(t);
            if (t == 60) _cam.Offset = new Vector2(0f, -40f);
            else if (t == 90) _cam.Zoom = new Vector2(0.88f, 0.88f);
            else if (t == 120) _cam.LimitRight = 2600;
            else if (t == 150) _cam.PositionSmoothingSpeed = 6f;

            if (t == 180)
            {
                var go = new GameObject("CameraRig");
                go.SetActive(false);
                go.transform.SetParent(Root.transform, false);
                _rig = go.AddComponent<GodotCamera2D>();
                _rig.DriveFromUpdate = false;
                _rig.Position = new Vector2(960f, 540f);
                Track(go, _rig, "CameraRig");
                go.SetActive(true);
                _rig.MakeCurrent();
            }
            if (t >= 180 && _rig != null)
            {
                int u = t - 180;
                _rig.Offset = Vector2.zero;
                _rig.Position = new Vector2((float)(960.0 + Math.Sin(u * 0.09) * 65.0), 540f);
                _rig.Zoom = Vector2.one;
                if (u < 60)
                {
                    _rig.Zoom = Vector2.one * (float)Lerp(1.05, 1.48, SmoothStep(0.0, 1.0, u / 60.0));
                }
                else
                {
                    _rig.Zoom = Vector2.one * 1.08f;
                    _rig.Position = new Vector2((float)(960.0 + Math.Clamp(u - 60.0, 0.0, 40.0) * 3.0), 515f);
                    if (u >= 80 && u < 100)
                    {
                        Vector2 o = _rig.Offset;
                        o.y = (float)(Math.Sin((u - 80) / 20.0 * Math.PI) * 5.0);
                        _rig.Offset = o;
                    }
                }
                // zoom *= get_viewport_rect().size / Vector2(1920, 1080), component by component in float.
                var size = GodotViewport.Main.VisibleSize;
                Vector2 z = _rig.Zoom;
                _rig.Zoom = new Vector2(z.x * (size.X / 1920f), z.y * (size.Y / 1080f));
            }
            if (t == 260) _cam.MakeCurrent();
        }

        /// <inheritdoc />
        public void AfterTrace(int tick) => GodotViewport.Main.Current?.Process();

        /// <summary>GDScript <c>lerpf</c> (double).</summary>
        private static double Lerp(double from, double to, double weight) => from + (to - from) * weight;

        /// <summary>Godot <c>Math::smoothstep</c> (double, as GDScript calls it).</summary>
        private static double SmoothStep(double from, double to, double s)
        {
            if (Math.Abs(from - to) < 1e-14) return from;
            double x = Math.Clamp((s - from) / (to - from), 0.0, 1.0);
            return x * x * (3.0 - 2.0 * x);
        }

        /// <summary>Traces a camera as the Godot recorder does: exact global position, current flag, zoom and screen centre.</summary>
        private static void Track(GameObject go, GodotCamera2D cam, string path)
        {
            var node = go.AddComponent<ParityNode2D>();
            node.TypeName = "Camera2D";
            node.ParityPath = path;
            node.Extra = n =>
            {
                n.Pos = cam.GlobalPosition;
                n.Extra["cam"] = cam.IsCurrent;
                n.Extra["zoom"] = cam.Zoom;
                n.Extra["center"] = cam.GetScreenCenterPosition();
            };
        }

        /// <summary>A filled rectangle from its top-left corner and size, in the parent's Godot space.</summary>
        private void Rect(Transform parent, Vector2 pos, Vector2 size, Color32 color)
        {
            var go = new GameObject("Polygon2D");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<GodotPolygon2D>();
            p.Polygon = new[] { pos, pos + new Vector2(size.x, 0f), pos + size, pos + new Vector2(0f, size.y) };
            p.Color = color;
            p.SortingOrder = _order++;
        }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => Array.Empty<ParityEvent>();
    }
}
