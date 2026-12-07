using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Full-height sector interlock matching Godot's <c>MissionInterlock2D.cs</c>:
    /// seals a vertical lane with a <see cref="GodotStaticBody2D"/> until <see cref="Accepted"/> returns true.
    /// </summary>
    public sealed class MissionInterlock2D : MonoBehaviour
    {
        public float Height = 400f;
        public Func<bool> Accepted = () => false;

        /// <summary>True once the interlock has opened.</summary>
        public bool IsOpen { get; private set; }

        private GodotStaticBody2D? _body;
        private GodotCanvasItem? _drawItem;

        private void Awake()
        {
            _body = GetComponent<GodotStaticBody2D>() ?? gameObject.AddComponent<GodotStaticBody2D>();
            _body.Body.CollisionLayer = 1u;
            _body.Body.CollisionMask = 0u;

            var colGo = transform.Find("CollisionShape2D")?.gameObject ?? new GameObject("CollisionShape2D");
            colGo.transform.SetParent(transform, false);
            var col = colGo.GetComponent<GodotCollisionShape2D>() ?? colGo.AddComponent<GodotCollisionShape2D>();
            col.Kind = GodotShapeKind.Rectangle;
            col.Size = new Vector2(24f, Height);
            col.Position = new Vector2(0f, -Height * 0.5f);
            _body.RebuildShapes();

            _drawItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _drawItem.Draw = DrawBarrier;
            _drawItem.QueueRedraw();
        }

        /// <summary>Sets the interlock body position in Godot coordinates.</summary>
        public void SetSpawnPosition(Vector2 pos)
        {
            if (_body != null) _body.Position = pos;
            else transform.localPosition = AxiomForce.Parity.GodotSpace.ToUnity(pos);
        }

        /// <summary>Checks the opening condition in play; nothing else calls <c>StepPhysics</c> outside tests.</summary>
        private void FixedUpdate() => StepPhysics();

        /// <summary>Evaluates <see cref="Accepted"/> and disables the barrier once satisfied.</summary>
        public void StepPhysics()
        {
            if (IsOpen || !Accepted()) return;
            IsOpen = true;
            if (_body != null) _body.Body.CollisionLayer = 0u;
            gameObject.SetActive(false);
        }

        private void DrawBarrier(GodotCanvas canvas)
        {
            canvas.DrawRect(-12f, -Height, 24f, Height, CanvasColor.FromFloat(1f, 0.733f, 0.267f, 0.22f));
            canvas.DrawLine(0f, -Height, 0f, 0f, CanvasColor.FromFloat(1f, 0.733f, 0.267f, 1f), 3f);
            canvas.DrawRect(-30f, -20f, 60f, 20f, CanvasColor.FromFloat(0.408f, 0.467f, 0.525f, 1f));
        }
    }
}
