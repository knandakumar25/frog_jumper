using System.Collections.Generic;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a <c>Polygon2D</c> node with a solid colour: <c>polygon</c>, <c>color</c> and
    /// <c>offset</c>. The original triangulates it with the same routine as <c>draw_colored_polygon</c>, so it draws through
    /// <see cref="AxCanvas.DrawColoredPolygon"/>; a polygon that cannot be triangulated draws nothing, as in the original.
    /// </summary>
    /// <remarks>Phase 5b slice 4. Textures, UVs, vertex colours, skeletons and internal vertices are not supported.</remarks>
    [RequireComponent(typeof(AxCanvasItem))]
    public sealed class AxPolygon2D : MonoBehaviour
    {
        private Vector2[] _polygon = System.Array.Empty<Vector2>();
        private Vector2 _offset;
        private Color _color = Color.white;
        private AxCanvasItem? _item;

        private AxCanvasItem Item
        {
            get
            {
                if (_item == null)
                {
                    _item = GetComponent<AxCanvasItem>();
                    _item.Draw = DrawPolygon;
                }
                return _item;
            }
        }

        private void Awake() => Item.QueueRedraw();

        /// <summary><c>polygon</c>: the outline in game pixels relative to this object (Y down).</summary>
        public IReadOnlyList<Vector2> Polygon
        {
            get => _polygon;
            set { _polygon = new List<Vector2>(value).ToArray(); Item.QueueRedraw(); }
        }

        /// <summary><c>offset</c>: added to every point.</summary>
        public Vector2 Offset { get => _offset; set { _offset = value; Item.QueueRedraw(); } }

        /// <summary><c>color</c> (default white).</summary>
        public Color Color { get => _color; set { _color = value; Item.QueueRedraw(); } }

        /// <summary>Draw order among 2D renderers.</summary>
        public int SortingOrder { get => Item.SortingOrder; set => Item.SortingOrder = value; }

        private void DrawPolygon(AxCanvas canvas)
        {
            if (_polygon.Length < 3) return;
            var xy = new float[_polygon.Length * 2];
            for (int i = 0; i < _polygon.Length; i++) { xy[i * 2] = _polygon[i].x + _offset.x; xy[i * 2 + 1] = _polygon[i].y + _offset.y; }
            var c = CanvasColor.FromFloat(_color.r, _color.g, _color.b, _color.a);   // float, as the original's vertex colours
            canvas.DrawColoredPolygon(xy, c);
        }

    }
}
