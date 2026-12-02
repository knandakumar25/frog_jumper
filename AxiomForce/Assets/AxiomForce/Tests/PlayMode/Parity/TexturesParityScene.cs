using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_textures.tscn</c> (Phase 5b, slice 3): textured rectangles,
    /// drawn in the same order with the same arguments as <c>p5_draw_textures.gd</c>.
    /// </summary>
    public sealed class TexturesParityScene : IParityScene
    {
        private const string Layer = "res://assets/images/menu_backdrops/";
        private const string Frame = "res://assets/textures/cyber_speech_frame.png";

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the root canvas item and the camera at the origin.</summary>
        public TexturesParityScene()
        {
            Root = new GameObject("P5DrawTextures");
            var item = Root.AddComponent<GodotCanvasItem>();
            item.Draw = DrawAll;
            item.SortingOrder = 0;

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

        /// <summary>Same calls, same order and same numbers as <c>_draw</c> in <c>p5_draw_textures.gd</c>.</summary>
        private static void DrawAll(GodotCanvas c)
        {
            c.DrawRect(-960, -540, 1920, 1080, new CanvasColor(7, 13, 23));
            const float cover = 1.025f;
            float o = (1920f - 1920f * cover) * 0.5f;
            float oy = (1080f - 1080f * cover) * 0.5f;
            c.SetTransform(-960 + o, -540 + oy, 0f, cover, cover);
            c.DrawTextureRect(Layer + "city_base.png", 0, 0, 1920, 1080, new CanvasColor(255, 255, 255));
            c.DrawTextureRect(Layer + "city_structure.png", 5.5f, -2.25f, 1920, 1080, new CanvasColor(255, 255, 255));
            c.DrawTextureRect(Layer + "city_lights.png", 5.5f, -2.25f, 1920, 1080, new CanvasColor(255, 255, 255, (byte)System.Math.Round(0.9f * 255f)));
            c.SetTransform(0, 0, 0, 1, 1);

            c.DrawTextureRect(Frame, -900, -500, 256, 160, new CanvasColor(255, 255, 255));
            c.DrawTextureRect(Frame, -620, -500, 200, 200, new CanvasColor(255, (byte)System.Math.Round(0.6f * 255f), (byte)System.Math.Round(0.3f * 255f), (byte)System.Math.Round(0.8f * 255f)));
            c.DrawTextureRectRegion(Frame, -380, -500, 160, 100, 40f / 512f, 30f / 320f, 280f / 512f, 180f / 320f, new CanvasColor(255, 255, 255));
            c.DrawTextureRect(Frame, -180, -340, -256, 160, new CanvasColor(255, 255, 255));
            c.DrawTextureRect(Frame, 100, -500, 256, -160, new CanvasColor(255, 255, 255));
        }
    }
}
