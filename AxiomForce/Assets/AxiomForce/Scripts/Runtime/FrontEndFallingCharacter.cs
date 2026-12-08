#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Draws a decorative operative from the imported idle atlas as it falls and spins.</summary>
    internal sealed class FrontEndFallingCharacter : MonoBehaviour
    {
        private RectTransform _viewport = null!;
        private RawImage _image = null!;
        private SpriteFramesData.Animation? _idle;
        private float _speed;
        private float _spin;
        private int _frame;
        private float _frameTime;

        /// <summary>Starts a falling operative at an authored top-left point with no gameplay dependencies.</summary>
        internal static void Bind(Transform viewport, string operativeId = "cyber_shogun",
            Vector2 start = default, float speed = 200, float rotation = 2)
        {
            var node = new GameObject("FallingOperative", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)node.transform;
            rect.SetParent(viewport, false);
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.anchoredPosition = new Vector2(start.x, -start.y);
            var motion = node.AddComponent<FrontEndFallingCharacter>();
            motion._viewport = (RectTransform)viewport;
            motion._image = node.GetComponent<RawImage>();
            motion._image.raycastTarget = false;
            motion._idle = AssetPaths.Load<SpriteFramesData>($"app://assets/characters/rendered/{operativeId}.frames")?.Find("idle");
            motion._speed = speed;
            motion._spin = rotation * (Random.value > .5f ? 1 : -1);
            motion.DrawFrame();
        }

        /// <summary>Moves in reference pixels, plays authored frame durations, and frees the sprite offscreen.</summary>
        private void Update()
        {
            var rect = (RectTransform)transform;
            float delta = Time.unscaledDeltaTime;
            rect.anchoredPosition += Vector2.down * (_speed * delta);
            rect.Rotate(0, 0, -_spin * Mathf.Rad2Deg * delta);
            if (-rect.anchoredPosition.y > _viewport.rect.height + 50) { Destroy(gameObject); return; }
            if (_idle == null || _idle.frames.Count == 0 || _idle.speed <= 0) return;
            _frameTime += delta * _idle.speed;
            while (_frameTime >= Mathf.Max(.001f, _idle.frames[_frame].duration))
            {
                _frameTime -= Mathf.Max(.001f, _idle.frames[_frame].duration);
                _frame = (_frame + 1) % _idle.frames.Count;
                DrawFrame();
            }
        }

        /// <summary>Samples the imported frame region and keeps the reference 0.37 scale.</summary>
        private void DrawFrame()
        {
            var sprite = _idle != null && _idle.frames.Count > 0 ? _idle.frames[_frame].sprite : null;
            _image.enabled = sprite != null;
            if (sprite == null) return;
            var region = sprite.rect;
            var texture = sprite.texture;
            _image.texture = texture;
            _image.uvRect = new Rect(region.x / texture.width, region.y / texture.height,
                region.width / texture.width, region.height / texture.height);
            _image.rectTransform.sizeDelta = region.size * .37f;
        }
    }
}
