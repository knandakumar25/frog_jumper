using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a Godot <c>AnimatedSprite2D</c>: plays the animations of a <see cref="SpriteFramesData"/> with
    /// Godot's timing, and draws the current frame through its <see cref="GodotCanvasItem"/> (so <c>modulate</c> and
    /// <c>texture_filter</c> work as on any canvas item).
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 6. All timing and signal logic is in <see cref="GodotAnimationPlayer"/> (a port of Godot 4.7.2
    /// <c>animated_sprite_2d.cpp</c>); this component adds the drawing and steps the player once per frame with
    /// <see cref="Time.deltaTime"/> (fixed at 1/60 in the parity harness), early in the frame like Godot's internal process.
    /// Drawing follows <c>NOTIFICATION_DRAW</c>: the frame's whole atlas slice is drawn at the node origin, minus half its
    /// size when <see cref="Centered"/>, plus <see cref="Offset"/>; a flip is a negative destination size.
    /// Not supported: <c>autoplay</c> is applied by <see cref="Autoplay"/> in <c>Start</c> (Godot's <c>NOTIFICATION_READY</c>),
    /// and ping-pong loops cannot occur because the converted data only records loop on or off.
    /// </remarks>
    [RequireComponent(typeof(GodotCanvasItem))]
    [DefaultExecutionOrder(-900)]
    public sealed class GodotAnimatedSprite2D : MonoBehaviour
    {
        /// <summary>Adapts <see cref="SpriteFramesData"/> to the interface the player reads.</summary>
        private sealed class Source : IGodotAnimationSource
        {
            private readonly SpriteFramesData _data;
            public Source(SpriteFramesData data) => _data = data;
            public bool HasAnimation(string name) => _data.Find(name) != null;
            public int GetFrameCount(string name) => _data.Find(name)?.frames.Count ?? 0;
            public double GetSpeed(string name) => _data.Find(name)?.speed ?? 0.0;
            public GodotLoopMode GetLoopMode(string name) => (_data.Find(name)?.loop ?? false) ? GodotLoopMode.Linear : GodotLoopMode.None;

            public double GetFrameDuration(string name, int frame)
            {
                var a = _data.Find(name);
                return a == null || frame < 0 || frame >= a.frames.Count ? 1.0 : a.frames[frame].duration;
            }
        }

        private GodotCanvasItem? _item;
        private SpriteFramesData? _data;
        private bool _centered = true;
        private Vector2 _offset;
        private bool _flipH;
        private bool _flipV;

        /// <summary>The timing and state; its events are Godot's signals.</summary>
        public GodotAnimationPlayer Player { get; } = new GodotAnimationPlayer();

        /// <summary>Godot <c>autoplay</c>: an animation to start in <c>Start</c> (empty for none).</summary>
        public string Autoplay = "";

        /// <summary>The canvas item that holds the drawing, modulate and filter.</summary>
        public GodotCanvasItem Item
        {
            get
            {
                if (_item == null)
                {
                    _item = GetComponent<GodotCanvasItem>();
                    _item.Draw = DrawFrame;
                    Player.Redraw += _item.QueueRedraw;
                }
                return _item;
            }
        }

        private void Awake() => Item.QueueRedraw();

        /// <summary>Godot <c>sprite_frames</c>. Setting it picks the first animation if the current one is missing, then stops.</summary>
        public SpriteFramesData? SpriteFrames
        {
            get => _data;
            set
            {
                _ = Item;
                _data = value;
                string? first = value != null && value.animations.Count > 0 ? value.animations[0].name : null;
                Player.SetSpriteFrames(value == null ? null : new Source(value), first);
                Item.QueueRedraw();
            }
        }

        /// <summary>Godot <c>animation</c>.</summary>
        public string Animation { get => Player.Animation; set => Player.Animation = value; }

        /// <summary>Godot <c>frame</c>.</summary>
        public int Frame { get => Player.Frame; set => Player.Frame = value; }

        /// <summary>Godot <c>frame_progress</c>.</summary>
        public float FrameProgress { get => (float)Player.FrameProgress; set => Player.FrameProgress = value; }

        /// <summary>Godot <c>speed_scale</c>.</summary>
        public float SpeedScale { get => Player.SpeedScale; set => Player.SpeedScale = value; }

        /// <summary>Godot <c>is_playing()</c>.</summary>
        public bool IsPlaying => Player.IsPlaying;

        /// <summary>Godot <c>centered</c> (default true).</summary>
        public bool Centered { get => _centered; set { _centered = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>offset</c>.</summary>
        public Vector2 Offset { get => _offset; set { _offset = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>flip_h</c>.</summary>
        public bool FlipH { get => _flipH; set { _flipH = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>flip_v</c>.</summary>
        public bool FlipV { get => _flipV; set { _flipV = value; Item.QueueRedraw(); } }

        /// <summary>Draw order among 2D renderers.</summary>
        public int SortingOrder { get => Item.SortingOrder; set => Item.SortingOrder = value; }

        /// <summary>Godot <c>play(name, custom_speed, from_end)</c>.</summary>
        public void Play(string? name = null, float customSpeed = 1f, bool fromEnd = false) => Player.Play(name, customSpeed, fromEnd);

        /// <summary>Godot <c>play_backwards(name)</c>.</summary>
        public void PlayBackwards(string? name = null) => Player.PlayBackwards(name);

        /// <summary>Godot <c>pause()</c>.</summary>
        public void Pause() => Player.Pause();

        /// <summary>Godot <c>stop()</c>.</summary>
        public void Stop() => Player.Stop();

        /// <summary>Godot's <c>NOTIFICATION_READY</c>: plays the autoplay animation when it exists.</summary>
        private void Start()
        {
            if (Autoplay.Length > 0 && _data != null && _data.Find(Autoplay) != null) Player.Play(Autoplay);
        }

        /// <summary>Godot's internal process: advances the animation by this frame's time.</summary>
        private void Update() => Player.Process(Time.deltaTime);

        /// <summary>
        /// Godot <c>NOTIFICATION_DRAW</c>: the destination rectangle of the current frame in Godot pixels, relative to the
        /// node. A flip makes that size negative (the image mirrors, the rectangle stays put).
        /// </summary>
        public static Rect GetDestination(Vector2 frameSize, bool centered, Vector2 offset, bool flipH, bool flipV)
        {
            Vector2 d = offset;
            if (centered) d -= frameSize / 2f;
            return new Rect(d.x, d.y, flipH ? -frameSize.x : frameSize.x, flipV ? -frameSize.y : frameSize.y);
        }

        private void DrawFrame(GodotCanvas canvas)
        {
            if (_data == null) return;
            var anim = _data.Find(Player.Animation);
            if (anim == null || Player.Frame < 0 || Player.Frame >= anim.frames.Count) return;
            Sprite? sprite = anim.frames[Player.Frame].sprite;
            if (sprite == null || sprite.texture == null) return;

            Rect tr = sprite.textureRect;   // atlas rectangle in texture pixels, y up
            Texture2D tex = sprite.texture;
            string key = GodotCanvasItem.RegisterTexture(tex);
            Rect dst = GetDestination(new Vector2(tr.width, tr.height), _centered, _offset, _flipH, _flipV);
            // Unity texture space has y up, the canvas takes v measured from the top, so flip the rectangle's y.
            float u0 = tr.x / tex.width, u1 = (tr.x + tr.width) / tex.width;
            float v0 = 1f - (tr.y + tr.height) / tex.height, v1 = 1f - tr.y / tex.height;
            canvas.DrawTextureRectRegion(key, dst.x, dst.y, dst.width, dst.height, u0, v0, u1, v1, new CanvasColor(255, 255, 255));
        }
    }
}
