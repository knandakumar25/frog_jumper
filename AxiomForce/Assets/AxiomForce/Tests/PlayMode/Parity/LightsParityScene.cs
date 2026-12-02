using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_lights.tscn</c> (Phase 5b, slice 8): the same lit rectangles and sprite,
    /// and <see cref="GodotLight2D"/> nodes created in the same order with the same colours, energies, scales, blend modes,
    /// rotation, offset and visibility as <c>p5_draw_lights.gd</c>.
    /// </summary>
    public sealed class LightsParityScene : IParityScene
    {
        private const string Prop = "res://assets/environment/shattered_aegis/fortress.png";
        private int _order;
        private GodotLightTexture? _lightTexture;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>Builds the camera, backdrop, lit items and lights.</summary>
        public LightsParityScene()
        {
            Root = new GameObject("P5DrawLights");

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

            Rect(V(0, 0), V(1920, 1080), new Color32(20, 24, 40, 255));

            // The game's light gradient: white to transparent white, radial from the centre to the top edge's middle.
            var gradient = new GodotGradient2D(new[] { 0f, 1f }, new[] { new[] { 1f, 1f, 1f, 1f }, new[] { 1f, 1f, 1f, 0f } });
            _lightTexture = GodotLightTexture.FromGradient(gradient, 64, 64, GodotGradientFill.Radial, V(0.5f, 0.5f), V(0.5f, 0f));

            // Lit items.
            Rect(V(-600, -170), V(300, 220), new Color32(90, 140, 200, 255));
            Rect(V(-100, -170), V(300, 220), new Color32(200, 200, 200, 255));
            Rect(V(-60, -120), V(160, 100), new Color32(255, 255, 255, 128));
            Rect(V(360, -170), V(380, 220), new Color32(120, 200, 120, 255));
            var go = new GameObject("Sprite2D");
            go.transform.SetParent(Root.transform, false);
            Vector2 u = GodotSpace.ToUnity(V(360, -170));
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            go.transform.localScale = new Vector3(0.4f, 0.4f, 1f);
            var sprite = go.AddComponent<GodotSprite2D>();
            sprite.Texture = Prop;
            sprite.SortingOrder = _order++;
            Rect(V(-600, 210), V(300, 220), new Color32(200, 120, 120, 255));
            Rect(V(-100, 210), V(300, 220), new Color32(120, 120, 200, 255));
            Rect(V(300, 210), V(300, 220), new Color32(200, 200, 120, 255));
            Rect(V(700, -60), V(160, 160), new Color32(180, 180, 180, 255));
            Rect(V(700, 260), V(200, 200), new Color32(160, 100, 200, 255));

            // Lights.
            Light(V(-600, -170), new Color(1f, 1f, 1f, 1f), 0.85f, 4f);
            Light(V(-100, -170), new Color(1f, 0.15f, 0.2f, 1f), 3.5f, 3f);
            Light(V(300, -170), new Color(0f, 0.94f, 1f, 1f), 1.2f, 5f);
            Light(V(420, -170), new Color(1f, 0.6f, 0f, 1f), 1f, 4f);
            Light(V(-600, 210), new Color(1f, 1f, 1f, 1f), 1f, 4f).BlendMode = GodotLightBlend.Sub;
            Light(V(-100, 210), new Color(0.2f, 1f, 0.3f, 1f), 1f, 3f).BlendMode = GodotLightBlend.Mix;
            var rot = Light(V(300, 210), new Color(1f, 1f, 1f, 1f), 1f, 4f);
            // Godot rotates clockwise on screen, Unity counter-clockwise: the Z angle has the opposite sign.
            rot.transform.localRotation = Quaternion.Euler(0f, 0f, -0.5f * Mathf.Rad2Deg);
            rot.transform.localScale = new Vector3(2f, 1f, 1f);
            Light(V(700, -60), new Color(1f, 1f, 1f, 1f), 2f, 4f).gameObject.SetActive(false);
            Light(V(700, 260), new Color(1f, 0.2f, 1f, 1f), 1.5f, 3f).Offset = V(60, 40);
        }

        /// <summary>Adds a filled rectangle centred on a Godot position.</summary>
        private void Rect(Vector2 centre, Vector2 size, Color32 color)
        {
            var go = new GameObject("Polygon2D");
            go.transform.SetParent(Root.transform, false);
            Vector2 u = GodotSpace.ToUnity(centre);
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            var p = go.AddComponent<GodotPolygon2D>();
            Vector2 h = size / 2f;
            p.Polygon = new[] { V(-h.x, -h.y), V(h.x, -h.y), V(h.x, h.y), V(-h.x, h.y) };
            p.Color = color;
            p.SortingOrder = _order++;
        }

        /// <summary>Adds a point light with the shared radial texture.</summary>
        private GodotLight2D Light(Vector2 pos, Color color, float energy, float scale)
        {
            var go = new GameObject("PointLight2D");
            go.transform.SetParent(Root.transform, false);
            Vector2 u = GodotSpace.ToUnity(pos);
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            var l = go.AddComponent<GodotLight2D>();
            l.Texture = _lightTexture;
            l.LightColor = color;
            l.Energy = energy;
            l.TextureScale = scale;
            return l;
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
