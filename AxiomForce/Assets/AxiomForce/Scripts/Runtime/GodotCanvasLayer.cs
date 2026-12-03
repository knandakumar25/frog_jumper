using System.Collections.Generic;
using AxiomForce.Parity;
using UnityEngine;
using UnityEngine.Rendering;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a Godot <c>CanvasLayer</c>: its children draw as one block, ordered against other layers by
    /// <see cref="Layer"/>, in screen space (the camera does not move them), unlit, and untouched by the modulate and
    /// filter of nodes above the layer.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 13. How each Godot rule is reproduced:
    /// <list type="bullet">
    /// <item><b>Order.</b> A <see cref="SortingGroup"/> with <c>sortAtRoot</c> (so a layer under another layer still sorts
    /// on its own number, as in Godot) and <c>sortingOrder</c> = <see cref="Layer"/>. Negative layers go on the
    /// <c>Backdrop</c> sorting layer, so they draw before the world, which stays on <c>Default</c>; layer 0 and above go
    /// on <c>Screen</c>, drawn after <c>World</c>, so they cover the world whatever its own sorting orders are. Inside
    /// the layer, children keep their own sorting orders (tree order and, later, <c>z_index</c>). Two layers with the
    /// same number keep Unity's group order, which is not guaranteed to be Godot's tree order; the game never puts
    /// overlapping content on two layers with one number.</item>
    /// <item><b>Screen space.</b> Before each camera renders, the layer moves to the camera's top-left corner and scales
    /// so one Godot pixel of the layer is one pixel of the window's Godot viewport (1920 x 1080 widened or heightened by
    /// the <c>expand</c> stretch aspect; see <see cref="ViewportSize"/>). The camera's position and zoom therefore do not
    /// move or scale layer content, and the layer's parents' transforms are ignored, as in Godot.</item>
    /// <item><b>Lights.</b> Godot's <c>Light2D</c> lights only canvas layer 0 by default (<c>range_layer_min/max</c> = 0),
    /// and the game never changes that, so items in a layer other than 0 are drawn unlit (<see cref="GodotCanvasItem"/>
    /// sends a per-item light switch to the shader).</item>
    /// <item><b>Inheritance.</b> <c>modulate</c> and <c>texture_filter</c> are inherited from canvas items only, and a
    /// <c>CanvasLayer</c> is not one, so the chain stops at the layer (see <see cref="GodotCanvasItem.EffectiveModulate"/>).</item>
    /// <item><b>Visible.</b> Hiding the layer hides everything in it without changing the children's own state, and
    /// their scripts keep running, as in Godot (renderers are switched off, the GameObjects stay active).</item>
    /// </list>
    /// Not supported (unused by the game): <c>offset</c>, <c>rotation</c>, <c>scale</c>, <c>follow_viewport_enabled</c>
    /// and custom viewports.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SortingGroup))]
    public sealed class GodotCanvasLayer : MonoBehaviour
    {
        /// <summary>Sorting layer for negative Godot layers (drawn before the world).</summary>
        public const string BackdropSortingLayer = "Backdrop";

        /// <summary>Sorting layer for Godot layers 0 and above (drawn after the world).</summary>
        public const string ScreenSortingLayer = "Screen";

        /// <summary>Godot's base viewport (project.godot <c>window/size/viewport_width</c> and <c>_height</c>).</summary>
        public const float BaseWidth = 1920f, BaseHeight = 1080f;

        private static readonly List<GodotCanvasLayer> Live = new List<GodotCanvasLayer>();
        private static bool _hooked;

        /// <summary>Bumped whenever a layer appears, disappears or changes, so canvas items re-find their layer.</summary>
        internal static int Version { get; private set; }

        private int _layer = 1;
        private bool _visible = true;

        /// <summary>Godot <c>layer</c> (default 1): higher layers draw over lower ones; the world is 0.</summary>
        public int Layer
        {
            get => _layer;
            set { _layer = value; ApplySorting(); Version++; }
        }

        /// <summary>Godot <c>visible</c>: false hides the whole layer.</summary>
        public bool Visible
        {
            get => _visible;
            set { _visible = value; Version++; }
        }

        /// <summary>True when this layer's items receive Godot lights (only layer 0, Godot's default light range).</summary>
        public bool Lit => _layer == 0;

        private void Awake() => ApplySorting();

        private void OnEnable()
        {
            ApplySorting();   // also here, not only in Awake, so a layer re-enabled or built outside Play mode is right
            Live.Add(this);
            Version++;
            if (_hooked) return;
            _hooked = true;
            // Layers must be in place before any camera renders, in either render pipeline.
            Camera.onPreCull += PlaceAll;
            RenderPipelineManager.beginCameraRendering += (_, c) => PlaceAll(c);
        }

        private void OnDisable()
        {
            Live.Remove(this);
            Version++;
        }

        /// <summary>Points the sorting group at the right sorting layer and order for <see cref="Layer"/>.</summary>
        private void ApplySorting()
        {
            var group = GetComponent<SortingGroup>();
            group.sortAtRoot = true;
            group.sortingLayerName = _layer < 0 ? BackdropSortingLayer : ScreenSortingLayer;
            group.sortingOrder = _layer;
        }

        /// <summary>
        /// The window's Godot viewport in Godot pixels for a window of <paramref name="pixelWidth"/> x
        /// <paramref name="pixelHeight"/>: <c>canvas_items</c> stretch with <c>expand</c> keeps all of 1920 x 1080 visible
        /// and adds width (wider windows) or height (taller windows).
        /// </summary>
        public static Vector2 ViewportSize(int pixelWidth, int pixelHeight)
        {
            float aspect = (float)pixelWidth / pixelHeight;
            return aspect >= BaseWidth / BaseHeight
                ? new Vector2(BaseHeight * aspect, BaseHeight)
                : new Vector2(BaseWidth, BaseWidth / aspect);
        }

        /// <summary>
        /// Moves every layer to <paramref name="cam"/>'s view, then refreshes Unity's sorting groups. Unity works out which
        /// renderers belong to which group once per frame, in its player loop; a layer or a child made earlier in the same
        /// frame (a HUD shown on a scene change, or a parity scene built and rendered in one go) would otherwise draw by
        /// its own sorting order, outside its layer, for that frame.
        /// </summary>
        private static void PlaceAll(Camera cam)
        {
            if (Live.Count == 0) return;
            for (int i = 0; i < Live.Count; i++) Live[i].Place(cam);
            SortingGroup.UpdateAllSortingGroups();
        }

        /// <summary>
        /// Puts the layer's origin on the camera's top-left corner, unrotated, scaled so a Godot pixel of the layer covers
        /// one Godot viewport pixel whatever the camera's zoom (its orthographic size).
        /// </summary>
        public void Place(Camera cam)
        {
            if (!cam.orthographic) return;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            Vector3 c = cam.transform.position;
            Vector2 viewport = ViewportSize(cam.pixelWidth, cam.pixelHeight);
            // World units per viewport pixel, over the units one Godot pixel normally takes.
            float s = 2f * halfH / viewport.y * GodotSpace.PixelsPerUnit;
            // A Camera2D zoom with different x and y (GodotViewport sets the camera's aspect for it) needs its own x
            // scale. With the window's own aspect the x scale is s itself, kept bit for bit as before.
            float sx = cam.aspect == (float)cam.pixelWidth / cam.pixelHeight ? s : 2f * halfW / viewport.x * GodotSpace.PixelsPerUnit;
            Transform t = transform;
            t.SetPositionAndRotation(new Vector3(c.x - halfW, c.y + halfH, t.position.z), Quaternion.identity);
            Vector3 parent = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(sx / parent.x, s / parent.y, 1f / parent.z);
        }
    }
}
