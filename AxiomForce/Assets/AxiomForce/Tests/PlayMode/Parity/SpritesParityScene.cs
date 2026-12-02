using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_sprites.tscn</c> (Phase 5b, slice 5): <see cref="GodotSprite2D"/> nodes
    /// created in the same order, at the same places, with the same values as <c>p5_draw_sprites.gd</c>. A plain Godot
    /// <c>Node2D</c> that only carries modulate or a filter is a <see cref="GodotCanvasItem"/> with no drawing.
    /// </summary>
    public sealed class SpritesParityScene : IParityScene
    {
        private const string Fortress = "res://assets/environment/shattered_aegis/fortress.png";
        private const string Civilians = "res://assets/environment/shattered_aegis/civilians.png";
        private const string Sheet = "res://assets/world/operative_0.png";

        private int _order;

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>Builds the camera, the backdrop and every sprite.</summary>
        public SpritesParityScene()
        {
            Root = new GameObject("P5DrawSprites");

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

            var bg = NewNode(Root.transform, "Backdrop", V(0, 0)).AddComponent<GodotPolygon2D>();
            bg.Polygon = new[] { V(-960, -540), V(960, -540), V(960, 540), V(-960, 540) };
            bg.Color = new Color32(20, 24, 40, 255);
            bg.SortingOrder = _order++;

            // Row A.
            var a1 = Sprite(Root.transform, Fortress, V(-650, -330));
            a1.transform.localScale = Scale(V(400, 200), a1);
            a1.Item.TextureFilter = GodotTextureFilter.Nearest;
            var a2 = Sprite(Root.transform, Fortress, V(-200, -330));
            a2.transform.localScale = Scale(V(400, 200), a2);
            a2.Item.TextureFilter = GodotTextureFilter.Linear;
            var a3 = Sprite(Root.transform, Civilians, V(250, -330));
            a3.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
            var a4 = Sprite(Root.transform, Fortress, V(720, -330));
            a4.RegionEnabled = true;
            a4.RegionRect = new Rect(100, 100, 200, 150);

            // Row B: the operative sheet is 4 columns x 8 rows.
            int[] frames = { 0, 5, 13, 31 };
            for (int i = 0; i < frames.Length; i++) SheetSprite(Root.transform, V(-700 + i * 140, -20), frames[i]);
            SheetSprite(Root.transform, V(-140, -20), 5).FlipH = true;
            SheetSprite(Root.transform, V(0, -20), 5).FlipV = true;
            var fhv = SheetSprite(Root.transform, V(140, -20), 5);
            fhv.FlipH = true; fhv.FlipV = true;
            var nc = SheetSprite(Root.transform, V(280, -20), 13);
            nc.Centered = false; nc.Offset = V(10, 10);
            var nearestSheet = SheetSprite(Root.transform, V(420, -20), 13);
            nearestSheet.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
            nearestSheet.Item.TextureFilter = GodotTextureFilter.Nearest;

            // Row C: modulate and filter inheritance.
            var m1 = Sprite(Root.transform, Fortress, V(-700, 250));
            m1.transform.localScale = new Vector3(0.25f, 0.25f, 1f);
            m1.Item.Modulate = new Color(1f, 0.5f, 0.5f, 0.7f);
            var m2 = Sprite(Root.transform, Fortress, V(-540, 250));
            m2.transform.localScale = new Vector3(0.25f, 0.25f, 1f);
            m2.Item.SelfModulate = new Color(0.5f, 0.5f, 1f, 0.8f);
            var holder = NewNode(Root.transform, "Holder", V(-380, 250));
            holder.AddComponent<GodotCanvasItem>().Modulate = new Color(0.5f, 1f, 0.5f, 0.6f);
            var c1 = Sprite(holder.transform, Fortress, V(0, 0));
            c1.transform.localScale = new Vector3(0.25f, 0.25f, 1f);
            var c2 = Sprite(holder.transform, Fortress, V(140, 0));
            c2.transform.localScale = new Vector3(0.25f, 0.25f, 1f);
            c2.Item.SelfModulate = new Color(1f, 1f, 0.2f, 0.5f);
            var filt = NewNode(Root.transform, "Filter", V(-60, 250));
            filt.AddComponent<GodotCanvasItem>().TextureFilter = GodotTextureFilter.Nearest;
            var f1 = Sprite(filt.transform, Fortress, V(0, 0));
            f1.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
            var f2 = Sprite(filt.transform, Fortress, V(140, 0));
            f2.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
            f2.Item.TextureFilter = GodotTextureFilter.Linear;
            var spin = Sprite(Root.transform, Fortress, V(500, 250));
            spin.transform.localRotation = Quaternion.Euler(0f, 0f, -0.4f * Mathf.Rad2Deg);
            spin.transform.localScale = new Vector3(0.35f, 0.2f, 1f);
            spin.Item.TextureFilter = GodotTextureFilter.Nearest;
        }

        private static Vector3 Scale(Vector2 size, GodotSprite2D s)
            => new Vector3(size.x / s.TextureSize.x, size.y / s.TextureSize.y, 1f);

        private static GameObject NewNode(Transform parent, string name, Vector2 godotPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector2 u = GodotSpace.ToUnity(godotPos);
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            return go;
        }

        private GodotSprite2D Sprite(Transform parent, string texture, Vector2 pos)
        {
            var go = NewNode(parent, "Sprite2D", pos);
            var s = go.AddComponent<GodotSprite2D>();
            s.Texture = texture;
            s.SortingOrder = _order++;
            return s;
        }

        private GodotSprite2D SheetSprite(Transform parent, Vector2 pos, int frame)
        {
            var s = Sprite(parent, Sheet, pos);
            s.Hframes = 4; s.Vframes = 8; s.Frame = frame;
            s.Offset = V(0, -23);
            s.transform.localScale = new Vector3(0.65f, 0.65f, 1f);
            return s;
        }

        /// <inheritdoc />
        public void Tick(int tick) { }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
