using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Draws the loading screen's two counter-rotating rings and pulse core.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class FrontEndSpinner : MaskableGraphic
    {
        private float _angle;
        private static readonly Color Cyan = new(0, .94f, 1);
        private static readonly Color Magenta = new(1, 0, .5f);

        /// <summary>Advances both rings using UI time.</summary>
        private void Update()
        {
            _angle = Mathf.Repeat(_angle + Time.unscaledDeltaTime * 4.5f, Mathf.PI * 40);
            SetVerticesDirty();
        }

        /// <summary>Builds the reference arcs and core with bounded segment counts.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 center = rectTransform.rect.center;
            const float tau = Mathf.PI * 2;
            Ring(mesh, center, 36, 5, 0, tau, 48, new Color(.04f, .08f, .22f, .85f));
            Ring(mesh, center, 36, 5, -_angle, Mathf.PI * .75f, 32, Cyan);
            Ring(mesh, center, 36, 9, -_angle, Mathf.PI * .75f, 32, new Color(0, .94f, 1, .35f));
            Ring(mesh, center, 26, 3.5f, 0, tau, 36, new Color(.04f, .08f, .22f, .65f));
            Ring(mesh, center, 26, 3.5f, _angle * 1.35f, Mathf.PI * .55f, 24, Magenta);
            Ring(mesh, center, 26, 6, _angle * 1.35f, Mathf.PI * .55f, 24, new Color(1, 0, .5f, .35f));
            Ring(mesh, center, 2.5f, 5, 0, tau, 24, new Color(0, .94f, 1, .3f));
            Ring(mesh, center, 1.75f, 3.5f, 0, tau, 16, Cyan);
        }

        /// <summary>Appends one arc using consecutive inner and outer vertex pairs.</summary>
        private static void Ring(VertexHelper mesh, Vector2 center, float radius, float thickness,
            float start, float sweep, int segments, Color tint)
        {
            int offset = mesh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float angle = start - sweep * i / segments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + direction * (radius - thickness / 2), tint, Vector2.zero);
                mesh.AddVert(center + direction * (radius + thickness / 2), tint, Vector2.zero);
                if (i == 0) continue;
                int edge = offset + i * 2;
                mesh.AddTriangle(edge - 2, edge - 1, edge);
                mesh.AddTriangle(edge, edge - 1, edge + 1);
            }
        }
    }
}
