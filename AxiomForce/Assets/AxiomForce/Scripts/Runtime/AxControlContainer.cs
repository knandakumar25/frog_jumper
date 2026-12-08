using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Applies the original Control layout rules in a uGUI layout pass.</summary>
    public sealed class AxControlContainer : LayoutGroup
    {
        /// <summary>The container types used by the front-end scenes.</summary>
        public enum Kind { Horizontal, Vertical, Margin, Grid, Center, Aspect, Scroll }

        /// <summary>The arrangement authored in the reference scene.</summary>
        public Kind Arrangement;
        /// <summary>Horizontal gap in game pixels.</summary>
        public int HorizontalGap = 4;
        /// <summary>Vertical gap in game pixels.</summary>
        public int VerticalGap = 4;
        /// <summary>Column count for a grid.</summary>
        public int Columns = 1;
        /// <summary>Box alignment across unused space, from begin (0) to end (2).</summary>
        public int Alignment;
        /// <summary>Aspect container width divided by height.</summary>
        public float AspectRatio = 1f;
        /// <summary>Aspect sizing strategy: width, height, fit, or cover.</summary>
        public int AspectStretch = 2;
        /// <summary>Aspect alignment per axis, as 0, 0.5, or 1.</summary>
        public Vector2 AspectAlignment = new Vector2(.5f, .5f);
        /// <summary>Whether the corresponding scroll axis can overflow the viewport.</summary>
        public Vector2Int ScrollAxes = Vector2Int.one;

        private const int Fill = 1;
        private const int Expand = 2;
        private const int ShrinkCenter = 4;
        private const int ShrinkEnd = 8;
        private readonly List<RectTransform> _children = new();

        /// <summary>Measures width and gathers the visible layout children.</summary>
        public override void CalculateLayoutInputHorizontal()
        {
            base.CalculateLayoutInputHorizontal();
            _children.Clear();
            _children.AddRange(rectChildren);
            float width = Measure(0);
            SetLayoutInputForAxis(width, float.PositiveInfinity, width, 0, 0);
        }

        /// <summary>Measures height after width-dependent child layout has run.</summary>
        public override void CalculateLayoutInputVertical()
        {
            float height = Measure(1);
            SetLayoutInputForAxis(height, float.PositiveInfinity, height, 0, 1);
        }

        /// <summary>Places the children horizontally before wrapped text is measured.</summary>
        public override void SetLayoutHorizontal() => Arrange(0);

        /// <summary>Places the children vertically using the measured content height.</summary>
        public override void SetLayoutVertical() => Arrange(1);

        /// <summary>Returns the largest required cross size, summed box size, or sum of the grid tracks.</summary>
        private float Measure(int axis)
        {
            if (Arrangement == Kind.Scroll && ScrollAxes[axis] != 0) return 0;
            if (Arrangement == Kind.Grid)
            {
                GridTracks(axis, out var sizes, out _);
                int occupied = TrackCount(axis);
                int total = Gap(axis) * Mathf.Max(0, occupied - 1);
                for (int i = 0; i < occupied; i++) total += sizes[i];
                return total;
            }

            bool sum = IsBoxAxis(axis);
            float size = 0;
            foreach (RectTransform child in _children)
            {
                float minimum = LayoutUtility.GetMinSize(child, axis);
                if (Arrangement == Kind.Horizontal || Arrangement == Kind.Vertical)
                    minimum = Mathf.Ceil(minimum);
                size = sum ? size + minimum : Mathf.Max(size, minimum);
            }
            if (sum) size += Gap(axis) * Mathf.Max(0, _children.Count - 1);
            if (Arrangement == Kind.Margin) size += axis == 0 ? padding.horizontal : padding.vertical;
            return size;
        }

        /// <summary>Applies the arrangement along one axis without disturbing the measured other axis.</summary>
        private void Arrange(int axis)
        {
            if (_children.Count == 0) return;
            Vector2 area = rectTransform.rect.size;
            float extent = area[axis];
            if (IsBoxAxis(axis))
            {
                ArrangeBox(axis, (int)extent);
                return;
            }
            if (Arrangement == Kind.Grid)
            {
                ArrangeGrid(axis, extent);
                return;
            }

            foreach (RectTransform child in _children)
            {
                float min = LayoutUtility.GetMinSize(child, axis);
                float start = 0;
                float length = extent;
                switch (Arrangement)
                {
                    case Kind.Margin:
                        start = axis == 0 ? padding.left : padding.top;
                        length -= axis == 0 ? padding.horizontal : padding.vertical;
                        break;
                    case Kind.Center:
                        start = Mathf.Floor((extent - min) / 2);
                        length = min;
                        break;
                    case Kind.Aspect:
                        float fitWidth = area.x / AspectRatio;
                        float scale = AspectStretch switch
                        {
                            0 => fitWidth,
                            1 => area.y,
                            3 => Mathf.Max(fitWidth, area.y),
                            _ => Mathf.Min(fitWidth, area.y)
                        };
                        length = Mathf.Max(min, axis == 0 ? scale * AspectRatio : scale);
                        start = (extent - length) * AspectAlignment[axis];
                        break;
                    case Kind.Scroll:
                        length = ScrollAxes[axis] != 0 ? Mathf.Max(extent, min) : extent;
                        break;
                    default:
                        // BoxContainer truncates both extents before it assigns its children.
                        length = (int)extent;
                        break;
                }
                Place(child, axis, start, length);
            }
        }

        /// <summary>Distributes the stretch space by weight, removing children whose shares fall below minimum.</summary>
        private void ArrangeBox(int axis, int extent)
        {
            int count = _children.Count;
            int gap = Gap(axis);
            var sizes = new int[count];
            var ratios = new float[count];
            int occupied = gap * (count - 1);
            int stretchSpace = 0;
            float totalWeight = 0;
            for (int i = 0; i < count; i++)
            {
                RectTransform child = _children[i];
                sizes[i] = Mathf.CeilToInt(LayoutUtility.GetMinSize(child, axis));
                occupied += sizes[i];
                if ((Flags(child, axis) & Expand) == 0) continue;
                var layout = child.GetComponent<AxControlLayout>();
                ratios[i] = layout != null ? layout.StretchRatio : 1f;
                totalWeight += ratios[i];
                stretchSpace += sizes[i];
            }
            stretchSpace += Mathf.Max(0, extent - occupied);
            var distributed = (int[])sizes.Clone();
            while (totalWeight > 0)
            {
                bool fits = true;
                float error = 0;
                for (int i = 0; i < count; i++)
                {
                    if (ratios[i] <= 0) continue;
                    float share = stretchSpace * ratios[i] / totalWeight;
                    error += share - (int)share;
                    if (error >= 1)
                    {
                        share += 1;
                        error -= 1;
                    }
                    if (share >= sizes[i])
                    {
                        distributed[i] = (int)share;
                        continue;
                    }
                    totalWeight -= ratios[i];
                    ratios[i] = 0;
                    stretchSpace -= sizes[i];
                    distributed[i] = sizes[i];
                    fits = false;
                    break;
                }
                if (fits) break;
            }

            int unused = extent - gap * (count - 1);
            foreach (int size in distributed) unused -= size;
            int cursor = Mathf.Max(0, unused) * Alignment / 2;
            for (int i = 0; i < count; i++)
            {
                int length = i == count - 1 && ratios[i] > 0 ? extent - cursor : distributed[i];
                Place(_children[i], axis, cursor, length);
                cursor += length + gap;
            }
        }

        /// <summary>Calculates and applies the original's equal-size expansion for grid rows or columns.</summary>
        private void ArrangeGrid(int axis, float extent)
        {
            GridTracks(axis, out var sizes, out var expands);
            int gap = Gap(axis);
            float pool = extent - gap * Mathf.Max(0, TrackCount(axis) - 1);
            int expandCount = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                if (expands[i]) expandCount++;
                else pool -= sizes[i];
            }
            while (expandCount > 0)
            {
                int largest = -1;
                for (int i = 0; i < sizes.Length; i++)
                    if (expands[i] && (largest < 0 || sizes[i] > sizes[largest])) largest = i;
                if (pool / expandCount >= sizes[largest]) break;
                expands[largest] = false;
                expandCount--;
                pool -= sizes[largest];
            }

            int share = expandCount == 0 ? 0 : (int)(pool / expandCount);
            int remainder = (int)pool - expandCount * share;
            var starts = new int[sizes.Length];
            for (int i = 0; i < sizes.Length; i++)
            {
                if (expands[i]) sizes[i] = share + (remainder-- > 0 ? 1 : 0);
                if (i + 1 < sizes.Length) starts[i + 1] = starts[i] + sizes[i] + gap;
            }
            int columns = Mathf.Max(1, Columns);
            for (int i = 0; i < _children.Count; i++)
            {
                int track = axis == 0 ? i % columns : i / columns;
                Place(_children[i], axis, starts[track], sizes[track]);
            }
        }

        /// <summary>Collects the largest minimum size and any expand flag in each track.</summary>
        private void GridTracks(int axis, out int[] sizes, out bool[] expands)
        {
            int columns = Mathf.Max(1, Columns);
            int count = axis == 0 ? columns : TrackCount(axis);
            sizes = new int[count];
            expands = new bool[count];
            for (int i = 0; i < _children.Count; i++)
            {
                RectTransform child = _children[i];
                int track = axis == 0 ? i % columns : i / columns;
                sizes[track] = Mathf.Max(sizes[track], Mathf.CeilToInt(LayoutUtility.GetMinSize(child, axis)));
                expands[track] |= (Flags(child, axis) & Expand) != 0;
            }
            if (axis == 0)
                for (int i = _children.Count; i < count; i++) expands[i] = true;
        }

        /// <summary>Counts occupied grid tracks. Unoccupied columns expand without contributing gaps.</summary>
        private int TrackCount(int axis)
        {
            int columns = Mathf.Max(1, Columns);
            return axis == 0 ? Mathf.Min(columns, _children.Count) : (_children.Count + columns - 1) / columns;
        }

        /// <summary>Fits a child into its assigned cell using the original fill and shrink flags.</summary>
        private void Place(RectTransform child, int axis, float start, float length)
        {
            int flags = Flags(child, axis);
            float minimum = LayoutUtility.GetMinSize(child, axis);
            float size = (flags & Fill) != 0 ? Mathf.Max(minimum, length) : minimum;
            if ((flags & Fill) == 0)
            {
                if ((flags & ShrinkEnd) != 0) start += length - size;
                else if ((flags & ShrinkCenter) != 0) start += Mathf.Floor((length - size) / 2);
            }
            SetChildAlongAxis(child, axis, start, size);
        }

        /// <summary>Reads the authored size flags. Dynamically added controls fill by default.</summary>
        private static int Flags(RectTransform child, int axis)
        {
            var layout = child.GetComponent<AxControlLayout>();
            return layout != null ? layout.SizeFlags[axis] : Fill;
        }

        /// <summary>True along the ordering axis of a box.</summary>
        private bool IsBoxAxis(int axis) => axis == 0 ? Arrangement == Kind.Horizontal : Arrangement == Kind.Vertical;

        /// <summary>Gets the authored separation for an axis.</summary>
        private int Gap(int axis) => axis == 0 ? HorizontalGap : VerticalGap;
    }
}
