#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The painted parallax backdrop of a mission (Godot <c>CodeLevel.BuildBackdrop</c> with a <c>BackdropPath</c>): one
    /// pixel-art picture, dimmed, that slides slower than the camera and always covers the viewport. It draws in screen
    /// space through <see cref="GodotCanvas"/>, as <see cref="SkylineBackdrop"/> does.
    /// </summary>
    /// <remarks>
    /// The placement is a port of Godot's <c>UpdateBackdrop</c>: scale at least 2.35 and enough to cover 1.25 x the
    /// view height and 1.2 x its width, shifted by 0.17 (x) and 0.1 (y) of the camera's offset, then clamped so no edge of
    /// the picture enters the screen. Godot's nearest-neighbour filter is not applied here (the canvas draws with the
    /// texture's own filter), so edges between pixel blocks may look slightly softer.
    /// </remarks>
    public sealed class PaintedBackdrop : MonoBehaviour
    {
        /// <summary>The Godot resource path of the picture, such as <c>res://assets/images/level1/palace_garden_painted.png</c>.</summary>
        public string TexturePath = "";
        /// <summary>The camera's screen-centre position in world pixels; the mission sets it every frame.</summary>
        public Vector2 CameraCenter;

        private static readonly CanvasColor Dim = CanvasColor.FromFloat(.78f, .8f, .95f, 1f);
        private GodotCanvasItem? _item;
        private Vector2 _size;

        private void Awake()
        {
            _item = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _item.Draw = DrawCanvas;
        }

        private void Update() => _item?.QueueRedraw();

        /// <summary>Draws the picture at its parallax position for the current view.</summary>
        private void DrawCanvas(GodotCanvas canvas)
        {
            if (_size == Vector2.zero)
            {
                var tex = OptionalArt.Texture(TexturePath);
                if (tex == null) return;
                _size = new Vector2(tex.width, tex.height);
            }
            var v = GodotViewport.Main.VisibleSize;
            float vw = v.X, vh = v.Y;
            float scale = Mathf.Max(2.35f, Mathf.Max(vh * 1.25f / _size.y, vw * 1.2f / _size.x));
            Vector2 half = _size * scale * .5f;
            float x = vw * .5f - (CameraCenter.x - vw * .5f) * .17f;
            float y = vh * .5f - (CameraCenter.y + 250f) * .1f + 60f;
            x = ClampSpan(x, vw - half.x, half.x);
            y = ClampSpan(y, vh - half.y, half.y);
            canvas.DrawTextureRect(TexturePath, x - half.x, y - half.y, half.x * 2f, half.y * 2f, Dim);
        }

        /// <summary>Clamps to [a, b] whichever bound is larger (the picture can briefly be smaller than the window).</summary>
        private static float ClampSpan(float value, float a, float b) => Mathf.Clamp(value, Mathf.Min(a, b), Mathf.Max(a, b));
    }
}
