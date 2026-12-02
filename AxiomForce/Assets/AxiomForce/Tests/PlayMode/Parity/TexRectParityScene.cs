using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_texrect.tscn</c> (Phase 5b, slice 7): <see cref="GodotTextureRect"/> nodes
    /// created in the same order, at the same top-left positions, sizes and stretch modes as <c>p5_draw_texrect.gd</c>.
    /// </summary>
    public sealed class TexRectParityScene : IParityScene
    {
        private const string Prop = "res://assets/environment/shattered_aegis/fortress.png";
        private const string Sheet = "res://assets/world/operative_0.png";
        private int _order;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>Builds the camera, the backdrop and every rectangle.</summary>
        public TexRectParityScene()
        {
            Root = new GameObject("P5DrawTexRect");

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

            var bgGo = new GameObject("Polygon2D");
            bgGo.transform.SetParent(Root.transform, false);
            var bg = bgGo.AddComponent<GodotPolygon2D>();
            bg.Polygon = new[] { V(-960, -540), V(960, -540), V(960, 540), V(-960, 540) };
            bg.Color = new Color32(20, 24, 40, 255);
            bg.SortingOrder = _order++;

            // Row A.
            var modes = new[]
            {
                GodotStretchMode.Scale, GodotStretchMode.Keep, GodotStretchMode.KeepCentered,
                GodotStretchMode.KeepAspect, GodotStretchMode.KeepAspectCentered, GodotStretchMode.KeepAspectCovered,
            };
            for (int i = 0; i < modes.Length; i++) Rect(Prop, V(-940 + 310 * i, -500), V(240, 150), modes[i]);

            // Row B.
            Rect(Sheet, V(-940, -250), V(200, 300), GodotStretchMode.KeepAspectCentered);
            Rect(Sheet, V(-640, -250), V(200, 300), GodotStretchMode.KeepAspectCovered);
            Rect(Sheet, V(-340, -250), V(200, 300), GodotStretchMode.KeepAspectCentered).FlipH = true;
            Rect(Sheet, V(-40, -250), V(200, 300), GodotStretchMode.Scale).FlipV = true;

            // Row C.
            Rect(Prop, V(-940, 120), V(700, 250), GodotStretchMode.Tile);
            Rect(Prop, V(-180, 120), V(300, 200), GodotStretchMode.Scale).Item.Modulate = new Color(1f, 0.6f, 0.6f, 0.8f);
            Rect(Prop, V(180, 120), V(300, 200), GodotStretchMode.KeepAspectCovered).Item.TextureFilter = GodotTextureFilter.Nearest;
        }

        /// <summary>Adds a texture rectangle whose top-left corner is the Godot position <paramref name="topLeft"/>.</summary>
        private GodotTextureRect Rect(string texture, Vector2 topLeft, Vector2 size, GodotStretchMode mode)
        {
            var go = new GameObject("TextureRect");
            go.transform.SetParent(Root.transform, false);
            Vector2 u = GodotSpace.ToUnity(topLeft);
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            var r = go.AddComponent<GodotTextureRect>();
            r.Texture = texture;
            r.ExpandMode = GodotExpandMode.IgnoreSize;
            r.StretchMode = mode;
            r.Size = size;
            r.SortingOrder = _order++;
            return r;
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
