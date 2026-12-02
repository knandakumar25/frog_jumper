using System;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a Godot <c>CanvasItem</c> that overrides <c>_Draw</c>: it records shapes through a
    /// <see cref="GodotCanvas"/> and shows them as one mesh. Like Godot, the drawing is kept until
    /// <see cref="QueueRedraw"/> is called, and a redraw runs once, before the frame renders.
    /// </summary>
    /// <remarks>
    /// Phase 5b. Vertices are Godot pixels relative to this object; they are scaled to Unity units
    /// (<see cref="GodotSpace"/>) with Y flipped. Colours are per-vertex 8-bit values drawn with an unlit
    /// alpha-blended material, so a shape covers the same pixels as in Godot. The sorting order is the draw
    /// order among sprites and other canvas items.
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
        private Mesh? _mesh;
        private bool _dirty = true;

        /// <summary>The drawing callback (Godot <c>_draw</c>); it draws into the canvas it is given.</summary>
        public Action<GodotCanvas>? Draw;

        /// <summary>The canvas that holds the last drawing.</summary>
        public GodotCanvas Canvas { get; } = new GodotCanvas();

        /// <summary>Draw order among 2D renderers (Godot: tree order / z_index).</summary>
        public int SortingOrder
        {
            get => GetComponent<MeshRenderer>().sortingOrder;
            set => GetComponent<MeshRenderer>().sortingOrder = value;
        }

        /// <summary>Asks for the drawing to be redone before the next render (Godot <c>queue_redraw</c>).</summary>
        public void QueueRedraw() => _dirty = true;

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
                if (Live[i]._dirty) Live[i].Rebuild();
        }

        /// <summary>Runs <see cref="Draw"/> now and rebuilds the mesh. Tests call this directly.</summary>
        public void Rebuild()
        {
            _dirty = false;
            Canvas.Begin();
            Draw?.Invoke(Canvas);
            BuildMesh(Canvas.Mesh);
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
            for (int i = 0; i < n; i++)
            {
                CanvasVertex v = src.Vertices[i];
                Vector2 u = GodotSpace.ToUnity(new Vector2(v.X, v.Y));
                pos[i] = new Vector3(u.x, u.y + TieBreakBias, 0f);
                col[i] = new Color32(v.R, v.G, v.B, v.A);
            }
            _mesh.vertices = pos;
            _mesh.colors32 = col;
            int runs = src.Runs.Count;
            _mesh.subMeshCount = Math.Max(runs, 1);
            var mats = new Material[Math.Max(runs, 1)];
            for (int r = 0; r < runs; r++)
            {
                GodotCanvasMesh.IndexRun run = src.Runs[r];
                var idx = new int[run.Count];
                (run.IsLines ? src.Lines : src.Triangles).CopyTo(run.Start, idx, 0, run.Count);
                _mesh.SetIndices(idx, run.IsLines ? MeshTopology.Lines : MeshTopology.Triangles, r);
                mats[r] = SharedMaterial();
            }
            if (runs == 0) mats[0] = SharedMaterial();
            GetComponent<MeshRenderer>().sharedMaterials = mats;
            _mesh.RecalculateBounds();
        }

        private static Material SharedMaterial()
        {
            if (_material == null) _material = new Material(Shader.Find("Sprites/Default")) { name = "GodotCanvasItem" };
            return _material;
        }

        private void OnDestroy()
        {
            if (_mesh != null) DestroyImmediate(_mesh);
        }
    }
}
