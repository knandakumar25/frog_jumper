using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_shaders.tscn</c> (Phase 5b, slice 9): two sprites with the dialogue
    /// bubble shader (idle, and transmitting with a pulse and wide aberration) and a full-view polygon with the scanline
    /// shader, over a plain backdrop. Godot's <c>TIME</c> is driven from the recorded tick.
    /// </summary>
    public sealed class ShadersParityScene : IParityScene
    {
        private const string Prop = "res://assets/environment/shattered_aegis/fortress.png";
        private int _order;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>Builds the camera, backdrop, bubble sprites and scanline overlay in draw order.</summary>
        public ShadersParityScene()
        {
            Root = new GameObject("P5DrawShaders");
            var cam = new GameObject("Camera");
            cam.transform.SetParent(Root.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -10f);
            Camera = cam.AddComponent<Camera>();
            var camNode = cam.AddComponent<ParityNode2D>();
            camNode.TypeName = "Camera2D";
            camNode.ParityPath = "Camera";
            camNode.Extra = n => { n.Extra["cam"] = true; n.Extra["zoom"] = Vector2.one; n.Extra["center"] = n.Pos; };

            Rect(new Color32(40, 50, 80, 255), null);

            Shader bubble = Resources.Load<Shader>("Shaders/CyberDialogueBubble");
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Sprite2D");
                go.transform.SetParent(Root.transform, false);
                Vector2 u = GodotSpace.ToUnity(V(-400 + 800 * i, 0));
                go.transform.localPosition = new Vector3(u.x, u.y, 0f);
                go.transform.localScale = new Vector3(1.2f, 1.2f, 1f);
                var sprite = go.AddComponent<GodotSprite2D>();
                sprite.Texture = Prop;
                sprite.SortingOrder = _order++;
                sprite.Item.CustomShader = bubble;
                if (i == 1)
                {
                    sprite.Item.ShaderMaterial!.SetShaderParameter("transmission_pulse", 0.9f);
                    sprite.Item.ShaderMaterial!.SetShaderParameter("aberration_amount", 0.012f);
                }
            }

            Rect(Color.white, Resources.Load<Shader>("Shaders/CyberScanlines"));
        }

        /// <summary>Adds a rectangle covering the whole 1920 x 1080 view, with an optional custom shader and its scanline settings.</summary>
        private void Rect(Color32 color, Shader? shader)
        {
            var go = new GameObject("Polygon2D");
            go.transform.SetParent(Root.transform, false);
            var p = go.AddComponent<GodotPolygon2D>();
            p.Polygon = new[] { V(-960, -540), V(960, -540), V(960, 540), V(-960, 540) };
            p.Color = color;
            p.SortingOrder = _order++;
            if (shader == null) return;
            var item = go.GetComponent<GodotCanvasItem>();
            item.CustomShader = shader;
            item.ShaderMaterial!.SetShaderParameter("scanline_opacity", 0.3f);
            item.ShaderMaterial!.SetShaderParameter("vignette_intensity", 0.8f);
        }

        /// <inheritdoc />
        /// <remarks>Godot's TIME at a recorded frame is the movie clock: one 60th of a second per frame.</remarks>
        public void Tick(int tick) => GodotShaderGlobals.Override = tick / 60.0;

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
