#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Draws the dossier's short-lived parry and slam arc using the canvas tint and mask.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class FrontEndPreviewArc : MaskableGraphic
    {
        private Vector2 _centre;
        private float _radius, _start, _end, _stroke;

        /// <summary>Sets unscaled local geometry and opacity for the current preview frame.</summary>
        internal void Draw(Vector2 centre, float radius, float start, float end, float stroke, float opacity)
        {
            _centre = centre;
            _radius = radius;
            _start = start;
            _end = end;
            _stroke = stroke;
            color = new Color(.25f, .9f, 1, opacity);
            enabled = true;
            SetVerticesDirty();
        }

        /// <summary>Builds a 32-segment ring strip at the current radial width.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_radius <= 0) return;
            const int steps = 32;
            for (int step = 0; step <= steps; step++)
            {
                float rad = Mathf.Lerp(_start, _end, step / (float)steps) * Mathf.Deg2Rad;
                var normal = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                mesh.AddVert(_centre + normal * (_radius - _stroke / 2), color, Vector2.zero);
                mesh.AddVert(_centre + normal * (_radius + _stroke / 2), color, Vector2.zero);
                if (step == 0) continue;
                int vertex = step * 2;
                mesh.AddTriangle(vertex - 2, vertex - 1, vertex);
                mesh.AddTriangle(vertex - 1, vertex + 1, vertex);
            }
        }
    }
}
