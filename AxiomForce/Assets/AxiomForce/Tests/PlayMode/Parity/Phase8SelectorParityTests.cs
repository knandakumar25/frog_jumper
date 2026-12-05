#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Captures the same real roster and public-board states as the corresponding Godot job.</summary>
    public sealed class Phase8SelectorParityTests
    {
        /// <summary>Records the nine fixture states at each Phase 8 target size.</summary>
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator SelectorFixturesRecordEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p8_selectors.json"));
            string output = Path.Combine(repo, "parity", "runs", "p8", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                var previousFocus = EventSystem.current?.currentSelectedGameObject;
                ParityRunResult result;
                try { result = ParityRunner.Run(job, width, height, output); }
                finally
                {
                    if (previousFocus != null && EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(previousFocus);
                }
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Mounts production selector prefabs under the capture camera and steps their deterministic fixtures.</summary>
    internal sealed class Phase8SelectorParityScene : IParityScene, IParityPostTrace, IParityOverlay
    {
        private readonly Phase8CaptureOverlay _overlay;

        /// <inheritdoc/>
        public void HideOverlay() => _overlay.HideOverlay();

        /// <inheritdoc/>
        public void RenderOverlay(Camera baseCamera, RenderTexture target) => _overlay.RenderOverlay(baseCamera, target);

        /// <inheritdoc/>
        public void ShowAll() => _overlay.ShowAll();

        private const string Grid = "MainLayout/LeftListPanel/VBox/CharacterGrid/";
        private const string Preview = "MainLayout/RightShowcasePanel/VBox/ShogunArtStudy/ArtPreview";
        private const string Table = "VBoxContainer/ScrollContainer/ScoresTable";
        private const string Populated = "[{\"rank\":1,\"username\":\"Fixture One\",\"score\":43210},{\"rank\":2,\"username\":\"Fixture Two\",\"score\":1200}]";
        private static readonly string[] Operatives = { "CyberShogun", "Oceanus", "SuryaPrime", "MirageBlade", "ApexTitan", "Phoenicia" };
        private static readonly string[] Names = { "CYBER SHOGUN", "OCEANUS", "SURYA PRIME", "MIRAGE BLADE", "APEX TITAN", "AURA PHOENICIA" };

        private readonly Transform _canvas;
        private readonly List<ParityEvent> _events = new();
        private FrontEndScreen? _screen;
        private readonly FrontEndOperativePreview _preview;

        /// <inheritdoc/>
        public GameObject Root { get; }

        /// <inheritdoc/>
        public Camera Camera { get; }

        /// <summary>Builds an offscreen canvas with the player's display stretch policy.</summary>
        internal Phase8SelectorParityScene()
        {
            Root = new GameObject("Phase8Selectors");
            ParityAudioSession.Begin(Root);
            var audio = new GameObject("UISoundManager");
            audio.transform.SetParent(Root.transform, false);
            audio.AddComponent<UISoundManager>().Initialize();
            var cameraNode = new GameObject("Camera");
            cameraNode.transform.SetParent(Root.transform, false);
            cameraNode.transform.localPosition = new Vector3(0, 0, -10);
            Camera = cameraNode.AddComponent<Camera>();
            cameraNode.AddComponent<FrontEndGlow>();

            var canvas = new GameObject("CaptureCanvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(Root.transform, false);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera;
            var pixels = GodotViewport.PixelSize!.Value;
            Vector2 view = (Vector2)pixels / FrontEndHost.ViewScale(pixels.x, pixels.y);
            var rect = (RectTransform)canvas.transform;
            rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = view;
            rect.localScale = Vector3.one / 100f;
            rect.localPosition = new Vector3(-view.x / 200f, view.y / 200f, 0);
            _canvas = canvas.transform;

            // Godot's autoloads draw the prompt banner over every screen. A signed-out session, locale and prompt
            // service drive the shipping banner; none of them reads or writes saves while signed out.
            var sessions = Root.AddComponent<SessionManager>();
            sessions.Initialize();
            var locale = Root.AddComponent<LocaleService>();
            locale.Initialize();
            var global = Root.AddComponent<Global>();
            global.Initialize();
            global.Connect(sessions);
            var prompts = Root.AddComponent<InputPromptService>();
            prompts.Initialize();
            prompts.Connect(global, sessions, locale);
            _overlay = Phase8CaptureOverlay.Create(Root.transform, Camera, canvas, global, prompts);

            if (EventSystem.current == null)
            {
                var input = new GameObject("CaptureEventSystem", typeof(EventSystem));
                input.transform.SetParent(Root.transform, false);
            }
            _screen = Mount("character_selection");
            _screen.gameObject.AddComponent<FrontEndRoster>().Bind(_screen, 1, OperativeRoster.Starter);
            _preview = _screen.Node(Preview).GetComponent<FrontEndOperativePreview>();
            _preview.enabled = false;
            _screen.Node("AnimatedBackdrop").GetComponentInChildren<FrontEndBackdrop>().MotionEnabled = false;
            ParityAudioSession.MixBuildFrame();
        }

        /// <inheritdoc/>
        public void Tick(int tick)
        {
            if (tick is >= 1 and <= 11 && (tick & 1) != 0)
            {
                int index = (tick - 1) / 2;
                var button = _screen!.Node(Grid + Operatives[index]).GetComponent<Button>();
                _screen.Focus(button);
                // The EventSystem's actual select callback updates the dossier.
                Assert.That(_screen.Label("MainLayout/RightShowcasePanel/VBox/SelectedName")!.text, Is.EqualTo(Names[index]));
                Assert.That(_screen.Node(Preview + "/Operative").GetComponent<Image>().sprite, Is.Not.Null);
                AddState("roster", EventSystem.current.currentSelectedGameObject.name);
            }
            else if (tick == 13) Board("populated", Populated, 3);
            else if (tick == 15) Board("empty", "[]", 2);
            else if (tick == 17) Board("unavailable", null, 2);

            // Godot redraws every changed control each tick; run the style refresh Unity would do next frame.
            foreach (var style in Root.GetComponentsInChildren<GodotControlStyle>())
                style.RefreshState();
            Canvas.ForceUpdateCanvases();
            if (tick < 13) _preview.Draw();
        }

        /// <summary>Instantiates a fresh production view under the same capture canvas.</summary>
        private FrontEndScreen Mount(string route)
        {
            if (_screen != null)
            {
                _screen.gameObject.SetActive(false);
                Object.Destroy(_screen.gameObject);
            }
            var prefab = Resources.Load<GameObject>("FrontEnd/" + route);
            Assert.That(prefab, Is.Not.Null, "Run the Phase 8 Control converter before capturing " + route);
            return Object.Instantiate(prefab, _canvas, false).AddComponent<FrontEndScreen>();
        }

        /// <summary>Renders a deterministic response through the production board and checks the expected visible table.</summary>
        private void Board(string state, string? response, int expectedRows)
        {
            _screen = Mount("leaderboard");
            _screen.gameObject.AddComponent<FrontEndLeaderboard>().Bind(_screen, () => response);
            var content = _screen.Node(Table);
            Assert.That(content.childCount, Is.EqualTo(expectedRows), state);
            string expected = state == "populated" ? "1. Fixture One" :
                state == "empty" ? "No scores yet" : "Leaderboard unavailable";
            Assert.That(content.Find("ScoreRow1/Player").GetComponent<TMP_Text>().text, Is.EqualTo(expected));
            AddState("leaderboard", state);
        }

        /// <summary>Records the semantic state independently of font and GPU differences.</summary>
        private void AddState(string screen, string state)
        {
            var evt = new ParityEvent { Type = "query" };
            evt.Fields["screen"] = screen;
            evt.Fields["state"] = state;
            _events.Add(evt);
        }

        /// <inheritdoc/>
        public void Input(string action, bool pressed, float strength) { }

        /// <summary>Advances the actual pooled cues once per captured tick.</summary>
        public void AfterTrace(int tick)
        {
            GodotAudio.IdleStep();
            GodotAudio.MixFrame();
        }

        /// <inheritdoc/>
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var snapshot = _events.ToArray();
            _events.Clear();
            return snapshot;
        }
    }
}
