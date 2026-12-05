using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Renders bounded, seekable deployment rain, sweeps, sparks and communications graphics.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class FrontEndDeploymentEffects : MaskableGraphic
    {
        private float _time;
        private Vector2 _hero;

        /// <summary>Records the stage clock and operative position for the next canvas rebuild.</summary>
        internal void Sample(float time, Vector2 hero)
        {
            _time = time;
            _hero = hero;
            SetVerticesDirty();
        }

        /// <summary>Returns the shared position of one drone, its beam and its warning light.</summary>
        internal static Vector2 DronePosition(float time, int index) => new(
            300 + index * 570 + Mathf.Sin(time * .27f + index) * 140,
            190 + index * 58 + Mathf.Sin(time * .9f + index) * 12);

        /// <summary>Draws all stage effects in one bounded mesh ordered above the moving layers.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float t = _time;
            for (int depth = 0; depth < 3; depth++)
            for (int i = 0; i < 70; i++)
            {
                float x = Mathf.Repeat(i * 173.7f + depth * 63 - t * (65 + depth * 25), 2600) - 350;
                float y = Mathf.Repeat(i * 97.3f + t * (280 + depth * 170), 1300) - 100;
                Line(mesh, new Vector2(x, y), new Vector2(x - 5 - depth * 3, y + 14 + depth * 8),
                    1 + depth * .4f, new Color(.36f, .66f, .78f, .10f + depth * .07f));
            }
            for (int i = 0; i < 3; i++)
            {
                var drone = DronePosition(t, i);
                float aim = Mathf.Sin(t * .5f + i) * 180;
                Triangle(mesh, drone, drone + new Vector2(aim - 90, 590), drone + new Vector2(aim + 130, 590),
                    new Color(.40f, .75f, .85f, .055f));
                var center = drone + Vector2.up * 8;
                for (int edge = 0; edge < 12; edge++)
                {
                    float angle = edge * Mathf.PI / 6;
                    Triangle(mesh, center, center + Radius(angle, 3), center + Radius(angle + Mathf.PI / 6, 3),
                        new Color(.9f, .2f, .22f));
                }
            }
            for (int i = 0; i < 8; i++)
            {
                float x = Mathf.Repeat(i * 230 + t * 240, 2300) - 200;
                Line(mesh, new Vector2(x, 875), new Vector2(x + 45, 871), 3, new Color(.16f, .76f, .85f, .6f));
            }
            if (t >= 20 && t < 32) DrawAction(mesh, t);
            if (t > 17.2f && t < 17.7f)
            {
                var blade = _hero + new Vector2(155, -220);
                Line(mesh, blade - Vector2.right * 26, blade + Vector2.right * 26, 2, new Color(.9f, 1, 1));
                Line(mesh, blade - Vector2.up * 18, blade + Vector2.up * 18, 2, new Color(.9f, 1, 1));
            }
            if (t >= 32) DrawTransmission(mesh, t);
        }

        /// <summary>Draws the enemy sweep, landing sparks and dash trails during the action shot.</summary>
        private void DrawAction(VertexHelper mesh, float time)
        {
            float scanX = 1390 + Mathf.Sin(time * .7f) * 90;
            Triangle(mesh, new Vector2(scanX, 250), new Vector2(scanX - 60, 760), new Vector2(scanX + 90, 760),
                new Color(.95f, .16f, .22f, .13f));
            float burst = time - 26.8f;
            if (burst >= 0 && burst < .7f)
                for (int i = 0; i < 14; i++)
                {
                    var point = new Vector2(1120 + (i - 7) * burst * 65, 765 - Mathf.Sin(burst * Mathf.PI) * (30 + i * 8));
                    Line(mesh, point, point + new Vector2(8, 5), 2, new Color(1, .68f, .3f, 1 - burst / .7f));
                }
            if (time >= 27.8f && time < 29.3f)
                for (int i = 0; i < 5; i++)
                    Line(mesh, _hero + new Vector2(-250, -80 - i * 24), _hero + new Vector2(-70, -90 - i * 24),
                        3, new Color(.3f, .85f, 1, .5f));
        }

        /// <summary>Builds the transmission panel and expanding circle behind AXIOM-7.</summary>
        private static void DrawTransmission(VertexHelper mesh, float time)
        {
            float assembly = FrontEndDeployment.Ease(32, 34, time);
            float right = 240 + 1440 * assembly;
            var tint = new Color(.015f, .045f, .075f, .96f);
            Triangle(mesh, new Vector2(240, 180), new Vector2(right, 180), new Vector2(right, 830), tint);
            Triangle(mesh, new Vector2(240, 180), new Vector2(right, 830), new Vector2(240, 830), tint);
            var center = new Vector2(1270, 465);
            const float start = -Mathf.PI / 2;
            float step = 2 * Mathf.PI * assembly / 100;
            for (int i = 0; i < 100; i++)
                Line(mesh, center + Radius(start + i * step, 255), center + Radius(start + (i + 1) * step, 255),
                    2, new Color(.23f, .82f, .91f));
            for (int i = 0; i < 22; i++)
            {
                float y = 230 + i * 25;
                Line(mesh, new Vector2(280, y), new Vector2(280 + (140 + i % 5 * 45) * assembly, y),
                    2, new Color(.1f, .48f, .58f, .35f));
            }
        }

        /// <summary>Samples a point on a circle.</summary>
        private static Vector2 Radius(float angle, float radius) => new(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

        /// <summary>Appends a quad of the requested physical stroke width.</summary>
        private static void Line(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color tint)
        {
            var delta = end - start;
            if (delta.sqrMagnitude <= 0) return;
            var normal = new Vector2(-delta.y, delta.x).normalized * (width * .5f);
            Triangle(mesh, start + normal, end + normal, end - normal, tint);
            Triangle(mesh, start + normal, end - normal, start - normal, tint);
        }

        /// <summary>Appends a flat-colored triangle and flips Y into the canvas coordinate system.</summary>
        private static void Triangle(VertexHelper mesh, Vector2 first, Vector2 second, Vector2 third, Color tint)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(new Vector2(first.x, -first.y), tint, Vector2.zero);
            mesh.AddVert(new Vector2(second.x, -second.y), tint, Vector2.zero);
            mesh.AddVert(new Vector2(third.x, -third.y), tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
        }
    }
}
