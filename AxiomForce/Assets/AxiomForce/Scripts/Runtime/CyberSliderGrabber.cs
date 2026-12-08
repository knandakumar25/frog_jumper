using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Shows the volume slider's grabber from the original's <c>MenuSettingsManager.CreateCyberGrabberTexture</c>: a 20 x 28
    /// diamond with a cyan edge, a dark blue face and a short magenta bar in the middle, built from code rather than
    /// an image file, exactly as the reference builds it.
    /// </summary>
    /// <remarks>
    /// The texture is created once, shared by every grabber, and drawn by the <see cref="RawImage"/> on the same
    /// object. It is point-filtered because the original draws it at whole-pixel positions at its own size.
    /// </remarks>
    [RequireComponent(typeof(RawImage))]
    public sealed class CyberSliderGrabber : MonoBehaviour
    {
        /// <summary>Grabber texture size in pixels, also the slider's minimum height.</summary>
        public const int Width = 20, Height = 28;

        private static Texture2D _texture;

        /// <summary>Gives the image the shared grabber texture, creating it on first use.</summary>
        private void Awake() => GetComponent<RawImage>().texture = Texture;

        /// <summary>The shared grabber pixels, in the original's top-down row order flipped to Unity's bottom-up rows.</summary>
        public static Texture2D Texture
        {
            get
            {
                if (_texture != null) return _texture;
                var cyan = new Color(0f, .94f, 1f, 1f);
                var pink = new Color(1f, 0f, .5f, 1f);
                var face = new Color(.04f, .08f, .22f, 1f);
                var pixels = new Color[Width * Height];
                for (int y = 0; y < Height; y++)
                {
                    for (int x = 0; x < Width; x++)
                    {
                        // Integer arithmetic as in the reference: dy / 2 truncates.
                        int dx = Mathf.Abs(x - Width / 2), dy = Mathf.Abs(y - Height / 2);
                        Color pixel = Color.clear;
                        if (dx + dy / 2 <= Width / 2 - 1)
                        {
                            if (dx + dy / 2 == Width / 2 - 1 || x == 0 || x == Width - 1 || y == 0 || y == Height - 1)
                                pixel = cyan;
                            else if (dx <= 1 && dy <= 3) pixel = pink;
                            else pixel = face;
                        }
                        pixels[(Height - 1 - y) * Width + x] = pixel;
                    }
                }
                _texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
                {
                    name = "CyberSliderGrabber", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                _texture.SetPixels(pixels);
                _texture.Apply(false, true);
                return _texture;
            }
        }
    }
}
