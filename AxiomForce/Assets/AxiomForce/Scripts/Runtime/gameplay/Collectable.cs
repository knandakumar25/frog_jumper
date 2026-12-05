using System.Collections;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Pickup trigger matching Godot's <c>collectable.gd</c>: plays the pickup sound, waits 0.2 s,
    /// destroys itself, and increments <see cref="LevelGameManager.AddPoint"/>.
    /// </summary>
    public sealed class Collectable : MonoBehaviour
    {
        public float Radius = 16f;

        private GodotArea2D? _area;
        private GodotAudioStreamPlayer? _coinSound;
        private bool _collected;

        private void Awake()
        {
            _area = GetComponent<GodotArea2D>() ?? gameObject.AddComponent<GodotArea2D>();
            var colTransform = transform.Find("CollisionShape2D");
            if (colTransform != null)
            {
                var col = colTransform.GetComponent<GodotCollisionShape2D>()
                    ?? colTransform.gameObject.AddComponent<GodotCollisionShape2D>();
                col.Kind = GodotShapeKind.Circle;
                col.Radius = Radius;
            }
            _area.RebuildShapes();
            _coinSound = transform.Find("CoinSound")?.GetComponent<GodotAudioStreamPlayer>();
            _area.BodyEntered += OnBodyEntered;
        }

        private void OnBodyEntered(GodotCollisionNode2D? body)
        {
            if (_collected || body is not GodotCharacterBody2D) return;
            _collected = true;
            _coinSound?.Play();
            StartCoroutine(CollectRoutine());
        }

        private IEnumerator CollectRoutine()
        {
            yield return new WaitForSeconds(0.2f);
            var manager = FindAnyObjectByType<LevelGameManager>();
            manager?.AddPoint();
            Destroy(gameObject);
        }
    }
}
