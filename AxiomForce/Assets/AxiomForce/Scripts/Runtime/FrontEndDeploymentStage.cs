#nullable enable
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Projects the deployment scene's authored 1920 by 1080 stage into the letterboxed canvas.</summary>
    internal sealed class FrontEndDeploymentStage : MonoBehaviour
    {
        private const string Art = "app://assets/cutscenes/deployment/live/";
        private static readonly Vector2 View = new(1920, 1080);
        private RectTransform _stage = null!;
        private RectTransform _roof = null!;
        private CanvasGroup _transmission = null!;
        private RawImage _far = null!;
        private RawImage _mid = null!;
        private RawImage _lights = null!;
        private RawImage _hero = null!;
        private RawImage _ghost = null!;
        private RawImage _portrait = null!;
        private readonly RawImage[] _drones = new RawImage[6];
        private FrontEndDeploymentEffects _effects = null!;
        private Material? _scan;

        /// <summary>The authored camera rig's pivot in game pixels at the current sample.</summary>
        internal Vector2 CameraPosition { get; private set; }
        /// <summary>The actual view center, including the offset applied after zoom.</summary>
        internal Vector2 CameraCenter => new(-_stage.anchoredPosition.x / CameraZoom, _stage.anchoredPosition.y / CameraZoom);
        /// <summary>Uniform stage magnification at the current sample.</summary>
        internal float CameraZoom => _stage.localScale.x;

        /// <summary>Loads the shipped sprite layers and constructs the camera's clipped stage.</summary>
        internal bool Build(FrontEndScreen screen)
        {
            var far = AssetPaths.Load<Texture2D>(Art + "city_base.png");
            var mid = AssetPaths.Load<Texture2D>(Art + "city_structure.png");
            var lights = AssetPaths.Load<Texture2D>(Art + "city_lights.png");
            var roof = AssetPaths.Load<Texture2D>(Art + "roof_structure.png");
            var roofLights = AssetPaths.Load<Texture2D>(Art + "roof_lights.png");
            var hero = AssetPaths.Load<Texture2D>(Art + "shogun.png");
            var drone = AssetPaths.Load<Texture2D>(Art + "drone_structure.png");
            var droneLights = AssetPaths.Load<Texture2D>(Art + "drone_lights.png");
            var portrait = AssetPaths.Load<Texture2D>("app://assets/characters/rendered/axiom7_portrait.png");
            if (far == null || mid == null || lights == null || roof == null || roofLights == null ||
                hero == null || drone == null || droneLights == null || portrait == null)
                return false;

            var frame = screen.Node("Frame");
            if (frame == null) return false;
            var mask = Rect("StageViewport", frame);
            mask.anchorMin = mask.anchorMax = mask.pivot = new Vector2(.5f, .5f);
            mask.anchoredPosition = Vector2.zero;
            mask.sizeDelta = View;
            mask.gameObject.AddComponent<RectMask2D>();
            _stage = Rect("Stage", mask);
            _stage.anchorMin = _stage.anchorMax = new Vector2(.5f, .5f);
            _stage.sizeDelta = View;
            _far = Layer("FarCity", _stage, far, false, 1.4f);
            _mid = Layer("MidCity", _stage, mid, false, 1.4f);
            _lights = Layer("CityLights", _stage, lights, false, 1.4f);
            _roof = Rect("Roof", _stage);
            Layer("Structure", _roof, roof, false);
            Layer("Lights", _roof, roofLights, false);
            _ghost = Layer("Afterimage", _stage, hero, true);
            _ghost.color = new Color(.25f, .85f, 1, .22f);
            _hero = Layer("Shogun", _stage, hero, true);
            for (int i = 0; i < _drones.Length; i++)
            {
                var texture = i % 2 == 0 ? drone : droneLights;
                var image = Layer(i % 2 == 0 ? "Drone" : "DroneLights", _stage, texture, false);
                image.uvRect = new Rect(840f / texture.width, 1 - 500f / texture.height, 240f / texture.width, 60f / texture.height);
                image.rectTransform.sizeDelta = new Vector2(140, 40);
                _drones[i] = image;
            }
            var effects = Rect("Effects", _stage);
            effects.sizeDelta = View;
            _effects = effects.gameObject.AddComponent<FrontEndDeploymentEffects>();
            _effects.raycastTarget = false;
            var transmission = Rect("Transmission", _stage);
            _transmission = transmission.gameObject.AddComponent<CanvasGroup>();
            _transmission.blocksRaycasts = false;
            _portrait = Layer("AXIOM7", transmission, portrait, true);
            Place(_portrait.rectTransform, new Vector2(1270, 465));
            var shader = Resources.Load<Shader>("Shaders/DeploymentScan");
            if (shader != null) _portrait.material = _scan = new Material(shader);
            Label(transmission, "Title", "AXIOM-7", new Rect(320, 315, 630, 65), 50, new Color(.3f, .85f, .95f));
            Label(transmission, "Status", "SECURE CHANNEL ESTABLISHED\n\nENCRYPTED UPLINK  /  07\nMISSION BRIEFING INCOMING",
                new Rect(320, 410, 580, 170), 25, new Color(.5f, .72f, .8f));
            return true;
        }

        /// <summary>Positions every art layer from a shared time without accumulating animation state.</summary>
        internal void Sample(float t)
        {
            float reveal = Mathf.Clamp01((t - 10) * .1f);
            float action = Mathf.Clamp(t - 20, 0, 12);
            bool onRoof = t >= 10 && t < 32;
            _hero.gameObject.SetActive(onRoof);
            _roof.gameObject.SetActive(t >= 10);
            _transmission.gameObject.SetActive(t >= 32);
            _ghost.gameObject.SetActive(t >= 28.1f && t < 29.15f);
            var camera = new Vector2(960 + Mathf.Sin(t * .09f) * 65, 540);
            var hero = new Vector2(530, 765);
            var heroScale = Vector2.one;
            float zoom = 1;
            float offsetY = 0;
            int row = 0;
            int frame = (int)(t * 5) % 8;
            if (t >= 10 && t < 20)
            {
                zoom = Mathf.Lerp(1.05f, 1.48f, Mathf.SmoothStep(0, 1, reveal));
                camera = new Vector2(Mathf.Lerp(870, 710, reveal), Mathf.Lerp(520, 500, reveal));
                if (t > 17) { row = 4; frame = Mathf.Min((int)((t - 17) * 2.6f), 7); }
            }
            else if (onRoof)
            {
                zoom = 1.08f;
                camera = new Vector2(960 + Mathf.Clamp(action - 4, 0, 6) * 13, 515);
                row = 1;
                frame = (int)(action * 12) % 8;
                if (action < 1)
                {
                    float lean = Mathf.Sin(action * Mathf.PI);
                    heroScale = new Vector2(1 + lean * .05f, 1 - lean * .09f);
                    hero.x = Mathf.Lerp(530, 570, action);
                }
                else if (action < 4) hero.x = Mathf.Lerp(570, 690, (action - 1) / 3);
                else if (action < 6.8f)
                {
                    row = 2;
                    float jump = (action - 4) / 2.8f;
                    hero = new Vector2(Mathf.Lerp(690, 1120, jump), 765 - Mathf.Sin(jump * Mathf.PI) * 225);
                }
                else if (action < 7.6f)
                {
                    row = 0;
                    hero.x = 1120;
                    float weight = Mathf.Sin((action - 6.8f) / .8f * Mathf.PI);
                    heroScale = new Vector2(1 + weight * .12f, 1 - weight * .16f);
                    offsetY = weight * 5;
                }
                else if (action < 9.2f)
                {
                    row = 3;
                    hero.x = Mathf.Lerp(1120, 1520, FrontEndDeployment.Ease(7.6f, 9.2f, action));
                }
                else { row = 0; hero.x = 1520; }
            }
            CameraPosition = camera;
            _stage.localScale = new Vector3(zoom, zoom, 1);
            _stage.anchoredPosition = new Vector2(-camera.x * zoom, camera.y * zoom + offsetY);
            AtlasFrame(_hero, hero, heroScale, row, frame);
            AtlasFrame(_ghost, hero - Vector2.right * 100, Vector2.one, row, frame);
            Place(_far.rectTransform, new Vector2(-300 - t * 3 % 80, -150));
            Place(_mid.rectTransform, new Vector2(-300 - t * 7 % 100, -150));
            _lights.rectTransform.anchoredPosition = _mid.rectTransform.anchoredPosition;
            for (int i = 0; i < _drones.Length; i++)
                Place(_drones[i].rectTransform, FrontEndDeploymentEffects.DronePosition(t, i / 2) - new Vector2(70, 20));
            _transmission.alpha = FrontEndDeployment.Ease(32, 33, t);
            _portrait.rectTransform.localScale = Vector3.one * (.62f + Mathf.Sin(t * 1.8f) * .006f);
            if (_scan != null) _scan.SetFloat("_Seconds", t);
            _effects.Sample(t, hero);
        }

        /// <summary>Places an atlas frame with the scene's foot-relative drawing offset.</summary>
        private static void AtlasFrame(RawImage image, Vector2 point, Vector2 scale, int row, int column)
        {
            image.uvRect = new Rect(column / 8f, (4 - row) / 5f, 1 / 8f, 1 / 5f);
            image.rectTransform.sizeDelta = new Vector2(image.texture.width / 8f, image.texture.height / 5f);
            Place(image.rectTransform, point - Vector2.up * (192 * scale.y));
            image.rectTransform.localScale = scale;
        }

        /// <summary>Creates a noninteractive sprite layer in stage pixel coordinates.</summary>
        private static RawImage Layer(string name, Transform parent, Texture2D texture, bool centered, float scale = 1)
        {
            var rect = Rect(name, parent);
            if (centered) rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(texture.width, texture.height);
            rect.localScale = Vector3.one * scale;
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Creates one transmission system readout.</summary>
        private static void Label(Transform parent, string name, string text, Rect bounds, float size, Color tint)
        {
            var rect = Rect(name, parent);
            rect.sizeDelta = bounds.size;
            Place(rect, bounds.position);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (AssetPaths.LoadTmpFont("app://assets/fonts/NotoSans-Regular.ttf") is { } font)
                label.font = font;
            label.fontSize = size;
            label.text = text;
            label.color = tint;
            label.raycastTarget = false;
        }

        /// <summary>Creates a transform with the same top-left origin as the original stage.</summary>
        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        /// <summary>Flips the original Y coordinate for the canvas transform.</summary>
        private static void Place(RectTransform rect, Vector2 point) => rect.anchoredPosition = new Vector2(point.x, -point.y);

        /// <summary>Releases the portrait material owned by this stage.</summary>
        private void OnDestroy()
        {
            if (_scan != null) Destroy(_scan);
        }
    }
}
