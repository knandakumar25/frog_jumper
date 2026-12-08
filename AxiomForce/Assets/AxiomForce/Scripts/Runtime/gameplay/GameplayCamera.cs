#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// The world camera of a running mission. It renders the level into a window-sized texture, runs the original's
    /// <c>cyber_glow.frames</c> glow, tonemap and colour adjustment over it (<see cref="FrontEndGlow"/>, the same shader the
    /// menus use) and shows the result behind the HUD canvases.
    /// </summary>
    /// <remarks>
    /// Why it exists: a level scene holds only the mission object and nothing creates a Unity camera, and nothing links
    /// one to <see cref="AxViewport"/>, so the original-style <see cref="AxCamera2D"/> had no camera to drive.
    /// The original levels each add a <c>WorldEnvironment</c> with the shared glow; this is its counterpart.
    /// <para>
    /// Created only when no Unity camera is linked to the viewport already (tests and the parity runner link their own).
    /// Skipped without a graphics device. The HUD (screen-space overlay canvases) is drawn after this output, so it is
    /// not glowed; the original glows the whole viewport, HUD included. That difference is known and listed in the Phase 15 report.
    /// </para>
    /// </remarks>
    public sealed class GameplayCamera : MonoBehaviour
    {
        private Camera _camera = null!;
        private RenderTexture? _texture;
        private RawImage _output = null!;
        private bool _glow;
        /// <summary>Whether the camera being created applies the glow (set by <see cref="EnsureFor"/>; the original's open world has no WorldEnvironment).</summary>
        private static bool _nextGlow = true;

        /// <summary>Adds the camera under <paramref name="parent"/> when the viewport has none; returns it, or null when skipped.</summary>
        public static GameplayCamera? EnsureFor(Transform parent, bool glow = true)
        {
            _nextGlow = glow;
            if (AxViewport.UnityCamera != null) return null;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            var go = new GameObject("GameplayCamera");
            go.transform.SetParent(parent, false);
            return go.AddComponent<GameplayCamera>();
        }

        private void Awake()
        {
            transform.position = new Vector3(0f, 0f, -10f);
            _camera = gameObject.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            // Keep this camera first in draw order; UI cameras (menus) use higher depths.
            _camera.depth = -100f;
            if (_nextGlow) _glow = gameObject.AddComponent<FrontEndGlow>().Available;

            var canvasGo = new GameObject("GameplayOutput", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Below every HUD and menu canvas (their orders are 0 and up), so they draw over the world.
            canvas.sortingOrder = -1000;
            var imageGo = new GameObject("World", typeof(RectTransform), typeof(RawImage));
            imageGo.transform.SetParent(canvasGo.transform, false);
            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _output = imageGo.GetComponent<RawImage>();
            _output.raycastTarget = false;

            AxViewport.UnityCamera = _camera;
            ResizeTexture();
        }

        private void Update()
        {
            ResizeTexture();
            AxViewport.RefreshVisibleSize();
        }

        /// <summary>Keeps the render texture at the window's pixel size (the glow and the viewport rules both use it).</summary>
        private void ResizeTexture()
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            if (_texture != null && _texture.width == w && _texture.height == h) return;
            var previous = _texture;
            _texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
            {
                name = "GameplayWorld",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _camera.targetTexture = _texture;
            _output.texture = _texture;
            if (previous != null) Destroy(previous);
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(AxViewport.UnityCamera, _camera)) AxViewport.UnityCamera = null;
            if (_texture != null) Destroy(_texture);
            _ = _glow;
        }
    }
}
