using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_label.tscn</c> (Phase 5b, slice 11): the same labels, with the same
    /// text, positions, sizes and theme overrides as <c>SPECS</c> in <c>p5_draw_label.gd</c>, over the same backdrop
    /// and box rectangles.
    /// </summary>
    public sealed class LabelParityScene : IParityScene
    {
        private const string Sentence = "Operative Wolf, the beacon is armed. Reach the extraction point before the grid locks down.";

        /// <summary>One label row: name, top-left position, size (zero = none), text and how to set it up.</summary>
        private sealed class Spec
        {
            public string Name = "";
            public Vector2 Pos, Size;
            public string Text = "";
            public System.Action<GodotLabel>? Setup;
        }

        private static Spec S(string name, float x, float y, float w, float h, string text, System.Action<GodotLabel>? setup = null) =>
            new Spec { Name = name, Pos = new Vector2(x, y), Size = new Vector2(w, h), Text = text, Setup = setup };

        /// <summary>Same rows, same order as <c>SPECS</c> in the Godot scene.</summary>
        private static readonly Spec[] Specs =
        {
            S("plain", -860, -470, 0, 0, "Plain label, default theme"),
            S("left_box", -860, -420, 300, 40, "LEFT"),
            S("center_box", -860, -370, 300, 40, "CENTER", l => l.HorizontalAlignment = GodotHAlign.Center),
            S("right_box", -860, -320, 300, 40, "RIGHT", l => l.HorizontalAlignment = GodotHAlign.Right),
            S("vcenter_box", -860, -270, 300, 70, "V CENTER", l => { l.HorizontalAlignment = GodotHAlign.Center; l.VerticalAlignment = GodotVAlign.Center; }),
            S("multiline", -860, -180, 0, 0, "First line\nSecond line here\nThird"),
            S("multi_center", -540, -180, 260, 100, "ONE\nTWO LINES\nTHREE", l => { l.HorizontalAlignment = GodotHAlign.Center; l.VerticalAlignment = GodotVAlign.Center; }),
            S("wrap_word", -860, -50, 260, 0, Sentence, l => l.AutowrapMode = GodotAutowrap.Word),
            S("wrap_smart", -560, -50, 260, 0, Sentence, l => l.AutowrapMode = GodotAutowrap.WordSmart),
            S("wrap_center", -260, -50, 260, 160, Sentence, l => { l.AutowrapMode = GodotAutowrap.WordSmart; l.HorizontalAlignment = GodotHAlign.Center; l.VerticalAlignment = GodotVAlign.Center; }),
            S("wrap_long_word", -860, 150, 120, 0, "Unbreakablesuperlongword and more", l => l.AutowrapMode = GodotAutowrap.WordSmart),
            S("ellipsis", -860, 260, 170, 30, "THIS TEXT IS TOO LONG TO FIT", l => l.TextOverrunBehavior = GodotOverrun.TrimEllipsis),
            S("upper", -860, 300, 0, 0, "uppercase me, please", l => l.Uppercase = true),
            S("big_color", -860, 340, 0, 0, "Size 28 amber", l => { l.FontSize = 28; l.FontColor = new Color32(255, 190, 60, 255); }),
            S("shadow", -860, 400, 0, 0, "Shadowed text", l => { l.FontSize = 22; l.ShadowColor = new Color32(0, 0, 0, 200); l.ShadowOffset = new Vector2Int(1, 2); }),
            S("modulate", -860, 440, 0, 0, "Half transparent", l => { l.FontSize = 20; l.Item.Modulate = new Color(1f, 1f, 1f, 0.5f); }),
            S("rajdhani", 100, -470, 0, 0, "RAJDHANI BOLD 28", l => { l.Font = GodotText.Load("Rajdhani-Bold"); l.FontSize = 28; }),
            S("orbitron", 100, -420, 500, 50, "ORBITRON CENTER", l => { l.Font = GodotText.Load("Orbitron-VariableFont"); l.FontSize = 22; l.HorizontalAlignment = GodotHAlign.Center; l.VerticalAlignment = GodotVAlign.Center; }),
            S("comic_wrap", 100, -350, 330, 0, Sentence, l => { l.Font = GodotText.Load("ComicNeue-Bold"); l.FontSize = 18; l.AutowrapMode = GodotAutowrap.WordSmart; l.HorizontalAlignment = GodotHAlign.Center; }),
            S("medium_right", 100, -200, 400, 0, "Rajdhani Medium right aligned", l => { l.Font = GodotText.Load("Rajdhani-Medium"); l.FontSize = 20; l.HorizontalAlignment = GodotHAlign.Right; }),
            S("small", 100, -150, 0, 0, "Small 11 px label text", l => l.FontSize = 11),
            S("wrap_small", 100, -120, 200, 0, Sentence, l => { l.FontSize = 12; l.AutowrapMode = GodotAutowrap.Word; l.FontColor = new Color32(0, 220, 255, 255); }),
        };

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the backdrop, the camera and every label (children draw after the parent, as in Godot).</summary>
        public LabelParityScene()
        {
            Root = new GameObject("P5DrawLabel");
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
            foreach (Spec spec in Specs)
            {
                var go = new GameObject(spec.Name);
                go.transform.SetParent(Root.transform, false);
                Vector2 u = GodotSpace.ToUnity(spec.Pos);
                go.transform.localPosition = new Vector3(u.x, u.y, 0f);
                var label = go.AddComponent<GodotLabel>();
                label.Text = spec.Text;
                spec.Setup?.Invoke(label);
                label.Size = spec.Size;
                label.SortingOrder = order++;
            }
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();

        /// <summary>Same as <c>_draw</c> in the Godot scene: the backdrop, then each sized label's box (4 px tall when only a width is set).</summary>
        private static void DrawBoxes(GodotCanvas c)
        {
            c.DrawRect(-900, -500, 1800, 1000, new CanvasColor(20, 24, 40));
            foreach (Spec spec in Specs)
            {
                if (spec.Size == Vector2.zero) continue;
                c.DrawRect(spec.Pos.x, spec.Pos.y, spec.Size.x, spec.Size.y == 0 ? 4 : spec.Size.y, new CanvasColor(50, 60, 90));
            }
        }
    }
}
