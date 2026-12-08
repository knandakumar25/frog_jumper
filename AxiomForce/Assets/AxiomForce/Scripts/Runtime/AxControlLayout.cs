using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Serialized layout data copied from an original Control, plus its live content minimum.</summary>
    [DisallowMultipleComponent]
    public sealed class AxControlLayout : UIBehaviour, ILayoutElement, ILayoutSelfController
    {
        /// <summary>The scene resource path and scene-relative node path that identify the authored node.</summary>
        public string SourceIdentity = "";
        /// <summary>The authored custom minimum width and height.</summary>
        public Vector2 MinimumSize;
        /// <summary>The original horizontal and vertical size flags.</summary>
        public Vector2Int SizeFlags = Vector2Int.one;
        /// <summary>Relative stretch weight used by a BoxContainer.</summary>
        public float StretchRatio = 1f;
        /// <summary>Optional text whose contents establish this Control's minimum size.</summary>
        public TMP_Text Caption;
        /// <summary>The authored label and its outline in game pixels.</summary>
        public TMP_Text OutlineCaption;
        public int OutlineSize;
        public Color OutlineColor;
        /// <summary>Combined left/right and top/bottom insets needed around the caption.</summary>
        public Vector2 CaptionInsets;
        /// <summary>Whether wrapped text supplies a height but leaves the authored width unconstrained.</summary>
        public bool Wrap;
        /// <summary>Whether the Control sizes freely from its authored anchors.</summary>
        public bool Anchored;
        /// <summary>Authored Unity offsets before the original minimum-size growth is applied.</summary>
        public Vector2 OriginalMinOffset, OriginalMaxOffset;
        /// <summary>The original minimum-size growth on each axis, toward begin, end, or both.</summary>
        public Vector2Int Grow = Vector2Int.one;
        private Material _outlineMaterial;

        /// <summary>Minimum width reported to containers.</summary>
        public float minWidth => Mathf.Max(MinimumSize.x, CaptionInsets.x +
            (Caption != null && !Wrap ? Caption.preferredWidth : 0));
        /// <summary>Minimum height reported to containers after width is assigned.</summary>
        public float minHeight => Mathf.Max(MinimumSize.y, CaptionInsets.y + CaptionHeight());
        /// <summary>The authored Phase 8 Controls do not cap their width.</summary>
        public float maxWidth => float.PositiveInfinity;
        /// <summary>The authored Phase 8 Controls do not cap their height.</summary>
        public float maxHeight => float.PositiveInfinity;
        /// <summary>The original uses the minimum width unless a desired size is explicitly provided.</summary>
        public float preferredWidth => minWidth;
        /// <summary>The original uses the minimum height unless a desired size is explicitly provided.</summary>
        public float preferredHeight => minHeight;
        /// <summary>The original expand flags are applied by the parent container.</summary>
        public float flexibleWidth => -1;
        /// <summary>The original expand flags are applied by the parent container.</summary>
        public float flexibleHeight => -1;
        /// <summary>Uses the same layout priority as the container itself.</summary>
        public int layoutPriority => 0;

        /// <summary>Width is read directly from the current caption and authored minimum.</summary>
        public void CalculateLayoutInputHorizontal() { }
        /// <summary>Height is read directly after horizontal layout.</summary>
        public void CalculateLayoutInputVertical() { }
        /// <summary>Enforces the minimum width without moving the opposite authored edge.</summary>
        public void SetLayoutHorizontal() => ApplyGrowth(0);
        /// <summary>Enforces the minimum height without moving the opposite authored edge.</summary>
        public void SetLayoutVertical() => ApplyGrowth(1);

        /// <summary>Adds newly visible nodes to the next Canvas layout rebuild.</summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            if (Application.isPlaying && _outlineMaterial == null && OutlineSize > 0 && OutlineCaption != null)
                ApplyOutline();
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }

        /// <summary>Converts authored pixels to the SDF shader's available distance range.</summary>
        private void ApplyOutline()
        {
            var caption = OutlineCaption;
            var source = caption.fontSharedMaterial;
            if (source == null || !source.HasProperty(ShaderUtilities.ID_GradientScale)) return;
            float glyphScale = caption.fontSize / caption.font.faceInfo.pointSize;
            float range = (source.GetFloat(ShaderUtilities.ID_GradientScale) - 1f) * glyphScale;
            // TMP centers the outline on the glyph edge. Expanding the face by the same amount puts it outside.
            float width = Mathf.Min(.5f, OutlineSize / (4f * Mathf.Max(range, 1f)));
            _outlineMaterial = new Material(source) { hideFlags = HideFlags.DontSave };
            _outlineMaterial.SetColor(ShaderUtilities.ID_OutlineColor, OutlineColor);
            _outlineMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            _outlineMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, width);
            _outlineMaterial.EnableKeyword("OUTLINE_ON");
            caption.fontSharedMaterial = _outlineMaterial;
            caption.UpdateMeshPadding();
        }

        /// <summary>Releases the outline instance owned by this Control.</summary>
        protected override void OnDestroy()
        {
            if (_outlineMaterial != null) Destroy(_outlineMaterial);
            base.OnDestroy();
        }

        /// <summary>Removes hidden nodes from ancestor container measurements.</summary>
        protected override void OnDisable()
        {
            base.OnDisable();
            if (transform.parent is RectTransform parent) LayoutRebuilder.MarkLayoutForRebuild(parent);
        }

        /// <summary>Measures the caption and supplies the current available width to wrapped labels.</summary>
        private float CaptionHeight()
        {
            if (Caption == null) return 0;
            if (!Wrap) return Caption.preferredHeight;
            float width = Mathf.Max(1, ((RectTransform)transform).rect.width - CaptionInsets.x);
            return Caption.GetPreferredValues(Caption.text, width, 0).y;
        }

        /// <summary>Maps the original's Begin/End/Both growth to Unity offsets on the rotated Y axis.</summary>
        private void ApplyGrowth(int axis)
        {
            if (!Anchored || transform.parent is not RectTransform parent) return;
            var rect = (RectTransform)transform;
            float span = (rect.anchorMax[axis] - rect.anchorMin[axis]) * parent.rect.size[axis];
            span += OriginalMaxOffset[axis] - OriginalMinOffset[axis];
            float extra = Mathf.Max(0, LayoutUtility.GetMinSize(rect, axis) - span);
            int direction = axis == 0 || Grow[axis] == 2 ? Grow[axis] : 1 - Grow[axis];
            float fromMin = direction == 0 ? extra : direction == 2 ? extra / 2 : 0;
            var offsetMin = rect.offsetMin;
            var offsetMax = rect.offsetMax;
            offsetMin[axis] = OriginalMinOffset[axis] - fromMin;
            offsetMax[axis] = OriginalMaxOffset[axis] + extra - fromMin;
            if (offsetMin != rect.offsetMin) rect.offsetMin = offsetMin;
            if (offsetMax != rect.offsetMax) rect.offsetMax = offsetMax;
        }
    }
}
