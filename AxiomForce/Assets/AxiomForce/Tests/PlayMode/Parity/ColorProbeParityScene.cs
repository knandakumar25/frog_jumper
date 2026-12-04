using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_color_probe.tscn</c>: float canvas colours drawn as opaque greys and as
    /// white at float alphas through a rectangle, a coloured polygon and a texture modulate, on a black panel. It
    /// checks that a float colour becomes the same 8-bit pixel as in Godot.
    /// </summary>
    public sealed class ColorProbeParityScene : IParityScene
    {
        private static readonly float[] Levels = { 0.5f, 0.55f, 0.6f, 0.123f, 0.9f, 0.3f, 0.7f, 0.001f, 0.999f, 0.0627f };
        private readonly string _white;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the drawing root and the camera at the origin.</summary>
        public ColorProbeParityScene()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "white4x4", filterMode = FilterMode.Bilinear };
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            _white = GodotCanvasItem.RegisterTexture(tex);

            Root = new GameObject("P5ColorProbe");
            var item = Root.AddComponent<GodotCanvasItem>();
            item.Draw = c => DrawAll(c, _white);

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
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();

        /// <summary>The same calls as <c>_draw</c> in <c>p5_color_probe.gd</c>.</summary>
        private static void DrawAll(GodotCanvas c, string white)
        {
            c.SetTransform(-960, -540, 0, 1, 1);
            c.DrawRect(0, 100, 1920, 900, new CanvasColor(0, 0, 0));
            for (int i = 0; i < Levels.Length; i++)
            {
                float v = Levels[i];
                float x = 100f + i * 170f;
                c.DrawRect(x, 150, 60, 60, CanvasColor.FromFloat(v, v, v));
                c.DrawRect(x, 350, 60, 60, CanvasColor.FromFloat(1, 1, 1, v));
                c.DrawColoredPolygon(new[] { x, 550, x + 60, 550, x + 60, 610, x, 610 }, CanvasColor.FromFloat(1, 1, 1, v));
                c.DrawTextureRect(white, x, 750, 60, 60, CanvasColor.FromFloat(1, 1, 1, v));
                c.DrawRect(x, 880, 60, 60, CanvasColor.FromFloat(0.37f, 0.52f, 0.81f));
                c.DrawRect(x, 880, 60, 60, CanvasColor.FromFloat(0.95f, 0.2f, 0.33f, v));
                c.DrawColoredPolygon(new[] { x, 950, x + 60, 950, x + 60, 990, x, 990 }, CanvasColor.FromFloat(0.37f, 0.52f, 0.81f));
                c.DrawTextureRect(white, x, 950, 60, 40, CanvasColor.FromFloat(0.95f, 0.2f, 0.33f, v));
            }
        }
    }
}
