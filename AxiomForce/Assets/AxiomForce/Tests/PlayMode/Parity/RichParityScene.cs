using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_rich.tscn</c> (Phase 5b, slice 12): the same rich labels, set up like
    /// <c>InputGlyphText.CreateLabel</c>, with the same BBCode, positions, widths and overrides as <c>_specs</c> in
    /// <c>p5_draw_rich.gd</c>, over the same backdrop and boxes.
    /// </summary>
    public sealed class RichParityScene : IParityScene
    {
        private const string Img = "res://assets/ui/input_prompts/xbox_series/";
        private const string Sentence = "Operative Wolf, the beacon is armed. Reach the extraction point before the grid locks down.";
        private static readonly string A = "[img height=22]" + Img + "face_south.png[/img]";
        private static readonly string B = "[img height=27]" + Img + "face_east.png[/img]";
        private static readonly string Lt = "[img height=27]" + Img + "trigger_left.png[/img]";
        private static readonly Color32 Dialogue = new Color32(235, 245, 255, 255);   // Color(0.92, 0.96, 1) in 8 bits

        /// <summary>Same rows and order as <c>_specs</c> in the Godot scene: name, position, width, height (0 = fit content), text, setup.</summary>
        private static readonly (string name, float x, float y, float w, float h, string text, System.Action<GodotRichTextLabel>? setup)[] Specs =
        {
            ("plain", -860, -470, 400, 0, "Plain rich text at sixteen", null),
            ("img_inline", -860, -430, 400, 0, "Press " + A + " to jump", null),
            ("img_wrap", -860, -370, 220, 0, "Hold " + Lt + " and press " + B + " to dash through the laser grid", l => l.FontSize = 20),
            ("center_img", -860, -230, 500, 0, "PRESS " + B + " TO START", l => { l.FontSize = 20; l.Font = GodotText.Load("Orbitron-VariableFont"); l.DefaultColor = new Color32(0, 240, 255, 242); l.HorizontalAlignment = GodotHAlign.Center; }),
            ("story", -860, -170, 600, 0, "[center][color=#00FF00]LOS ANGELES, 2157[/color][/center]\n\n" + Sentence, l => { l.FontSize = 23; l.Font = GodotText.Load("Rajdhani-Medium"); l.DefaultColor = Dialogue; }),
            ("escapes", -860, -20, 400, 0, "[lb]Q[rb] Quit  [lb]ESC[rb] Back", null),
            ("typewriter", -860, 20, 500, 0, Sentence, l => { l.FontSize = 23; l.Font = GodotText.Load("Rajdhani-Medium"); l.DefaultColor = Dialogue; l.VisibleCharacters = 53; }),
            ("button_overlay", -860, 120, 300, 50, "Confirm " + A, l => { l.HorizontalAlignment = GodotHAlign.Center; l.VerticalAlignment = GodotVAlign.Center; l.FitContent = false; }),
            ("outline", -860, 200, 500, 0, "Outlined rich text " + A, l => { l.FontSize = 22; l.OutlineSize = 4; l.OutlineColor = new Color32(10, 10, 30, 255); }),
            ("shadow", -860, 250, 500, 0, "Shadowed rich text", l => { l.FontSize = 22; l.ShadowColor = new Color32(0, 0, 0, 200); }),
            ("big_img", 100, -470, 600, 0, "Big [img height=38]" + Img + "face_north.png[/img] prompt at 28", l => l.FontSize = 28),
            ("two_lines", 100, -400, 600, 0, "First paragraph\nSecond paragraph " + A, l => l.FontSize = 18),
            ("help", 100, -320, 260, 0, "Move [img height=22]" + Img + "stick_left_left.png[/img] Jump " + A + " Attack [img height=22]" + Img + "face_west.png[/img] Pause [img height=22]" + Img + "start.png[/img]", null),
        };

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the backdrop, the camera and every label (children draw after the parent, as in Godot).</summary>
        public RichParityScene()
        {
            Root = new GameObject("P5DrawRich");
            var item = Root.AddComponent<GodotCanvasItem>();
            item.Draw = DrawBoxes;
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
                var label = go.AddComponent<GodotRichTextLabel>();
                label.FitContent = true;   // InputGlyphText.CreateLabel
                spec.setup?.Invoke(label);
                label.Text = spec.text;
                label.Size = new Vector2(spec.w, spec.h);
                label.SortingOrder = order++;
            }
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();

        /// <summary>Same as <c>_draw</c> in the Godot scene: the backdrop, then each label's box (4 px tall for fit-content labels).</summary>
        private static void DrawBoxes(GodotCanvas c)
        {
            c.DrawRect(-900, -500, 1800, 1000, new CanvasColor(20, 24, 40));
            foreach (var spec in Specs)
                c.DrawRect(spec.x, spec.y, spec.w, spec.h > 0 ? spec.h : 4, new CanvasColor(50, 60, 90));
        }
    }
}
