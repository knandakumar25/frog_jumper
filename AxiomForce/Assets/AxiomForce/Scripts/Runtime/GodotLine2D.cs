using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a Godot <c>Line2D</c> node with a solid colour: <c>points</c>, <c>width</c>, <c>default_color</c>,
    /// joint and cap modes, <c>round_precision</c>, <c>sharp_limit</c> and <c>closed</c>. It draws through a
    /// <see cref="GodotCanvasItem"/> using <see cref="GodotLine2DBuilder"/>, so the geometry is Godot's.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 4. Points are Godot pixels relative to this object (Y down). Gradient, width curve and texture
    /// modes are not supported. Any property change queues one redraw, like Godot's own setters.
    /// </remarks>
    [RequireComponent(typeof(GodotCanvasItem))]
    public sealed class GodotLine2D : MonoBehaviour
    {
        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly GodotLine2DBuilder _builder = new GodotLine2DBuilder();
        private GodotCanvasItem? _item;
        private Color _color = new Color(1f, 1f, 1f, 1f);

        private GodotCanvasItem Item
        {
            get
            {
                if (_item == null)
                {
                    _item = GetComponent<GodotCanvasItem>();
                    _item.Draw = DrawLine;
                }
                return _item;
            }
        }

        private void Awake() => Item.QueueRedraw();

        /// <summary>Godot <c>width</c> (default 10).</summary>
        public float Width { get => _builder.Width; set { _builder.Width = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>default_color</c> (the Godot default is 0.4, 0.5, 1; set it explicitly).</summary>
        public Color DefaultColor { get => _color; set { _color = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>joint_mode</c>.</summary>
        public LineJointMode JointMode { get => _builder.JointMode; set { _builder.JointMode = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>begin_cap_mode</c>.</summary>
        public LineCapMode BeginCapMode { get => _builder.BeginCap; set { _builder.BeginCap = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>end_cap_mode</c>.</summary>
        public LineCapMode EndCapMode { get => _builder.EndCap; set { _builder.EndCap = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>round_precision</c> (default 8).</summary>
        public int RoundPrecision { get => _builder.RoundPrecision; set { _builder.RoundPrecision = Mathf.Max(1, value); Item.QueueRedraw(); } }

        /// <summary>Godot <c>sharp_limit</c> (default 2).</summary>
        public float SharpLimit { get => _builder.SharpLimit; set { _builder.SharpLimit = value; Item.QueueRedraw(); } }

        /// <summary>Godot <c>closed</c>.</summary>
        public bool Closed { get => _builder.Closed; set { _builder.Closed = value; Item.QueueRedraw(); } }

        /// <summary>Draw order among 2D renderers.</summary>
        public int SortingOrder { get => Item.SortingOrder; set => Item.SortingOrder = value; }

        /// <summary>Number of points (Godot <c>get_point_count</c>).</summary>
        public int PointCount => _points.Count;

        /// <summary>Godot <c>add_point</c>.</summary>
        public void AddPoint(Vector2 godotPixels) { _points.Add(godotPixels); Item.QueueRedraw(); }

        /// <summary>Godot <c>clear_points</c>.</summary>
        public void ClearPoints() { _points.Clear(); Item.QueueRedraw(); }

        /// <summary>Godot <c>points</c> setter: replaces all points.</summary>
        public void SetPoints(IEnumerable<Vector2> godotPixels)
        {
            _points.Clear();
            _points.AddRange(godotPixels);
            Item.QueueRedraw();
        }

        private void DrawLine(GodotCanvas canvas)
        {
            var xy = new float[_points.Count * 2];
            for (int i = 0; i < _points.Count; i++) { xy[i * 2] = _points[i].x; xy[i * 2 + 1] = _points[i].y; }
            var c = new CanvasColor(ToByte(_color.r), ToByte(_color.g), ToByte(_color.b), ToByte(_color.a));
            canvas.DrawLine2D(xy, c, _builder);
        }

        private static byte ToByte(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255);
    }
}
