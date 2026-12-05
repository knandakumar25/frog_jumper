#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AxiomForce.Parity;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Records Phase 9 <c>p9_hud</c> combat HUD, victory scorecard, and dialogue bubble parity.</summary>
    public sealed class Phase9HudParityTests
    {
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator HudFixtureRecordsEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p9_hud.json"));
            string output = Path.Combine(repo, "parity", "runs", "p9", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                ParityRunResult result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Unity twin of <c>parity/godot/tests/p9_hud.gd</c>.</summary>
    internal sealed class Phase9HudParityScene : IParityScene, IParityPostTrace
    {
        private readonly List<ParityEvent> _events = new();
        private readonly Transform _canvas;
        private GameObject? _view;

        public GameObject Root { get; }
        public Camera Camera { get; }

        public Phase9HudParityScene()
        {
            Root = new GameObject("Phase9Hud");
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(Root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
            Camera = camGo.AddComponent<Camera>();

            var canvasGo = new GameObject("CaptureCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(Root.transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera;
            var pixels = GodotViewport.PixelSize!.Value;
            Vector2 view = (Vector2)pixels / FrontEndHost.ViewScale(pixels.x, pixels.y);
            var rect = (RectTransform)canvas.transform;
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = view;
            rect.localScale = Vector3.one / 100f;
            rect.localPosition = new Vector3(-view.x / 200f, view.y / 200f, 0f);
            _canvas = canvas.transform;
        }

        public void Tick(int tick)
        {
            switch (tick)
            {
                case 1:
                    var hud = Mount("Phase9/cyber_combat_hud");
                    AddCanvasLayerTrace(hud, "CyberCombatHud", 1);
                    break;
                case 2:
                    Mark("cyber_combat_hud", true);
                    break;
                case 5:
                    var card = Mount("Phase9/cyber_victory_scorecard");
                    card.GetComponent<CyberVictoryScorecard>().ShowScorecard(140, 3, "KAITO KUROGANE // CYBER SHOGUN");
                    AddCanvasLayerTrace(card, "CyberVictoryScorecard", 50);
                    break;
                case 6:
                    var rank = _view!.transform.Find("RootPanel/MainVBox/RankPanel/RankLabel")?.GetComponent<TMP_Text>();
                    Mark("cyber_victory_scorecard", rank?.text ?? "");
                    break;
                case 9:
                    var bubbleGo = Mount("Phase9/CyberDialogueBubble");
                    var bubble = bubbleGo.GetComponent<CyberDialogueBubble>();
                    bubble.SetDialogueLine("LINK ESTABLISHED", "AXIOM-7");
                    bubble.CompleteTyping();
                    break;
                case 10:
                    Mark("CyberDialogueBubble", true);
                    break;
            }
        }

        private GameObject Mount(string resourcePath)
        {
            if (_view != null) Object.DestroyImmediate(_view);
            var prefab = Resources.Load<GameObject>(resourcePath);
            _view = Object.Instantiate(prefab!, _canvas, false);
            return _view;
        }

        private static void AddCanvasLayerTrace(GameObject go, string parityPath, int layer)
        {
            var node = go.AddComponent<ParityNode2D>();
            node.TypeName = "CanvasLayer";
            node.ParityPath = parityPath;
            node.Extra = s => s.Extra["layer"] = layer;
        }

        private void Mark(string screen, object value)
        {
            var marker = new ParityEvent { Type = "query" };
            marker.Fields["screen"] = screen;
            marker.Fields["value"] = value;
            _events.Add(marker);
        }

        public void Input(string action, bool pressed, float strength) { }
        public void AfterTrace(int tick) { }
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var snapshot = _events.ToArray();
            _events.Clear();
            return snapshot;
        }
    }
}
