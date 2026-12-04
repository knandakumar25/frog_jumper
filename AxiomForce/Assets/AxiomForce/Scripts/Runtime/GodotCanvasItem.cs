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
        private static Shader? _litShader;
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
                {
                    if (t.TryGetComponent(out GodotCanvasLayer _)) break;   // a CanvasLayer is not a canvas item: inheritance stops there
                    if (t.TryGetComponent(out GodotCanvasItem parent)) c *= parent.Modulate;
                }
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
                {
                    if (t.TryGetComponent(out GodotCanvasLayer _)) break;   // the chain stops at a CanvasLayer, as for modulate
                    if (t.TryGetComponent(out GodotCanvasItem parent) && parent.TextureFilter != GodotTextureFilter.Inherit)
                        return parent.TextureFilter == GodotTextureFilter.Nearest;
                }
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
            Camera.onPreCull += c => { FlushDirty(); GodotShaderGlobals.Upload(c); };
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += (_, c) => { FlushDirty(); GodotShaderGlobals.Upload(c); };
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
            var col = new Color[n];   // float32 vertex colours: Godot does not round canvas colours to 8 bits
            var uv = new Vector2[n];
            var godotUv = new Vector2[n];   // Godot's own (u, v), V down from the top: the canvas shader filters in Godot's row order
            for (int i = 0; i < n; i++)
            {
                CanvasVertex v = src.Vertices[i];
                Vector2 u = GodotSpace.ToUnity(new Vector2(v.X, v.Y));
                pos[i] = new Vector3(u.x, u.y + TieBreakBias, 0f);
                col[i] = new Color(v.R, v.G, v.B, v.A);
                uv[i] = new Vector2(v.U, 1f - v.Tv); // Godot V is down from the top; Unity V is up from the bottom.
                godotUv[i] = new Vector2(v.U, v.Tv);
            }
            _mesh.vertices = pos;
            _mesh.colors = col;
            _mesh.uv = uv;
            _mesh.uv2 = godotUv;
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

        private Material? _shaderMaterial;

        /// <summary>
        /// Godot <c>CanvasItem.material</c> for a <c>ShaderMaterial</c>: a per-item material instance made from the given
        /// shader (null goes back to the stock lit material). Game code sets uniforms through
        /// <see cref="GodotShaderGlobals.SetShaderParameter(Material, string, float)"/> on <see cref="ShaderMaterial"/>.
        /// Every run of the item uses it, with the first textured run's texture as <c>_MainTex</c>; custom-shader items
        /// are single-texture in the game. Custom shaders are not lit by Godot-style lights.
        /// </summary>
        public Shader? CustomShader
        {
            set
            {
                if (_shaderMaterial != null) DestroyImmediate(_shaderMaterial);
                _shaderMaterial = value == null ? null : new Material(value) { name = "GodotShaderMaterial " + value.name };
                _appliedNearest = !EffectiveNearest;   // force a material reassignment on the next style pass
                _dirty = true;
            }
        }

        /// <summary>The per-item material created by <see cref="CustomShader"/>, or null (Godot <c>material</c> as a <c>ShaderMaterial</c>).</summary>
        public Material? ShaderMaterial => _shaderMaterial;

        /// <summary>Picks the flat, linear or point-sampling material for each run.</summary>
        private void AssignMaterials(bool nearest)
        {
            var mats = new Material[_runTextures.Length];
            if (_shaderMaterial != null)
            {
                for (int r = 0; r < mats.Length; r++) mats[r] = _shaderMaterial;
                var rend = GetComponent<MeshRenderer>();
                rend.sharedMaterials = mats;
                _block ??= new MaterialPropertyBlock();
                rend.GetPropertyBlock(_block);
                string? first = System.Array.Find(_runTextures, t => t != null);
                if (first != null)
                    _block.SetTexture("_MainTex", Registered.TryGetValue(first, out Texture2D? reg) ? reg : GodotRes.Load<Texture2D>(first));
                rend.SetPropertyBlock(_block);
                _appliedNearest = nearest;
                _appliedModulate = new Color(-1f, -1f, -1f, -1f);   // re-send the colour to the new block state
                return;
            }
            for (int r = 0; r < mats.Length; r++)
                mats[r] = _runTextures[r] == null ? SharedMaterial() : TextureMaterial(_runTextures[r]!, nearest);
            GetComponent<MeshRenderer>().sharedMaterials = mats;
            _appliedNearest = nearest;
        }

        private static readonly int LitId = Shader.PropertyToID("_GodotLit");
        private GodotCanvasLayer? _canvasLayer;
        private int _canvasLayerVersion = -1;
        private int _appliedLit = -1;

        /// <summary>
        /// Godot <c>CanvasItemMaterial.light_mode = LIGHT_MODE_UNSHADED</c>: 2D lights do not touch this item. Applied
        /// before the next render, with the other per-item style values.
        /// </summary>
        public bool Unshaded;

        /// <summary>
        /// The <see cref="GodotCanvasLayer"/> this item draws in (the nearest one above it, or on it), or null for the
        /// world (Godot layer 0). Cached; looked up again when a layer is added, removed or changed, or when this item or
        /// one of its parents gets a new parent.
        /// </summary>
        public GodotCanvasLayer? CanvasLayer
        {
            get
            {
                if (_canvasLayerVersion != GodotCanvasLayer.Version)
                {
                    _canvasLayer = GetComponentInParent<GodotCanvasLayer>();
                    _canvasLayerVersion = GodotCanvasLayer.Version;
                }
                return _canvasLayer;
            }
        }

        /// <summary>Unity calls this on this item and all its children when any of them gets a new parent.</summary>
        private void OnTransformParentChanged() => _canvasLayerVersion = -1;

        /// <summary>
        /// Re-resolves inherited filter and modulate, the layer's visibility, and whether Godot lights reach this item
        /// (only layer 0 by Godot's default light range); cheap, so it runs for every item before each render.
        /// </summary>
        private void ApplyStyle()
        {
            bool nearest = EffectiveNearest;
            if (nearest != _appliedNearest) AssignMaterials(nearest);
            ApplyModulate();
            GodotCanvasLayer? layer = CanvasLayer;
            var r = GetComponent<MeshRenderer>();
            r.forceRenderingOff = layer != null && !layer.Visible;
            int lit = !Unshaded && (layer == null || layer.Lit) ? 1 : 0;
            if (lit == _appliedLit) return;
            _appliedLit = lit;
            _block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_block);
            _block.SetFloat(LitId, lit);
            r.SetPropertyBlock(_block);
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

        /// <summary>The lit canvas shader (<c>GodotCanvasLit</c>), loaded from Resources so builds include it; null only if the file is missing.</summary>
        private static Shader LitShader()
        {
            _litShader ??= Resources.Load<Shader>("Shaders/GodotCanvasLit");
            if (_litShader == null) throw new System.InvalidOperationException("Resources/Shaders/GodotCanvasLit.shader is missing");
            return _litShader;
        }

        /// <summary>The shared material for untextured runs (flat colour and vertex colour), lit by Godot-style lights.</summary>
        private static Material SharedMaterial()
        {
            if (_material == null) _material = new Material(LitShader()) { name = "GodotCanvasItem" };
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

        /// <summary>True when a texture key from <see cref="RegisterTexture"/> still refers to a live texture.</summary>
        public static bool IsRegistered(string key) => Registered.TryGetValue(key, out Texture2D? t) && t != null;

        /// <summary>One shared alpha-blended, Godot-lit material per <c>res://</c> texture and filter (textures import bilinear).</summary>
        private static Material TextureMaterial(string resPath, bool nearest)
        {
            var cache = nearest ? NearestMaterials : LinearMaterials;
            if (cache.TryGetValue(resPath, out Material? m) && m != null) return m;
            m = new Material(LitShader()) { name = "GodotCanvasItem " + (nearest ? "nearest " : "") + resPath };
            if (nearest) m.EnableKeyword("_NEAREST");   // the point-sampling variant of the lit shader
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
