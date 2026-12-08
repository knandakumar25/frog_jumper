using System.Collections.Generic;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a <c>Line2D</c> node with a solid colour: <c>points</c>, <c>width</c>, <c>default_color</c>,
    /// joint and cap modes, <c>round_precision</c>, <c>sharp_limit</c> and <c>closed</c>. It draws through a
    /// <see cref="AxCanvasItem"/> using <see cref="AxLine2DBuilder"/>, so the geometry is the original's.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 4. Points are game pixels relative to this object (Y down). Gradient, width curve and texture
    /// modes are not supported. Any property change queues one redraw, like the original's setters.
    /// </remarks>
    [RequireComponent(typeof(AxCanvasItem))]
    public sealed class AxLine2D : MonoBehaviour
    {
        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly AxLine2DBuilder _builder = new AxLine2DBuilder();
        private AxCanvasItem? _item;
        private Color _color = new Color(1f, 1f, 1f, 1f);

        private AxCanvasItem Item
        {
            get
            {
                if (_item == null)
                {
                    _item = GetComponent<AxCanvasItem>();
                    _item.Draw = DrawLine;
                }
                return _item;
            }
        }

        private void Awake() => Item.QueueRedraw();

        /// <summary><c>width</c> (default 10).</summary>
        public float Width { get => _builder.Width; set { _builder.Width = value; Item.QueueRedraw(); } }

        /// <summary><c>default_color</c> (the original default is 0.4, 0.5, 1; set it explicitly).</summary>
        public Color DefaultColor { get => _color; set { _color = value; Item.QueueRedraw(); } }

        /// <summary><c>joint_mode</c>.</summary>
        public LineJointMode JointMode { get => _builder.JointMode; set { _builder.JointMode = value; Item.QueueRedraw(); } }

        /// <summary><c>begin_cap_mode</c>.</summary>
        public LineCapMode BeginCapMode { get => _builder.BeginCap; set { _builder.BeginCap = value; Item.QueueRedraw(); } }

        /// <summary><c>end_cap_mode</c>.</summary>
        public LineCapMode EndCapMode { get => _builder.EndCap; set { _builder.EndCap = value; Item.QueueRedraw(); } }

        /// <summary><c>round_precision</c> (default 8).</summary>
        public int RoundPrecision { get => _builder.RoundPrecision; set { _builder.RoundPrecision = Mathf.Max(1, value); Item.QueueRedraw(); } }

        /// <summary><c>sharp_limit</c> (default 2).</summary>
        public float SharpLimit { get => _builder.SharpLimit; set { _builder.SharpLimit = value; Item.QueueRedraw(); } }

        /// <summary><c>closed</c>.</summary>
        public bool Closed { get => _builder.Closed; set { _builder.Closed = value; Item.QueueRedraw(); } }

        /// <summary>Draw order among 2D renderers.</summary>
        public int SortingOrder { get => Item.SortingOrder; set => Item.SortingOrder = value; }

        /// <summary>Number of points (<c>get_point_count</c>).</summary>
        public int PointCount => _points.Count;

        /// <summary><c>add_point</c>.</summary>
        public void AddPoint(Vector2 pixelValue) { _points.Add(pixelValue); Item.QueueRedraw(); }

        /// <summary><c>clear_points</c>.</summary>
        public void ClearPoints() { _points.Clear(); Item.QueueRedraw(); }

        /// <summary><c>points</c> setter: replaces all points.</summary>
        public void SetPoints(IEnumerable<Vector2> pixelValue)
        {
            _points.Clear();
            _points.AddRange(pixelValue);
            Item.QueueRedraw();
        }

        private void DrawLine(AxCanvas canvas)
        {
            var xy = new float[_points.Count * 2];
            for (int i = 0; i < _points.Count; i++) { xy[i * 2] = _points[i].x; xy[i * 2 + 1] = _points[i].y; }
            var c = CanvasColor.FromFloat(_color.r, _color.g, _color.b, _color.a);   // float, as the original's vertex colours
            canvas.DrawLine2D(xy, c, _builder);
        }

    }
}
