#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AxiomForce.Parity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Phase 15: records the Godot <c>act_ii_end_screen</c> and <c>act_iii_start_screen</c> jobs on the Unity
    /// screens, into <c>parity/runs/p15/unity</c>, for comparison with the Godot golden recordings.
    /// Records all three Phase 8 to 14 sizes.
    /// </summary>
    public sealed class Phase15ActScreensParityTests
    {
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ActScreensRecordEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string output = Path.Combine(repo, "parity", "runs", "p15", "unity");
            foreach (string id in new[] { "act_ii_end_screen", "act_iii_start_screen" })
            {
                var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", id + ".json"));
                foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
                {
                    ParityRunResult result = ParityRunner.Run(job, width, height, output);
                    Assert.That(result.Errors, Is.Empty, $"{id} {width}x{height}");
                    Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")), $"{id} {width}x{height}");
                    yield return null;
                }
            }
        }
    }

    /// <summary>
    /// Unity twin of the Godot one-scene jobs for the Act II end screen and the Act III start screen. The Godot
    /// recording instantiates the scene and lets it sit; the twin builds the production component once and keeps
    /// it on a camera-rendered canvas (the screens themselves use a screen-space overlay, which a render texture
    /// cannot capture). The root reports as a <c>CanvasLayer</c> at path "." with the screen's layer number.
    /// </summary>
    internal sealed class Phase15ActScreensParityScene : IParityScene
    {
        private readonly List<ParityEvent> _events = new();
        private readonly Canvas _canvas;
        private readonly Camera _camera;

        public GameObject Root { get; }
        public Camera Camera => _camera;

        /// <param name="actThree">True for the Act III start screen (layer 36), false for the Act II end screen (layer 35).</param>
        internal Phase15ActScreensParityScene(bool actThree)
        {
            Root = new GameObject(actThree ? "ActIIIStartScreen" : "ActIIEndScreen");

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(Root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
            _camera = camGo.AddComponent<Camera>();
            _camera.orthographic = true;
            // Godot clears to its default clear colour (0.3 grey); the 96%-opaque screen background lets 4% of it show.
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.3f, 0.3f, 0.3f, 1f);

            var screenGo = new GameObject("Screen");
            screenGo.transform.SetParent(Root.transform, false);
            var node = screenGo.AddComponent<ParityNode2D>();
            node.TypeName = "CanvasLayer";
            node.ParityPath = ".";
            int layer = actThree ? 36 : 35;
            node.Extra = n => n.Extra["layer"] = layer;
            if (actThree)
            {
                var screen = screenGo.AddComponent<ActIIIStartScreen>();
                screen.AutoNavigate = false;
                screen.EnsureBuilt();
            }
            else
            {
                var screen = screenGo.AddComponent<ActIIEndScreen>();
                screen.AutoNavigate = false;
                screen.EnsureBuilt();
            }

            // The production canvas is a screen-space overlay; render it through the capture camera instead.
            _canvas = screenGo.GetComponent<Canvas>();
            // World space like the Phase 8 twin: 1 world unit is 100 reference pixels, top-left at the view corner.
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.worldCamera = _camera;
            // Godot stretches a 1920x1080 base with the "expand" aspect, so the logical view is the pixel size divided by
            // the stretch scale (1920x1440 at 1600x1200); the same conversion the Phase 8 twin uses.
            Vector2Int pixels = GodotViewport.PixelSize!.Value;
            Vector2 view = (Vector2)pixels / FrontEndHost.ViewScale(pixels.x, pixels.y);
            var rect = (RectTransform)_canvas.transform;
            rect.pivot = new Vector2(0, 1);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = view;
            rect.localScale = Vector3.one / 100f;
            rect.localPosition = new Vector3(-view.x / 200f, view.y / 200f, 0);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Keeps the uGUI layout current each tick; the screen itself does nothing over time.</summary>
        public void Tick(int tick) => Canvas.ForceUpdateCanvases();

        public void Input(string action, bool pressed, float strength) { }

        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var copy = _events.ToArray();
            _events.Clear();
            return copy;
        }
    }
}
