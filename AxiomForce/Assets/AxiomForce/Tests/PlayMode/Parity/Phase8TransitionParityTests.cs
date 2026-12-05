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
    /// <summary>Records the same deterministic deployment shots and paused state as the Godot fixture.</summary>
    public sealed class Phase8TransitionParityTests
    {
        /// <summary>Captures the deployment cue boundaries and pause panel at each supported size.</summary>
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TransitionFixturesRecordEveryViewport()
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p8_transitions.json"));
            string output = Path.Combine(repo, "parity", "runs", "p8", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                var result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty);
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Seeks production deployment shots using reference cue times and dispatches the real Skip handler.</summary>
    internal sealed class Phase8TransitionParityScene : IParityScene
    {
        private static readonly float[] Cues = { 0, 1, 9.5f, 12, 22, 26.9f, 29, 34, 39 };
        private readonly Transform _canvas;
        private readonly FrontEndGlow _glow;
        private readonly List<ParityEvent> _events = new();
        private FrontEndScreen _screen;
        private FrontEndDeployment _deployment;
        private Action? _restorePause;
        private int _skips;

        /// <inheritdoc/>
        public GameObject Root { get; }

        /// <inheritdoc/>
        public Camera Camera { get; }

        /// <summary>Instantiates the real cinematic on a camera-rendered canvas with isolated narration.</summary>
        internal Phase8TransitionParityScene()
        {
            Root = new GameObject("Phase8Transitions");
            var camera = new GameObject("Camera");
            camera.transform.SetParent(Root.transform, false);
            camera.transform.localPosition = Vector3.back * 10;
            Camera = camera.AddComponent<Camera>();
            _glow = camera.AddComponent<FrontEndGlow>();
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(Root.transform, false);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera;
            var pixels = GodotViewport.PixelSize!.Value;
            Vector2 viewport = (Vector2)pixels / FrontEndHost.ViewScale(pixels.x, pixels.y);
            var rect = (RectTransform)canvas.transform;
            rect.pivot = Vector2.up;
            rect.sizeDelta = viewport;
            rect.localScale = Vector3.one * .01f;
            rect.localPosition = new Vector3(-viewport.x, viewport.y) / 200;
            _canvas = canvas.transform;
            if (EventSystem.current == null)
            {
                var events = new GameObject("CaptureEventSystem", typeof(EventSystem));
                events.transform.SetParent(Root.transform, false);
            }
            if (InputPromptService.Instance == null) canvas.gameObject.AddComponent<InputPromptService>().Initialize();
            _screen = Mount("deployment_cutscene");
            FrontEndDeployment.Bind(_screen, () => _skips++, playNarration: false);
            _deployment = _screen.GetComponent<FrontEndDeployment>();
            var stage = _screen.GetComponent<FrontEndDeploymentStage>();
            var trace = Root.AddComponent<ParityNode2D>();
            trace.TypeName = "Camera2D";
            trace.ParityPath = "DeploymentCutscene/Frame/Screen/World/Stage/CameraRig";
            trace.Extra = state =>
            {
                // The logical camera remains active inside Godot's SubViewport while the parent is hidden.
                state.Pos = stage.CameraPosition;
                state.Extra["cam"] = true;
                state.Extra["zoom"] = Vector2.one * stage.CameraZoom;
                state.Extra["center"] = stage.CameraCenter;
            };
        }

        /// <inheritdoc/>
        public void Tick(int tick)
        {
            if (tick > 0 && tick <= 17 && (tick & 1) == 1)
            {
                float time = Cues[tick / 2];
                _deployment.Seek(time);
                var text = _screen.Node("UI/SubtitlePanel/Subtitle").GetComponent<TMP_Text>().text;
                var shot = _screen.Node("UI/ShotLabel").GetComponent<TMP_Text>().text;
                Add("deployment", shot, text);
            }
            if (tick == 19)
            {
                var button = _screen.Node("UI/Skip").GetComponent<Button>();
                button.onClick.Invoke();
                button.onClick.Invoke();
                Assert.That(_skips, Is.EqualTo(1));
                _screen.gameObject.SetActive(false);
                _screen = Mount("pause_menu");
                _restorePause = FrontEndPause.Bind(_screen);
                Add("pause", "paused", "");
                AddPauseState();
            }
            if (tick == 21)
            {
                _restorePause?.Invoke();
                _restorePause = null;
                _screen.gameObject.SetActive(false);
                _glow.enabled = false;
                Add("pause", "resumed", "");
                AddPauseState();
            }
            // Godot redraws every changed control each tick; run the style refresh Unity would do next frame.
            foreach (var style in Root.GetComponentsInChildren<GodotControlStyle>())
                style.RefreshState();
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Mounts a converted production screen independently of the boot scene.</summary>
        private FrontEndScreen Mount(string route)
        {
            _glow.enabled = FrontEndGlow.UsesEnvironment(route);
            var prefab = Resources.Load<GameObject>("FrontEnd/" + route);
            Assert.That(prefab, Is.Not.Null, route);
            return Object.Instantiate(prefab, _canvas, false).AddComponent<FrontEndScreen>();
        }

        /// <summary>Writes state markers with the same fields as the Godot fixture.</summary>
        private void Add(string screen, string state, string subtitle)
        {
            var marker = new ParityEvent { Type = "query" };
            marker.Fields["screen"] = screen;
            marker.Fields["state"] = state;
            marker.Fields["subtitle"] = subtitle;
            _events.Add(marker);
        }

        /// <summary>Records observed simulation pause state after the runtime pause action.</summary>
        private void AddPauseState()
        {
            var marker = new ParityEvent { Type = "pause" };
            marker.Fields["paused"] = Time.timeScale == 0;
            _events.Add(marker);
        }

        /// <inheritdoc/>
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc/>
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var events = _events.ToArray();
            _events.Clear();
            return events;
        }
    }
}
