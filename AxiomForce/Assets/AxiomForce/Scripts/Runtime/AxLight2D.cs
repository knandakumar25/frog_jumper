using System.Collections.Generic;
using AxiomForce.Compat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary><c>Light2D.BlendMode</c>.</summary>
    public enum AxLightBlend { Add, Sub, Mix }

    /// <summary>An 8-bit RGBA light texture (row 0 at the top, as the original stores images); one instance can be shared by many lights.</summary>
    public sealed class AxLightTexture
    {
        /// <summary>Four bytes per texel, row 0 at the top.</summary>
        public readonly byte[] Rgba;
        /// <summary>Width in texels.</summary>
        public readonly int Width;
        /// <summary>Height in texels.</summary>
        public readonly int Height;

        /// <summary>Wraps existing image data.</summary>
        public AxLightTexture(byte[] rgba, int width, int height) { Rgba = rgba; Width = width; Height = height; }

        /// <summary>The image the original makes for a <c>GradientTexture2D</c> (see <see cref="AxGradient2D"/>).</summary>
        public static AxLightTexture FromGradient(AxGradient2D g, int width, int height, AxGradientFill fill, Vector2 from, Vector2 to)
            => new AxLightTexture(g.RenderRgba8(width, height, fill, from.x, from.y, to.x, to.y), width, height);
    }

    /// <summary>
    /// The Unity twin of a <c>PointLight2D</c>: a textured light that brightens (or darkens, or mixes into) every canvas
    /// item it overlaps, using the maths of the original's canvas shader.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 8. The light itself draws nothing. Each frame, before any camera renders, <see cref="UploadGlobals"/>
    /// publishes the live lights (up to 16) as shader globals, and <c>AxCanvasLit.shader</c> applies them per pixel of
    /// every <see cref="AxCanvasItem"/>; see that shader for the formula. The light texture is centred on the node's
    /// origin plus <see cref="Offset"/> and is <c>texture size x</c> <see cref="TextureScale"/> game pixels across, and
    /// follows the node's rotation and scale. A light is live while its GameObject is active (<c>enabled</c> and
    /// <c>is_visible_in_tree</c>) and <see cref="Enabled"/>. Not supported: shadows and occluders, light masks and z ranges
    /// (every light lights every canvas item), normal maps and <c>height</c>, directional lights, and light textures of
    /// different sizes in one scene (a light whose texture size differs from the first light's is skipped with a warning).
    /// </remarks>
    public sealed class AxLight2D : MonoBehaviour
    {
        /// <summary>The most lights the shader reads (the original allows 15 per item).</summary>
        public const int MaxLights = 16;

        private static readonly List<AxLight2D> Live = new List<AxLight2D>();
        private static bool _hooked;
        private static Texture2DArray? _array;
        private static readonly List<AxLightTexture> ArrayLayers = new List<AxLightTexture>();

        private static readonly int CountId = Shader.PropertyToID("_AxLightCount");
        private static readonly int UId = Shader.PropertyToID("_AxLightU");
        private static readonly int VId = Shader.PropertyToID("_AxLightV");
        private static readonly int ColorId = Shader.PropertyToID("_AxLightColor");
        private static readonly int ModeId = Shader.PropertyToID("_AxLightMode");
        private static readonly int TexId = Shader.PropertyToID("_AxLightTex");

        private static readonly Vector4[] UArr = new Vector4[MaxLights];
        private static readonly Vector4[] VArr = new Vector4[MaxLights];
        private static readonly Vector4[] ColorArr = new Vector4[MaxLights];
        private static readonly float[] ModeArr = new float[MaxLights];

        /// <summary><c>color</c> (alpha multiplies the energy, as in the original).</summary>
        public Color LightColor = Color.white;

        /// <summary><c>energy</c>.</summary>
        public float Energy = 1f;

        /// <summary><c>texture_scale</c> (a zero value is replaced by a tiny one, as the original does).</summary>
        public float TextureScale = 1f;

        /// <summary><c>offset</c>: shifts the texture, in game pixels.</summary>
        public Vector2 Offset;

        /// <summary><c>blend_mode</c>.</summary>
        public AxLightBlend BlendMode = AxLightBlend.Add;

        /// <summary><c>enabled</c>.</summary>
        public bool Enabled = true;

        /// <summary><c>texture</c>.</summary>
        public AxLightTexture? Texture;

        private void OnEnable()
        {
            Live.Add(this);
            if (_hooked) return;
            _hooked = true;
            Camera.onPreCull += _ => UploadGlobals();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += (_, __) => UploadGlobals();
        }

        private void OnDisable() => Live.Remove(this);

        /// <summary>
        /// The two matrix rows that turn a world position (Unity units) into this light's texture coordinates (0 to 1, v from
        /// the top): <c>uv = (pixelLocal - offset) / (textureSize x scale) + 0.5</c>, where <c>pixelLocal</c> is the position
        /// in the node's own the original-pixel space. Each row is (x coefficient, y coefficient, constant).
        /// </summary>
        public static void TextureMatrix(Matrix4x4 worldToLocal, Vector2 offset, Vector2 textureSize, float scale, out Vector3 rowU, out Vector3 rowV)
        {
            float ppu = PixelSpace.PixelsPerUnit;
            if (scale == 0f) scale = 1e-5f;
            float sx = textureSize.x * scale, sy = textureSize.y * scale;
            // local unity position l = worldToLocal * w ; pixel local = (ppu * l.x, -ppu * l.y)
            rowU = new Vector3(ppu * worldToLocal.m00 / sx, ppu * worldToLocal.m01 / sx, (ppu * worldToLocal.m03 - offset.x) / sx + 0.5f);
            rowV = new Vector3(-ppu * worldToLocal.m10 / sy, -ppu * worldToLocal.m11 / sy, (-ppu * worldToLocal.m13 - offset.y) / sy + 0.5f);
        }

        /// <summary>Publishes every live light to the shader globals (and rebuilds the texture array when the set of textures changed).</summary>
        public static void UploadGlobals()
        {
            int n = 0;
            int w = 0, h = 0;
            var layers = new List<AxLightTexture>();
            foreach (AxLight2D l in Live)
            {
                if (n >= MaxLights) break;
                if (l == null || !l.Enabled || l.Texture == null || !l.gameObject.activeInHierarchy) continue;
                if (w == 0) { w = l.Texture.Width; h = l.Texture.Height; }
                else if (l.Texture.Width != w || l.Texture.Height != h)
                {
                    Debug.LogWarning("AxLight2D: light textures of different sizes are not supported; skipping " + l.name);
                    continue;
                }
                int layer = layers.IndexOf(l.Texture);
                if (layer < 0) { layers.Add(l.Texture); layer = layers.Count - 1; }

                TextureMatrix(l.transform.worldToLocalMatrix, l.Offset, new Vector2(w, h), l.TextureScale, out Vector3 ru, out Vector3 rv);
                UArr[n] = new Vector4(ru.x, ru.y, ru.z, layer);
                VArr[n] = new Vector4(rv.x, rv.y, rv.z, 0f);
                // The original puts energy into the colour's alpha: rgb = colour, a = colour alpha x energy.
                ColorArr[n] = new Vector4(l.LightColor.r, l.LightColor.g, l.LightColor.b, l.LightColor.a * l.Energy);
                ModeArr[n] = (float)l.BlendMode;
                n++;
            }
            if (n > 0) EnsureArray(layers, w, h);

            Shader.SetGlobalFloat(CountId, n);
            if (n == 0) return;
            Shader.SetGlobalVectorArray(UId, UArr);
            Shader.SetGlobalVectorArray(VId, VArr);
            Shader.SetGlobalVectorArray(ColorId, ColorArr);
            Shader.SetGlobalFloatArray(ModeId, ModeArr);
            Shader.SetGlobalTexture(TexId, _array);
        }

        /// <summary>Builds the shared texture array when the layers differ from the last upload (cheap compare by instance).</summary>
        private static void EnsureArray(List<AxLightTexture> layers, int w, int h)
        {
            bool same = _array != null && _array.width == w && _array.height == h && _array.depth >= layers.Count && ArrayLayers.Count == layers.Count;
            for (int i = 0; same && i < layers.Count; i++) same = ReferenceEquals(ArrayLayers[i], layers[i]);
            if (same) return;
            if (_array != null) Object.Destroy(_array);
            // Linear data (no sRGB decode), no mipmaps, clamped and bilinear like the original's light texture sampler.
            _array = new Texture2DArray(w, h, layers.Count, TextureFormat.RGBA32, false, true)
            {
                name = "AxLightTextures", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            ArrayLayers.Clear();
            for (int i = 0; i < layers.Count; i++)
            {
                _array.SetPixelData(layers[i].Rgba, 0, i);
                ArrayLayers.Add(layers[i]);
            }
            _array.Apply(false, true);
        }
    }
}
