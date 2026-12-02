using System.Collections.Generic;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_smoke.tscn</c> (Phase 5.0). It proves the harness: moving, rotating
    /// and hiding tracked nodes, and filled rectangles drawn in tree order.
    /// </summary>
    /// <remarks>
    /// Every value is a function of the tick number, written with the same formulas as <c>p5_smoke.gd</c>:
    /// <list type="bullet">
    /// <item>Probe: position (-800 + 10 * tick, 0) px, orange 100 px square.</item>
    /// <item>Spinner: rotation 0.01 * tick rad, scale 1 + 0.005 * tick, not drawn.</item>
    /// <item>Blinker: green 60 px square at (300, 200) px, hidden from tick 60.</item>
    /// <item>Marker: blue 200 px square at the origin, drawn under the Probe because it is an earlier sibling.</item>
    /// </list>
    /// Rectangles are 1-unit white sprites scaled to size, at integer pixel positions with exact 8-bit colours,
    /// so both rasterizers cover the same pixels.
    /// </remarks>
    public sealed class SmokeParityScene : IParityScene
    {
        private static readonly Color32 PanelColor = new(20, 24, 40, 255);
        private static Sprite? _white;

        private readonly ParityNode2D _probe;
        private readonly ParityNode2D _spinner;
        private readonly ParityNode2D _blinker;
        private readonly List<SpriteRenderer> _blinkerArt = new();

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the tree in Godot's child order: Marker, Camera, Probe, Spinner, Blinker.</summary>
        public SmokeParityScene()
        {
            Root = new GameObject("P5Smoke");
            // Draw order: the root's panel first, then children in tree order (sorting order = draw order).
            AddRect(Root.transform, "Panel", new Rect(-900, -500, 1800, 1000), PanelColor, 0);

            var marker = new GameObject("Marker");
            marker.transform.SetParent(Root.transform, false);
            AddRect(marker.transform, "Art", new Rect(-100, -100, 200, 200), new Color32(60, 90, 160, 255), 1);

            var cam = new GameObject("Camera");
            cam.transform.SetParent(Root.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -10f);   // 2D cameras sit back on Z so sprites at Z = 0 are inside the clip range
            Camera = cam.AddComponent<Camera>();
            var camNode = cam.AddComponent<ParityNode2D>();
            camNode.TypeName = "Camera2D";
            camNode.ParityPath = "Camera";
            camNode.Extra = n =>
            {
                n.Extra["cam"] = true;
                n.Extra["zoom"] = Vector2.one;
                n.Extra["center"] = n.Pos;   // no smoothing, no limits: the screen centre is the camera position
            };

            _probe = AddArea("Probe", out _);
            AddRect(_probe.transform, "Art", new Rect(-50, -50, 100, 100), new Color32(255, 153, 51, 255), 2);
            _spinner = AddArea("Spinner", out _);
            _blinker = AddArea("Blinker", out _);
            _blinker.transform.localPosition = GodotSpace.ToUnity(new Vector2(300, 200));
            _blinkerArt.Add(AddRect(_blinker.transform, "Art", new Rect(-30, -30, 60, 60), new Color32(51, 204, 102, 255), 3));
        }

        /// <inheritdoc />
        public void Tick(int tick)
        {
            _probe.transform.localPosition = GodotSpace.ToUnity(new Vector2(-800 + 10 * tick, 0));
            _spinner.transform.localRotation = Quaternion.Euler(0, 0, GodotSpace.RotationDegrees(0.01f * tick));
            _spinner.transform.localScale = Vector3.one * (1f + 0.005f * tick);
            _blinker.Visible = tick < 60;
            foreach (var r in _blinkerArt) r.enabled = _blinker.Visible;
        }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();

        /// <summary>Adds a tracked <c>Area2D</c> child named <paramref name="name"/>; its path is its name.</summary>
        private ParityNode2D AddArea(string name, out GameObject go)
        {
            go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            var node = go.AddComponent<ParityNode2D>();
            node.TypeName = "Area2D";
            node.ParityPath = name;
            return node;
        }

        /// <summary>
        /// Adds a child that draws <paramref name="godotRect"/> (the node's local Godot pixels, origin top left, Y down)
        /// as a scaled white sprite in <paramref name="color"/> at the given draw order.
        /// </summary>
        private static SpriteRenderer AddRect(Transform parent, string name, Rect godotRect, Color32 color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var center = new Vector2(godotRect.x + godotRect.width / 2f, godotRect.y + godotRect.height / 2f);
            go.transform.localPosition = GodotSpace.ToUnity(center);
            go.transform.localScale = new Vector3(godotRect.width / GodotSpace.PixelsPerUnit, godotRect.height / GodotSpace.PixelsPerUnit, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = White();
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>A 1 x 1 unit white sprite (cached), the building block for filled rectangles.</summary>
        private static Sprite White()
        {
            if (_white != null) return _white;
            var tex = Texture2D.whiteTexture;
            _white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            return _white;
        }
    }
}
