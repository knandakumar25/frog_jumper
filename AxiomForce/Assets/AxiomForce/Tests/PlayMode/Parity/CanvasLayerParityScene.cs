using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_canvas_layer.tscn</c> (Phase 5b, slice 13): the same layers, built in the
    /// same order (40, 5, a layer under a tinted and moved Node2D, the default 1 with a 150 inside it, a hidden 30, a
    /// corner 20, the -10 backdrop), then the world and a point light, with the camera at (300, 120).
    /// </summary>
    /// <remarks>
    /// Inside a layer, and in the world, each rectangle gets the next sorting order, which is Godot's tree order. Layer
    /// order comes only from <see cref="GodotCanvasLayer"/>.
    /// </remarks>
    public sealed class CanvasLayerParityScene : IParityScene
    {
        private int _order;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the scene in the Godot scene's order.</summary>
        public CanvasLayerParityScene()
        {
            Root = new GameObject("P5CanvasLayer");

            var cam = Node(Root.transform, "Camera", new Vector2(300, 120));
            cam.transform.localPosition += new Vector3(0f, 0f, -10f);
            Camera = cam.AddComponent<Camera>();
            var camNode = cam.AddComponent<ParityNode2D>();
            camNode.TypeName = "Camera2D";
            camNode.ParityPath = "Camera";
            camNode.Extra = n => { n.Extra["cam"] = true; n.Extra["zoom"] = Vector2.one; n.Extra["center"] = n.Pos; };

            var l40 = Layer(Root.transform, "L40", 40);
            Rect(l40, new Vector2(200, 200), new Vector2(400, 200), new Color32(200, 60, 60, 255));

            var l5 = Layer(Root.transform, "L5", 5);
            Rect(l5, new Vector2(300, 250), new Vector2(400, 200), new Color32(60, 200, 60, 255));
            Rect(l5, new Vector2(900, 400), new Vector2(300, 200), new Color32(200, 200, 200, 150));

            // A moved, tinted Node2D: its world child is tinted; the layer under it is neither tinted nor moved.
            var tinted = Node(Root.transform, "Tinted", new Vector2(500, 500));
            tinted.AddComponent<GodotCanvasItem>().Modulate = new Color(1f, 0.5f, 0.5f);
            Rect(tinted.transform, new Vector2(-300, -300), new Vector2(200, 100), new Color32(200, 200, 200, 255));
            var tintedHud = Layer(tinted.transform, "TintedHud", 6);
            Rect(tintedHud, new Vector2(100, 700), new Vector2(300, 120), new Color32(200, 200, 200, 255));

            var l1 = Layer(Root.transform, "L1", null);
            Rect(l1, new Vector2(400, 300), new Vector2(400, 200), new Color32(60, 60, 200, 255));
            var l150 = Layer(l1, "L150", 150);
            Rect(l150, new Vector2(500, 350), new Vector2(150, 150), new Color32(240, 220, 40, 255));

            var hidden = Layer(Root.transform, "Hidden", 30);
            hidden.GetComponent<GodotCanvasLayer>().Visible = false;
            Rect(hidden, new Vector2(50, 600), new Vector2(300, 100), new Color32(255, 255, 255, 255));

            var corner = Layer(Root.transform, "Corner", 20);
            Rect(corner, new Vector2(1700, 900), new Vector2(200, 150), new Color32(220, 60, 220, 255));

            var back = Layer(Root.transform, "Backdrop", -10);
            Rect(back, new Vector2(0, 0), new Vector2(3000, 2000), new Color32(60, 30, 30, 255));
            Rect(back, new Vector2(1000, 100), new Vector2(200, 600), new Color32(120, 90, 40, 255));

            // The world (layer 0).
            Rect(Root.transform, new Vector2(100, -100), new Vector2(500, 350), new Color32(200, 200, 200, 255));
            Rect(Root.transform, new Vector2(500, 0), new Vector2(300, 700), new Color32(90, 140, 200, 255));

            var gradient = new GodotGradient2D(new[] { 0f, 1f }, new[] { new[] { 1f, 1f, 1f, 1f }, new[] { 1f, 1f, 1f, 0f } });
            var light = Node(Root.transform, "PointLight2D", new Vector2(300, 50)).AddComponent<GodotLight2D>();
            light.Texture = GodotLightTexture.FromGradient(gradient, 64, 64, GodotGradientFill.Radial, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f));
            light.LightColor = new Color(1f, 0.8f, 0.4f);
            light.Energy = 1.5f;
            light.TextureScale = 6f;
        }

        /// <summary>A child GameObject at a Godot position relative to its parent.</summary>
        private static GameObject Node(Transform parent, string name, Vector2 godotPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector2 u = GodotSpace.ToUnity(godotPos);
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            return go;
        }

        /// <summary>A CanvasLayer under <paramref name="parent"/>; a null <paramref name="layer"/> keeps the default (1).</summary>
        private static Transform Layer(Transform parent, string name, int? layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<GodotCanvasLayer>();
            if (layer.HasValue) l.Layer = layer.Value;
            // Traced as Godot traces a CanvasLayer: its path from the scene root, layer number and visibility.
            var node = go.AddComponent<ParityNode2D>();
            node.TypeName = "CanvasLayer";
            node.ParityPath = parent.parent == null ? name : parent.name + "/" + name;   // one level deep at most here
            node.Extra = n => { n.Visible = l.Visible; n.Extra["layer"] = l.Layer; };
            return go.transform;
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
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
