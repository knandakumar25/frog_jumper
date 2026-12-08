using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// The closed face of a <c>CyberDropdown</c> (frog_jumper/scripts/ui/CyberDropdown.cs <c>_Draw</c>): a
    /// chamfered octagon whose fill, outline color and outline width follow hover, keyboard focus and the open list,
    /// plus the two short top reticles and the ▼/▲ arrow.
    /// </summary>
    /// <remarks>
    /// <para>The component is the dropdown's own graphic, so it also receives the pointer raycast that opens the
    /// list. It sits on the same object as the <see cref="TMP_Dropdown"/> and reads <see cref="TMP_Dropdown.IsExpanded"/>
    /// for the open state.</para>
    /// <para>The original sets <c>_isHovered</c> on focus or pointer entry and clears it on focus loss (or pointer exit
    /// without focus). Opening the list moves focus to an item, so the open body shows the normal fill with the
    /// magenta, thicker outline. The state is refreshed by the input callbacks, by <see cref="CyberDropdownItem"/>
    /// when the list is built, and once a frame in case the list closed without an input callback.</para>
    /// <para>It also places the open list as the original's <c>OpenPopup</c> does (<see cref="PlaceList"/>). TMP shrinks a
    /// short list to its items and mirrors it about the button when it would leave the canvas, which left the fixed
    /// 260-pixel panel hanging over the button. The original's popup is always the full 276 pixels (260 plus the 8-pixel
    /// panel margin on each side) and opens 6 pixels below the button, or 6 pixels above it when it does not fit
    /// below but fits above.</para>
    /// </remarks>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CyberDropdownBody : MaskableGraphic, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        private const float Cut = 12f;
        private const float Reticle = 6f;
        /// <summary>How far the list's <c>__Panel</c> background extends beyond the list rect on each side.</summary>
        private const float PanelMargin = 8f;
        private static readonly Color FillNormal = new(.04f, .08f, .16f, .92f);
        private static readonly Color FillHover = new(.08f, .18f, .32f, .98f);
        private static readonly Color StrokeCyan = new(0f, .94f, 1f, .9f);
        private static readonly Color StrokeMagenta = new(1f, 0f, .5f, .95f);

        /// <summary>The ▼/▲ label recolored and swapped with the open state.</summary>
        public TMP_Text Arrow;

        private TMP_Dropdown _dropdown;
        private bool _pointer, _focused, _hovered, _open;
        private Transform _placedList;

        /// <summary>True while the list is shown; the arrow points up and the outline is magenta.</summary>
        public bool Open => _open;

        /// <summary>The outline color for the current state, also used for the arrow.</summary>
        public Color Stroke => _hovered || _open || _focused ? StrokeMagenta : StrokeCyan;

        /// <summary>Finds the owning dropdown and draws the initial state.</summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            _dropdown = GetComponent<TMP_Dropdown>();
            Refresh();
        }

        /// <summary>Clears transient pointer and focus state when the screen closes.</summary>
        protected override void OnDisable()
        {
            _pointer = _focused = _hovered = false;
            base.OnDisable();
        }

        /// <summary>Picks up a list that closed through the dropdown's own deferred teardown.</summary>
        private void LateUpdate()
        {
            if (_dropdown != null && _dropdown.IsExpanded != _open) Refresh();
            PlaceList();
        }

        /// <summary>
        /// Gives the list TMP has just built the original's full height and above-or-below placement. Runs once per opened
        /// list, after <see cref="TMP_Dropdown.Show"/> has finished; tests that capture inside the opening frame call it
        /// directly. Does nothing while the list is closed.
        /// </summary>
        public void PlaceList()
        {
            if (_dropdown == null || !_dropdown.IsExpanded || _dropdown.template == null) return;
            var list = transform.Find("Dropdown List") as RectTransform;
            if (list == null || list == _placedList) return;
            _placedList = list;

            var template = _dropdown.template;
            float gap = -template.anchoredPosition.y;          // list top below the button's bottom edge
            float height = template.sizeDelta.y;
            float needed = gap + height + PanelMargin;          // The original: 6 + 276 from the button edge

            // Room above and below the button inside the root canvas, in reference pixels (the original's viewport units).
            var canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            bool below = true;
            if (canvas != null)
            {
                var space = (RectTransform)canvas.transform;
                var corners = new Vector3[4];
                rectTransform.GetWorldCorners(corners);
                float bottom = space.InverseTransformPoint(corners[0]).y;
                float top = space.InverseTransformPoint(corners[1]).y;
                bool fitsBelow = bottom - needed >= space.rect.yMin;
                bool fitsAbove = top + needed <= space.rect.yMax;
                below = fitsBelow || !fitsAbove;
            }

            // Undo TMP's shrink and both of its flips, then anchor to the chosen edge of the button.
            list.anchorMin = list.anchorMax = new Vector2(0f, below ? 0f : 1f);
            list.pivot = new Vector2(0f, below ? 1f : 0f);
            list.sizeDelta = new Vector2(template.sizeDelta.x, height);
            list.anchoredPosition = new Vector2(template.anchoredPosition.x, below ? -gap : gap);
        }

        /// <summary>The original MouseEntered: hovered.</summary>
        public void OnPointerEnter(PointerEventData data) { _pointer = _hovered = true; Refresh(); }

        /// <summary>The original MouseExited: hovered only while focused.</summary>
        public void OnPointerExit(PointerEventData data) { _pointer = false; _hovered = _focused; Refresh(); }

        /// <summary>The original FocusEntered: hovered.</summary>
        public void OnSelect(BaseEventData data) { _focused = _hovered = true; Refresh(); }

        /// <summary>The original FocusExited: not hovered, even under the pointer.</summary>
        public void OnDeselect(BaseEventData data) { _focused = _hovered = false; Refresh(); }

        /// <summary>Re-reads the open state and redraws the body and arrow if anything changed.</summary>
        public void Refresh()
        {
            _open = _dropdown != null && _dropdown.IsExpanded;
            if (Arrow != null)
            {
                Arrow.text = _open ? "▲" : "▼";
                Arrow.color = Stroke;
            }
            SetVerticesDirty();
        }

        /// <summary>Draws the octagon fill, its outline and the top reticles in the original's order.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 2 * Cut || r.height <= 2 * Cut) return;
            // The original's points, from the top-left cut clockwise, in a y-up local space.
            var points = new[]
            {
                new Vector2(r.xMin + Cut, r.yMax), new Vector2(r.xMax - Cut, r.yMax),
                new Vector2(r.xMax, r.yMax - Cut), new Vector2(r.xMax, r.yMin + Cut),
                new Vector2(r.xMax - Cut, r.yMin), new Vector2(r.xMin + Cut, r.yMin),
                new Vector2(r.xMin, r.yMin + Cut), new Vector2(r.xMin, r.yMax - Cut)
            };
            Color fill = (_hovered || _focused ? FillHover : FillNormal) * color;
            int centre = mesh.currentVertCount;
            mesh.AddVert(r.center, fill, Vector2.zero);
            foreach (var point in points) mesh.AddVert(point, fill, Vector2.zero);
            for (int i = 0; i < points.Length; i++)
                mesh.AddTriangle(centre, centre + 1 + i, centre + 1 + (i + 1) % points.Length);

            Color stroke = Stroke * color;
            float width = _hovered || _open ? 2.5f : 1.8f;
            AddOutline(mesh, points, width, stroke);
            // DrawLine(width 2) along the top edge beside each cut.
            AddSegment(mesh, new Vector2(r.xMin + Cut, r.yMax), new Vector2(r.xMin + Cut + Reticle, r.yMax), 2f, stroke);
            AddSegment(mesh, new Vector2(r.xMax - Cut - Reticle, r.yMax), new Vector2(r.xMax - Cut, r.yMax), 2f, stroke);
        }

        /// <summary>A closed polyline of the given width centered on the points, with mitred corners (DrawPolyline).</summary>
        private static void AddOutline(VertexHelper mesh, Vector2[] points, float width, Color tint)
        {
            int count = points.Length;
            int first = mesh.currentVertCount;
            float half = width / 2;
            for (int i = 0; i < count; i++)
            {
                Vector2 previous = points[(i + count - 1) % count], point = points[i], next = points[(i + 1) % count];
                Vector2 inA = Normal(previous, point), inB = Normal(point, next);
                Vector2 miter = (inA + inB).normalized;
                float length = half / Mathf.Max(.2f, Vector2.Dot(miter, inA));
                mesh.AddVert(point + miter * length, tint, Vector2.zero);   // inside
                mesh.AddVert(point - miter * length, tint, Vector2.zero);   // outside
            }
            for (int i = 0; i < count; i++)
            {
                int a = first + i * 2, b = first + (i + 1) % count * 2;
                mesh.AddTriangle(a, b, a + 1);
                mesh.AddTriangle(a + 1, b, b + 1);
            }
        }

        /// <summary>One straight stroke of the given width centered on the segment.</summary>
        private static void AddSegment(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color tint)
        {
            Vector2 side = Normal(from, to) * (width / 2);
            int first = mesh.currentVertCount;
            mesh.AddVert(from + side, tint, Vector2.zero);
            mesh.AddVert(to + side, tint, Vector2.zero);
            mesh.AddVert(to - side, tint, Vector2.zero);
            mesh.AddVert(from - side, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        /// <summary>The unit normal pointing inside a clockwise (in y-up space) outline.</summary>
        private static Vector2 Normal(Vector2 from, Vector2 to)
        {
            Vector2 direction = to - from;
            if (direction.sqrMagnitude <= 0) return Vector2.zero;
            direction.Normalize();
            return new Vector2(-direction.y, direction.x) * -1f;
        }
    }
}
