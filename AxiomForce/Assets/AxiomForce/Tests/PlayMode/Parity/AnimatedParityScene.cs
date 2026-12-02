using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Unity twin of <c>parity/godot/tests/p5_draw_animated.tscn</c> (Phase 5b, slice 6): eight
    /// <see cref="GodotAnimatedSprite2D"/> nodes with the cyber_shogun frames, created in the same order, at the same places
    /// and started the same way as <c>p5_draw_animated.gd</c>. Each one reports <c>anim</c>, <c>fr</c> and <c>playing</c>
    /// in the trace every frame, as Godot's recorder does for <c>AnimatedSprite2D</c>.
    /// </summary>
    public sealed class AnimatedParityScene : IParityScene
    {
        private const string FramesPath = "res://assets/characters/rendered/cyber_shogun.tres";
        private int _order;

        /// <summary>The animation state each sprite had before this tick's step: what Godot's recorder reports (see <see cref="Tick"/>).</summary>
        private readonly Dictionary<GodotAnimatedSprite2D, (string anim, int frame, bool playing)> _snap = new();

        /// <inheritdoc />
        public GameObject Root { get; }

        /// <inheritdoc />
        public Camera Camera { get; }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>Builds the camera, the backdrop and the eight animated sprites.</summary>
        public AnimatedParityScene()
        {
            Root = new GameObject("P5DrawAnimated");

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

            var bgGo = new GameObject("Polygon2D");
            bgGo.transform.SetParent(Root.transform, false);
            var bg = bgGo.AddComponent<GodotPolygon2D>();
            bg.Polygon = new[] { V(-960, -540), V(960, -540), V(960, 540), V(-960, 540) };
            bg.Color = new Color32(20, 24, 40, 255);
            bg.SortingOrder = _order++;

            var frames = GodotRes.Load<SpriteFramesData>(FramesPath);

            Anim(frames, V(-690, -200), "A1").Play("idle");
            Anim(frames, V(-230, -200), "A2").Play("running");
            Anim(frames, V(230, -200), "A3").Play("blade_dash");
            Anim(frames, V(690, -200), "A4").Play("sword_attack");

            var b1 = Anim(frames, V(-690, 200), "B1");
            b1.SpeedScale = 0.5f;
            b1.Play("running");
            Anim(frames, V(-230, 200), "B2").PlayBackwards("running");
            var b3 = Anim(frames, V(230, 200), "B3");
            b3.Animation = "falling";
            b3.Frame = 3;
            b3.FlipH = true;
            b3.Item.Modulate = new Color(1f, 0.6f, 0.6f, 0.8f);
            var b4 = Anim(frames, V(690, 200), "B4");
            b4.Centered = false;
            b4.Offset = V(-60, -90);
            b4.Play("karate_attack");

            // Godot has already run one process step on these nodes when the recorder first looks (the frame of _ready).
            foreach (var s in Root.GetComponentsInChildren<GodotAnimatedSprite2D>()) s.Player.Process(1.0 / 60.0);
        }

        /// <summary>Adds an animated sprite with the shogun frames at a Godot position under an explicit name, scaled so a 256 px frame is about 180 px.</summary>
        private GodotAnimatedSprite2D Anim(SpriteFramesData? frames, Vector2 godotPos, string nodeName)
        {
            var go = new GameObject(nodeName);
            go.transform.SetParent(Root.transform, false);
            Vector2 u = GodotSpace.ToUnity(godotPos);
            go.transform.localPosition = new Vector3(u.x, u.y, 0f);
            go.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
            var s = go.AddComponent<GodotAnimatedSprite2D>();
            s.SpriteFrames = frames;
            s.SortingOrder = _order++;
            var node = go.AddComponent<ParityNode2D>();
            node.TypeName = "AnimatedSprite2D";
            node.ParityPath = nodeName;
            node.Extra = n =>
            {
                var st = _snap.TryGetValue(s, out var v) ? v : (s.Animation, s.Frame, s.IsPlaying);
                n.Extra["anim"] = st.Item1;
                n.Extra["fr"] = st.Item2;
                n.Extra["playing"] = st.Item3;
            };
            return s;
        }

        /// <summary>
        /// Godot's recorder runs before the scene's nodes in each frame: its trace shows the state before that frame's
        /// animation step, while the screenshot (taken at the end of the frame) shows the state after it. So the trace
        /// reports a snapshot taken before the step and the picture is drawn from the stepped state. The runner calls this
        /// once per recorded frame instead of running Unity's Update.
        /// </summary>
        public void Tick(int tick)
        {
            foreach (var s in Root.GetComponentsInChildren<GodotAnimatedSprite2D>())
            {
                _snap[s] = (s.Animation, s.Frame, s.IsPlaying);
                s.Player.Process(1.0 / 60.0);
            }
        }

        /// <inheritdoc />
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc />
        public IReadOnlyList<ParityEvent> DrainEvents() => System.Array.Empty<ParityEvent>();
    }
}
