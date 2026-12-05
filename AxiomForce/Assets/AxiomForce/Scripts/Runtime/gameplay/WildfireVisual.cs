#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Shared scale adapter for Wildfire mission props (no-op when sprite is absent).</summary>
    public static class WildfireVisual
    {
        public static void AddSprite(Transform parent, string asset, Vector2 size, Vector2 offset)
        {
            // Optional prop art loads from Resources when present; gameplay remains functional without it.
            var tex = Resources.Load<Texture2D>($"assets/environment/wildfire/{asset}");
            if (tex == null) return;
            var go = new GameObject("Art");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Phase11Helper.ToUnity(offset.x, offset.y);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            go.transform.localScale = new Vector3(size.x / tex.width, size.y / tex.height, 1f);
        }
    }
}
