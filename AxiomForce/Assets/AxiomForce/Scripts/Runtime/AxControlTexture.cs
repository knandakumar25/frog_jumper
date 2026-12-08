using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Draws the Phase 5 the original TextureRect quad calculation within a uGUI RectTransform.</summary>
    public sealed class AxControlTexture : RawImage, ILayoutElement
    {
        /// <summary>The original sizing mode for the texture within the allocated area.</summary>
        public AxStretchMode Stretch;
        /// <summary>The original contribution of the texture to the Control's minimum size.</summary>
        public AxExpandMode Expand;
        /// <summary>Flips the texture horizontally around the original's drawing origin.</summary>
        public bool FlipHorizontal;
        /// <summary>Flips the texture vertically around the original's drawing origin.</summary>
        public bool FlipVertical;

        /// <summary>Returns the source texture dimensions.</summary>
        private Vector2 Dimensions => texture != null ? new Vector2(texture.width, texture.height) : Vector2.zero;
        /// <summary>Reports the texture-dependent minimum resolved by the shared Phase 5 code.</summary>
        private Vector2 Minimum => AxTextureRect.GetMinimumSize(Dimensions, Expand, rectTransform.rect.size);
        /// <summary>Texture contribution to horizontal minimum size.</summary>
        public float minWidth => Minimum.x;
        /// <summary>Texture contribution to vertical minimum size.</summary>
        public float minHeight => Minimum.y;
        /// <summary>The texture does not cap the Control's width.</summary>
        public float maxWidth => float.PositiveInfinity;
        /// <summary>The texture does not cap the Control's height.</summary>
        public float maxHeight => float.PositiveInfinity;
        /// <summary>The texture's preferred width is its minimum.</summary>
        public float preferredWidth => minWidth;
        /// <summary>The texture's preferred height is its minimum.</summary>
        public float preferredHeight => minHeight;
        /// <summary>Parent flags determine horizontal expansion.</summary>
        public float flexibleWidth => -1;
        /// <summary>Parent flags determine vertical expansion.</summary>
        public float flexibleHeight => -1;
        /// <summary>Combined with authored and container minimums by uGUI.</summary>
        public int layoutPriority => 0;
        /// <summary>Width follows the current texture dimensions.</summary>
        public void CalculateLayoutInputHorizontal() { }
        /// <summary>Height follows the current texture dimensions.</summary>
        public void CalculateLayoutInputVertical() { }

        /// <summary>Converts each top-left the original quad and its UVs into uGUI space.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (texture == null) return;
            Rect area = rectTransform.rect;
            foreach (var quad in AxTextureRect.GetQuads(Dimensions, area.size, Stretch, FlipHorizontal, FlipVertical))
            {
                int first = mesh.currentVertCount;
                float left = area.xMin + quad.Dst.x;
                float top = area.yMax - quad.Dst.y;
                float right = left + quad.Dst.width;
                float bottom = top - quad.Dst.height;
                mesh.AddVert(new Vector3(left, top), color, new Vector2(quad.Uv.x, 1 - quad.Uv.y));
                mesh.AddVert(new Vector3(left, bottom), color, new Vector2(quad.Uv.x, 1 - quad.Uv.w));
                mesh.AddVert(new Vector3(right, bottom), color, new Vector2(quad.Uv.z, 1 - quad.Uv.w));
                mesh.AddVert(new Vector3(right, top), color, new Vector2(quad.Uv.z, 1 - quad.Uv.y));
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }
        }
    }
}
