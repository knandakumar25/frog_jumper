using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_outline.tscn</c> (Phase 5b, slice 11 part 2): the same labels with
    /// text outlines and shadow outlines, with the same text, positions and theme overrides as <c>SPECS</c> in
    /// <c>p5_draw_outline.gd</c>, over the same grey backdrop.
    /// </summary>
    public sealed class OutlineParityScene : IParityScene
    {
        private static readonly Color32 Black = new Color32(0, 0, 0, 220);

        /// <summary>One row: name, top-left position, text and how to set the label up.</summary>
        private static readonly (string name, float x, float y, string text, System.Action<GodotLabel> setup)[] Specs =
        {
            ("o1_16", -860, -470, "Outline 1 at 16", l => l.OutlineSize = 1),
            ("o3_16", -860, -430, "Outline 3 at 16", l => l.OutlineSize = 3),
            ("o4_20", -860, -390, "Outline 4 at 20", l => { l.OutlineSize = 4; l.FontSize = 20; }),
            ("o6_24", -860, -340, "Outline 6 at 24", l => { l.OutlineSize = 6; l.FontSize = 24; }),
            ("o8_32", -860, -280, "Outline 8 at 32", l => { l.OutlineSize = 8; l.FontSize = 32; }),
            ("o10_48", -860, -210, "Outline 10 at 48", l => { l.OutlineSize = 10; l.FontSize = 48; }),
            ("o5_red", -860, -110, "Red outline 5", l => { l.OutlineSize = 5; l.FontSize = 28; l.OutlineColor = new Color32(220, 30, 40, 255); }),
            ("o4_trans", -860, -50, "Translucent outline 4", l => { l.OutlineSize = 4; l.FontSize = 28; l.OutlineColor = new Color32(0, 200, 255, 120); }),
            ("o4_dark_text", -860, 10, "Dark text, light outline", l => { l.OutlineSize = 4; l.FontSize = 26; l.FontColor = new Color32(20, 24, 40, 255); l.OutlineColor = new Color32(240, 240, 240, 255); }),
            ("shadow_default", -860, 80, "Shadow, outline 1 (default)", l => { l.FontSize = 24; l.ShadowColor = Black; l.ShadowOffset = new Vector2Int(3, 3); }),
            ("shadow_0", -860, 130, "Shadow, outline 0", l => { l.FontSize = 24; l.ShadowColor = Black; l.ShadowOffset = new Vector2Int(3, 3); l.ShadowOutlineSize = 0; }),
            ("shadow_4", -860, 180, "Shadow, outline 4", l => { l.FontSize = 24; l.ShadowColor = new Color32(200, 40, 200, 220); l.ShadowOffset = new Vector2Int(3, 3); l.ShadowOutlineSize = 4; }),
            ("both", -860, 240, "Outline 4 and shadow", l => { l.FontSize = 28; l.OutlineSize = 4; l.ShadowColor = new Color32(0, 0, 0, 200); l.ShadowOffset = new Vector2Int(1, 2); }),
            ("rajdhani", 100, -470, "RAJDHANI OUTLINE 8", l => { l.Font = GodotText.Load("Rajdhani-Bold"); l.FontSize = 36; l.OutlineSize = 8; l.OutlineColor = new Color32(10, 10, 30, 255); }),
            ("orbitron", 100, -400, "ORBITRON OUTLINE 4", l => { l.Font = GodotText.Load("Orbitron-VariableFont"); l.FontSize = 28; l.OutlineSize = 4; l.OutlineColor = new Color32(0, 120, 255, 255); }),
            ("comic", 100, -340, "Comic outline 6", l => { l.Font = GodotText.Load("ComicNeue-Bold"); l.FontSize = 30; l.OutlineSize = 6; }),
            ("huge", 100, -270, "Wg 10", l => { l.FontSize = 96; l.OutlineSize = 10; l.OutlineColor = new Color32(255, 140, 0, 255); }),
        };

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the backdrop, the camera and every label (children draw after the parent, as in Godot).</summary>
        public OutlineParityScene()
        {
            Root = new GameObject("P5DrawOutline");
            var item = Root.AddComponent<GodotCanvasItem>();
            item.Draw = c => c.DrawRect(-900, -500, 1800, 1000, new CanvasColor(90, 100, 120));
            item.SortingOrder = 0;

            var cam = new GameObject("Camera");
            cam.transform.SetParent(Root.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -10f);
            Camera = cam.AddComponent<Camera>();
            var camNode = cam.AddComponent<ParityNode2D>();
            camNode.TypeName = "Camera2D";
            camNode.ParityPath = "Camera";
            camNode.Extra = n => { n.Extra["cam"] = true; n.Extra["zoom"] = Vector2.one; n.Extra["center"] = n.Pos; };

            int order = 1;
            foreach (var spec in Specs)
            {
                var go = new GameObject(spec.name);
                go.transform.SetParent(Root.transform, false);
                Vector2 u = GodotSpace.ToUnity(new Vector2(spec.x, spec.y));
                go.transform.localPosition = new Vector3(u.x, u.y, 0f);
                var label = go.AddComponent<GodotLabel>();
                label.Text = spec.text;
                spec.setup(label);
                label.SortingOrder = order++;
            }
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
