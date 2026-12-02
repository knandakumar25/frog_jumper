using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_text.tscn</c> (Phase 5b, slice 10): the same strings drawn with the
    /// fallback font (Noto Sans) in the same order, sizes, alignments, widths and colours as <c>p5_draw_text.gd</c>.
    /// </summary>
    public sealed class TextParityScene : IParityScene
    {
        private static readonly string[] Strings = { "DEMOLITION BEACON", "DATA-BLADE", "EXTRACTION", "// SIGNAL LOCKED", "Hello, World! 0123456789", "AVATAR Type Wolf To.", "fi fl ffi office" };

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        /// <summary>Builds the root canvas item and the camera at the origin.</summary>
        public TextParityScene()
        {
            Root = new GameObject("P5DrawText");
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
            camNode.Extra = n => { n.Extra["cam"] = true; n.Extra["zoom"] = Vector2.one; n.Extra["center"] = n.Pos; };
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();

        private static readonly string[] FontNames = { "Orbitron-VariableFont", "Rajdhani-Bold", "Rajdhani-Medium", "Rajdhani-Regular", "ComicNeue-Regular", "ComicNeue-Bold" };

        /// <summary>One line per extra font at 18 and 28 px, as <c>_draw_fonts</c> in the Godot scene.</summary>
        private static void DrawFonts(GodotCanvas c)
        {
            float y = -400f;
            foreach (string name in FontNames)
            {
                GodotFont ft = GodotText.Load(name);
                c.DrawString(ft, 200, y, "AXIOM FORCE: Wolf To 0123 Hello", GodotHAlign.Left, -1, 18, new CanvasColor(240, 240, 240));
                c.DrawString(ft, 200, y + 30, "AXIOM FORCE: Wolf To 0123 Hello", GodotHAlign.Left, -1, 28, new CanvasColor(255, 200, 80));
                y += 80;
            }
        }

        /// <summary>Same calls, same order and same numbers as <c>_draw</c> in <c>p5_draw_text.gd</c>.</summary>
        private static void DrawAll(GodotCanvas c)
        {
            GodotFont f = GodotText.Fallback;
            c.DrawRect(-900, -500, 1800, 1000, new CanvasColor(20, 24, 40));
            float y = -420f;
            foreach (int size in new[] { 11, 15, 24 })
            {
                foreach (string s in Strings)
                {
                    c.DrawString(f, -860f, y, s, GodotHAlign.Left, -1f, size, new CanvasColor(240, 240, 240));
                    y += size + 10;
                }
                y += 24;
            }
            var cyan = new CanvasColor(0, 220, 255);
            c.DrawString(f, -860, 40, "LEFT in 300", GodotHAlign.Left, 300, 16, cyan);
            c.DrawString(f, -860, 70, "CENTER in 300", GodotHAlign.Center, 300, 16, cyan);
            c.DrawString(f, -860, 100, "RIGHT in 300", GodotHAlign.Right, 300, 16, cyan);
            c.DrawString(f, -860, 130, "CLIPPED to eighty pixels wide", GodotHAlign.Left, 80, 16, cyan);
            c.DrawString(f, -860, 160, "translucent", GodotHAlign.Left, -1, 20, new CanvasColor(255, 153, 51, 128));
            DrawFonts(c);
            c.SetTransform(300, 100, 0.3f, 1.5f, 1.5f);
            c.DrawString(f, 0, 0, "rotated and scaled", GodotHAlign.Left, -1, 20, new CanvasColor(120, 255, 160));
        }
    }
}
