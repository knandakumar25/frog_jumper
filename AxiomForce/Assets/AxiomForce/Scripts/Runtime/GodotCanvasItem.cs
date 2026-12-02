using System;
using System.Collections.Generic;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Godot <c>CanvasItem.TextureFilter</c> as far as the game uses it.</summary>
    public enum GodotTextureFilter
    {
        /// <summary>Use the nearest parent's setting, or linear when there is none (Godot default).</summary>
        Inherit = 0,
        /// <summary>Point sampling (<c>TEXTURE_FILTER_NEAREST</c>).</summary>
        Nearest = 1,
        /// <summary>Bilinear sampling (<c>TEXTURE_FILTER_LINEAR</c>).</summary>
        Linear = 2,
    }

    /// <summary>
    /// The Unity twin of a Godot <c>CanvasItem</c>: it records shapes and textures through a <see cref="GodotCanvas"/>
    /// (Godot <c>_draw</c>) and shows them as one mesh, and it carries <c>modulate</c>, <c>self_modulate</c> and
    /// <c>texture_filter</c> with Godot's inheritance rules. Like Godot, the drawing is kept until
    /// <see cref="QueueRedraw"/> is called, and a redraw runs once, before the frame renders.
    /// </summary>
    /// <remarks>
    /// Phase 5b. Vertices are Godot pixels relative to this object; they are scaled to Unity units
    /// (<see cref="GodotSpace"/>) with Y flipped. Colours are per-vertex 8-bit values drawn with an unlit
    /// alpha-blended material, so a shape covers the same pixels as in Godot. The sorting order is the draw
    /// order among sprites and other canvas items.
    /// <para>
    /// Modulate is not baked into the mesh: it is applied through the renderer's <c>_RendererColor</c> property block
    /// before each render, so tweening a modulate never rebuilds geometry. The effective modulate is the product of
    /// <see cref="Modulate"/> on this item and every <see cref="GodotCanvasItem"/> ancestor, times this item's
    /// <see cref="SelfModulate"/> (children never inherit self-modulate). The effective filter is the first
    /// non-<see cref="GodotTextureFilter.Inherit"/> setting going up the chain, else linear.
    /// </para>
    /// </remarks>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GodotCanvasItem : MonoBehaviour
    {
        /// <summary>
        /// Upward nudge (Unity units, 0.01 px at 100 px per unit) applied to every vertex. Godot includes a pixel whose
        /// centre lies exactly on a top edge; Unity, which renders to a flipped target, includes it on a bottom edge.
        /// Moving the geometry up by a hair makes both engines cover the same pixels at those ties.
        /// </summary>
        public const float TieBreakBias = 0f;

        private static Material? _material;
        private static readonly System.Collections.Generic.Dictionary<string, Material> LinearMaterials = new System.Collections.Generic.Dictionary<string, Material>();
        private static readonly System.Collections.Generic.Dictionary<string, Material> NearestMaterials = new System.Collections.Generic.Dictionary<string, Material>();
        private static Shader? _nearestShader;
        private static readonly int RendererColorId = Shader.PropertyToID("_RendererColor");

        private Mesh? _mesh;
        private bool _dirty = true;
        private string?[] _runTextures = Array.Empty<string?>();
        private bool _appliedNearest;
        private Color _appliedModulate = new Color(-1f, -1f, -1f, -1f);
        private MaterialPropertyBlock? _block;

        /// <summary>The drawing callback (Godot <c>_draw</c>); it draws into the canvas it is given.</summary>
        public Action<GodotCanvas>? Draw;

        /// <summary>The canvas that holds the last drawing.</summary>
        public GodotCanvas Canvas { get; } = new GodotCanvas();

        /// <summary>Godot <c>modulate</c>: multiplies this item and, through inheritance, all its descendants.</summary>
        public Color Modulate = Color.white;

        /// <summary>Godot <c>self_modulate</c>: multiplies only this item.</summary>
        public Color SelfModulate = Color.white;

        /// <summary>Godot <c>texture_filter</c>.</summary>
        public GodotTextureFilter TextureFilter = GodotTextureFilter.Inherit;

        /// <summary>Draw order among 2D renderers (Godot: tree order / z_index).</summary>
        public int SortingOrder
        {
            get => GetComponent<MeshRenderer>().sortingOrder;
            set => GetComponent<MeshRenderer>().sortingOrder = value;
        }

        /// <summary>Asks for the drawing to be redone before the next render (Godot <c>queue_redraw</c>).</summary>
        public void QueueRedraw() => _dirty = true;

        /// <summary>The colour this item is drawn with: parents' modulate, its own modulate, then its self-modulate.</summary>
        public Color EffectiveModulate
        {
            get
            {
                Color c = Modulate;
                for (Transform? t = transform.parent; t != null; t = t.parent)
                    if (t.TryGetComponent(out GodotCanvasItem parent)) c *= parent.Modulate;
                return c * SelfModulate;
            }
        }

        /// <summary>True when this item samples with point filtering after resolving inheritance.</summary>
        public bool EffectiveNearest
        {
            get
            {
                if (TextureFilter != GodotTextureFilter.Inherit) return TextureFilter == GodotTextureFilter.Nearest;
                for (Transform? t = transform.parent; t != null; t = t.parent)
                    if (t.TryGetComponent(out GodotCanvasItem parent) && parent.TextureFilter != GodotTextureFilter.Inherit)
                        return parent.TextureFilter == GodotTextureFilter.Nearest;
                return false;
            }
        }

        private static readonly System.Collections.Generic.List<GodotCanvasItem> Live = new System.Collections.Generic.List<GodotCanvasItem>();
        private static bool _hooked;

        private void OnEnable()
        {
            Live.Add(this);
            if (_hooked) return;
            _hooked = true;
            // A redraw must finish before any camera renders, in either render pipeline.
            Camera.onPreCull += _ => FlushDirty();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += (_, __) => FlushDirty();
        }

        private void OnDisable() => Live.Remove(this);

        private static void FlushDirty()
        {
            for (int i = 0; i < Live.Count; i++)
            {
                GodotCanvasItem item = Live[i];
                if (item._dirty) item.Rebuild();
                item.ApplyStyle();
            }
        }

        /// <summary>Runs <see cref="Draw"/> now and rebuilds the mesh. Tests call this directly.</summary>
        public void Rebuild()
        {
            _dirty = false;
            Canvas.Begin();
            Draw?.Invoke(Canvas);
            BuildMesh(Canvas.Mesh);
            AssignMaterials(EffectiveNearest);
            ApplyModulate();
        }

        private void BuildMesh(GodotCanvasMesh src)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "GodotCanvasItem" };
                _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                GetComponent<MeshFilter>().sharedMesh = _mesh;
            }
            _mesh.Clear();
            int n = src.Vertices.Count;
            var pos = new Vector3[n];
            var col = new Color32[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                CanvasVertex v = src.Vertices[i];
                Vector2 u = GodotSpace.ToUnity(new Vector2(v.X, v.Y));
                pos[i] = new Vector3(u.x, u.y + TieBreakBias, 0f);
                col[i] = new Color32(v.R, v.G, v.B, v.A);
                uv[i] = new Vector2(v.U, 1f - v.Tv); // Godot V is down from the top; Unity V is up from the bottom.
            }
            _mesh.vertices = pos;
            _mesh.colors32 = col;
            _mesh.uv = uv;
            int runs = src.Runs.Count;
            _mesh.subMeshCount = Math.Max(runs, 1);
            _runTextures = new string?[Math.Max(runs, 1)];
            for (int r = 0; r < runs; r++)
            {
                GodotCanvasMesh.IndexRun run = src.Runs[r];
                var idx = new int[run.Count];
                (run.IsLines ? src.Lines : src.Triangles).CopyTo(run.Start, idx, 0, run.Count);
                _mesh.SetIndices(idx, run.IsLines ? MeshTopology.Lines : MeshTopology.Triangles, r);
                _runTextures[r] = run.Texture;
            }
            _mesh.RecalculateBounds();
        }

        /// <summary>Picks the flat, linear or point-sampling material for each run.</summary>
        private void AssignMaterials(bool nearest)
        {
            var mats = new Material[_runTextures.Length];
            for (int r = 0; r < mats.Length; r++)
                mats[r] = _runTextures[r] == null ? SharedMaterial() : TextureMaterial(_runTextures[r]!, nearest);
            GetComponent<MeshRenderer>().sharedMaterials = mats;
            _appliedNearest = nearest;
        }

        /// <summary>Re-resolves inherited filter and modulate; cheap, so it runs for every item before each render.</summary>
        private void ApplyStyle()
        {
            bool nearest = EffectiveNearest;
            if (nearest != _appliedNearest) AssignMaterials(nearest);
            ApplyModulate();
        }

        private void ApplyModulate()
        {
            Color m = EffectiveModulate;
            if (m == _appliedModulate) return;
            _appliedModulate = m;
            _block ??= new MaterialPropertyBlock();
            var r = GetComponent<MeshRenderer>();
            r.GetPropertyBlock(_block);
            _block.SetColor(RendererColorId, m);
            r.SetPropertyBlock(_block);
        }

        private static Material SharedMaterial()
        {
            if (_material == null) _material = new Material(Shader.Find("Sprites/Default")) { name = "GodotCanvasItem" };
            return _material;
        }

        private static readonly Dictionary<string, Texture2D> Registered = new Dictionary<string, Texture2D>();

        /// <summary>
        /// Registers an already-loaded texture (for example an atlas behind a SpriteFrames asset) under a key the canvas can
        /// draw with, and returns the key. The key never starts with <c>res://</c>, so it cannot clash with a loaded asset.
        /// </summary>
        public static string RegisterTexture(Texture2D texture)
        {
            string key = "tex:" + texture.GetEntityId();
            Registered[key] = texture;
            return key;
        }

        /// <summary>One shared unlit alpha-blended material per <c>res://</c> texture and filter (textures import bilinear).</summary>
        private static Material TextureMaterial(string resPath, bool nearest)
        {
            var cache = nearest ? NearestMaterials : LinearMaterials;
            if (cache.TryGetValue(resPath, out Material? m) && m != null) return m;
            Shader shader;
            if (nearest)
            {
                _nearestShader ??= Resources.Load<Shader>("Shaders/GodotCanvasNearest");
                shader = _nearestShader != null ? _nearestShader : Shader.Find("Sprites/Default");
            }
            else shader = Shader.Find("Sprites/Default");
            m = new Material(shader) { name = "GodotCanvasItem " + (nearest ? "nearest " : "") + resPath };
            m.mainTexture = Registered.TryGetValue(resPath, out Texture2D? reg) ? reg : GodotRes.Load<Texture2D>(resPath);
            cache[resPath] = m;
            return m;
        }

        private void OnDestroy()
        {
            if (_mesh != null) DestroyImmediate(_mesh);
        }
    }
}
