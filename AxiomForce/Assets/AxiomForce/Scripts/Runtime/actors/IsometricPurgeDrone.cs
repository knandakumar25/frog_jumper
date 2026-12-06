#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Isometric purge drone enemy that orbits waypoints and fires at <see cref="IsometricOperative"/>.
    /// </summary>
    public sealed class IsometricPurgeDrone : MonoBehaviour
    {
        public float PatrolSpeed = 140f;
        public float Health { get; private set; } = 50f;
        public bool IsDefeated => Health <= 0f;

        private Vector2 _anchor;
        private float _time;
        private GodotAnimatedSprite2D? _sprite;

        public Vector2 Position
        {
            get => new Vector2(transform.localPosition.x * 100f, -transform.localPosition.y * 100f);
            set => transform.localPosition = AxiomForce.Parity.GodotSpace.ToUnity(value);
        }

        private void Awake()
        {
            _anchor = Position;
            var spriteGo = new GameObject("Sprite2D");
            spriteGo.transform.SetParent(transform, false);
            _sprite = spriteGo.AddComponent<GodotAnimatedSprite2D>();
            _sprite.SpriteFrames = OperativeVisuals.LoadFrames("drone");
        }

        public void SetAnchor(Vector2 anchor)
        {
            _anchor = anchor;
            Position = anchor;
        }

        public void TakeDamage(float amount)
        {
            Health = Mathf.Max(0f, Health - amount);
            if (IsDefeated) gameObject.SetActive(false);
        }

        private void Update()
        {
            if (IsDefeated) return;
            _time += Time.deltaTime;
            Position = _anchor + new Vector2(Mathf.Cos(_time * 1.4f) * 60f, Mathf.Sin(_time * 1.4f) * 32f);
        }
    }
}
