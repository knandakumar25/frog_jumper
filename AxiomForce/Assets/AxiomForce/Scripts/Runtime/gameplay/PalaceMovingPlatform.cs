#nullable enable
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// A timber platform that glides back and forth between its spawn point and spawn point + <see cref="Travel"/>.
    /// </summary>
    public sealed class PalaceMovingPlatform : MonoBehaviour
    {
        public Vector2 Size = new Vector2(180f, 28f);
        public Vector2 Travel = new Vector2(280f, 0f);
        public float Period = 5f;
        public float PhaseOffset;

        private AxStaticBody2D? _body;
        private AxCollisionShape2D? _shape;
        private AxCanvasItem? _canvasItem;
        private Vector2 _origin;
        private float _time;
        private bool _built;

        private void Awake() => EnsureBuilt();

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _body = GetComponent<AxStaticBody2D>() ?? gameObject.AddComponent<AxStaticBody2D>();
            _body.Body.CollisionLayer = 1u;
            _body.Body.CollisionMask = 0u;
            _body.Body.ConstantLinearVelocity = default;

            var colGo = transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            if (colGo.transform.parent != transform) colGo.transform.SetParent(transform, false);
            _shape = colGo.GetComponent<AxCollisionShape2D>() ?? colGo.AddComponent<AxCollisionShape2D>();
            _shape.Kind = AxShapeKind.Rectangle;
            _shape.Size = Size;
            _shape.Position = Size * 0.5f;
            _shape.OneWayCollision = true;
            _shape.OneWayCollisionMargin = 10f;
            _body.RebuildShapes();

            _origin = _body.Position;
            _time = PhaseOffset;

            _canvasItem = GetComponent<AxCanvasItem>() ?? gameObject.AddComponent<AxCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        public void SetSpawnPosition(Vector2 pos)
        {
            EnsureBuilt();
            _origin = pos;
            _time = PhaseOffset;
            if (_body != null) _body.Position = pos;
        }

        private void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        /// <summary>Eases between the two route ends (cosine easing).</summary>
        public void StepPhysics(float dt)
        {
            if (_body == null) return;
            _time += dt;
            float t = (1f - Mathf.Cos(_time / Mathf.Max(0.01f, Period) * (Mathf.PI * 2f))) * 0.5f;
            _body.Position = _origin + Travel * t;
            Redraw();
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(AxCanvas canvas)
        {
            PalacePlatform.DrawSurface(canvas, Size, PalaceSurface.Wood, true, 0f);
            CanvasColor thrust = Phase11Helper.ToCanvasColor(0.506f, 0.89f, 0.902f, 1f);
            for (float x = 28f; x < Size.x; x += 62f)
                canvas.DrawLine(x, Size.y, x, Size.y + 8f + Mathf.Sin(_time * 12f + x) * 3f, thrust, 4f, true);
        }
    }
}
