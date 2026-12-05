using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// The Phase 7 prompt banner placed over a Phase 8 capture canvas the way Godot draws its autoload CanvasLayer:
    /// above the screen and outside the WorldEnvironment glow.
    /// </summary>
    /// <remarks>
    /// <para>Production shows the banner as a screen overlay, which Unity draws after the camera's
    /// <see cref="FrontEndGlow"/> post effect. An off-screen capture has only world-space canvases under one camera,
    /// so <see cref="ParityRunner"/> renders the screen first with the banner hidden, then calls
    /// <see cref="RenderOverlay"/>.</para>
    /// <para>URP clears a camera's target before drawing, so a second camera cannot simply draw on top. Instead the
    /// overlay camera draws a copy of the finished base image as an opaque, point-sampled backdrop and then the banner,
    /// so the banner blends over the base on the GPU exactly as it would over the screen.</para>
    /// <para>The banner keeps its own visibility on its panel object, so toggling <see cref="Canvas.enabled"/> here
    /// never changes what the banner decides to show.</para>
    /// </remarks>
    internal sealed class Phase8CaptureOverlay
    {
        private readonly Canvas _base;
        private readonly Canvas _banner;
        private readonly Camera _camera;
        private readonly RawImage _backdrop;
        private RenderTexture _copy;

        /// <summary>The banner view, for tests that read its text.</summary>
        public PromptBanner Banner { get; }

        private Phase8CaptureOverlay(Canvas baseCanvas, PromptBanner banner, Camera camera, RawImage backdrop)
        {
            _base = baseCanvas;
            Banner = banner;
            _banner = banner.GetComponent<Canvas>();
            _camera = camera;
            _backdrop = backdrop;
        }

        /// <summary>
        /// Creates the shipping banner under <paramref name="root"/>, matched to <paramref name="baseCanvas"/>'s
        /// world-space rectangle, with an overlay camera at <paramref name="baseCamera"/>'s position.
        /// </summary>
        /// <param name="root">The capture scene root that owns and later destroys everything created here.</param>
        /// <param name="baseCamera">The capture camera (with the glow) the overlay camera copies.</param>
        /// <param name="baseCanvas">The world-space capture canvas holding the screen.</param>
        /// <param name="global">Supplies the banner's scene-controlled visibility.</param>
        /// <param name="prompts">Supplies the banner's context, device and bindings.</param>
        public static Phase8CaptureOverlay Create(Transform root, Camera baseCamera, Canvas baseCanvas,
            Global global, InputPromptService prompts)
        {
            var cameraNode = new GameObject("OverlayCamera");
            cameraNode.transform.SetParent(root, false);
            cameraNode.transform.localPosition = baseCamera.transform.localPosition;
            var camera = cameraNode.AddComponent<Camera>();
            camera.enabled = false;   // rendered by hand in RenderOverlay
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;   // fully covered by the backdrop

            var banner = PromptBanner.Create(global, prompts, root);
            var bannerCanvas = banner.GetComponent<Canvas>();
            bannerCanvas.renderMode = RenderMode.WorldSpace;
            bannerCanvas.worldCamera = camera;
            var source = (RectTransform)baseCanvas.transform;
            var rect = (RectTransform)bannerCanvas.transform;
            rect.pivot = source.pivot;
            rect.sizeDelta = source.sizeDelta;
            rect.localScale = source.localScale;
            rect.localPosition = source.localPosition;
            var pixels = GodotViewport.PixelSize.Value;
            banner.SetMetrics(new TouchScreenMetrics(pixels, new Rect(Vector2.zero, pixels),
                Screen.dpi, ScreenOrientation.LandscapeLeft));

            // The base image fills the banner canvas behind everything else on it.
            var backdropNode = new GameObject("CaptureBaseImage", typeof(RectTransform), typeof(RawImage));
            backdropNode.transform.SetParent(rect, false);
            backdropNode.transform.SetAsFirstSibling();
            var backdropRect = (RectTransform)backdropNode.transform;
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.offsetMin = backdropRect.offsetMax = Vector2.zero;
            var backdrop = backdropNode.GetComponent<RawImage>();
            backdrop.raycastTarget = false;
            // The runner renders with a vertically mirrored projection, so the copy is stored mirrored; drawing it
            // again through that projection needs the opposite flip to land each pixel where it came from.
            backdrop.uvRect = new Rect(0f, 1f, 1f, -1f);
            backdrop.enabled = false;
            var overlay = new Phase8CaptureOverlay(baseCanvas, banner, camera, backdrop);
            cameraNode.AddComponent<ReleaseOnDestroy>().Overlay = overlay;
            return overlay;
        }

        /// <inheritdoc cref="IParityOverlay.HideOverlay"/>
        public void HideOverlay()
        {
            _base.enabled = true;
            _banner.enabled = false;
        }

        /// <inheritdoc cref="IParityOverlay.RenderOverlay"/>
        public void RenderOverlay(Camera baseCamera, RenderTexture target)
        {
            if (_copy == null || _copy.width != target.width || _copy.height != target.height)
            {
                Release();
                _copy = new RenderTexture(target.descriptor) { filterMode = FilterMode.Point, name = "CaptureBaseCopy" };
            }
            Graphics.CopyTexture(target, _copy);
            _backdrop.texture = _copy;
            _backdrop.enabled = true;
            _base.enabled = false;
            _banner.enabled = true;
            Canvas.ForceUpdateCanvases();
            _camera.orthographicSize = baseCamera.orthographicSize;
            _camera.targetTexture = target;
            _camera.ResetProjectionMatrix();
            _camera.projectionMatrix = baseCamera.projectionMatrix;
            _camera.Render();
            _camera.targetTexture = null;
            _backdrop.enabled = false;
        }

        /// <inheritdoc cref="IParityOverlay.ShowAll"/>
        public void ShowAll()
        {
            _base.enabled = true;
            _banner.enabled = true;
            _backdrop.enabled = false;
        }

        /// <summary>Frees the base copy; call when the capture scene is torn down.</summary>
        public void Release()
        {
            if (_copy == null) return;
            _backdrop.texture = null;
            _copy.Release();
            Object.DestroyImmediate(_copy);
            _copy = null;
        }

        /// <summary>Frees the base copy when the capture scene root (and with it the overlay camera) is destroyed.</summary>
        private sealed class ReleaseOnDestroy : MonoBehaviour
        {
            internal Phase8CaptureOverlay Overlay;

            private void OnDestroy() => Overlay?.Release();
        }
    }
}
