using System.Collections;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Pickup trigger matching the original's <c>collectable</c>: plays the pickup sound, waits 0.2 s,
    /// destroys itself, and increments <see cref="LevelGameManager.AddPoint"/>.
    /// </summary>
    public sealed class Collectable : MonoBehaviour
    {
        public float Radius = 16f;

        private AxArea2D? _area;
        private AxAudioStreamPlayer? _coinSound;
        private bool _collected;

        private void Awake()
        {
            _area = GetComponent<AxArea2D>() ?? gameObject.AddComponent<AxArea2D>();
            var colTransform = transform.Find("CollisionShape2D");
            if (colTransform != null)
            {
                var col = colTransform.GetComponent<AxCollisionShape2D>()
                    ?? colTransform.gameObject.AddComponent<AxCollisionShape2D>();
                col.Kind = AxShapeKind.Circle;
                col.Radius = Radius;
            }
            _area.RebuildShapes();
            _coinSound = transform.Find("CoinSound")?.GetComponent<AxAudioStreamPlayer>();
            _area.BodyEntered += OnBodyEntered;
        }

        private void OnBodyEntered(AxCollisionNode2D? body)
        {
            if (_collected || body is not AxCharacterBody2D) return;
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
