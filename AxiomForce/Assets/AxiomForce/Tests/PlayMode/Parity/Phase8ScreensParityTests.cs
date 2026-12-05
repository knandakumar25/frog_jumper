#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Records the six remaining front-end presentations in the states the Godot <c>p8_screens</c> job uses.</summary>
    public sealed class Phase8ScreensParityTests
    {
        /// <summary>Captures title, missions, upgrades, falling operative, briefing and loading at each Phase 8 size.</summary>
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ScreenFixturesRecordEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p8_screens.json"));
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

    /// <summary>
    /// Mounts each production prefab with its production controller, then freezes it in the state
    /// <c>parity/godot/tests/p8_screens.gd</c> sets on the same tick.
    /// </summary>
    /// <remarks>
    /// <para>The Godot fixture stops each screen's per-frame processing (<c>set_process(false)</c>) and hides fade
    /// overlays, so the twin stops the matching coroutines and components. Its tick numbers are the Godot
    /// <c>_frame</c> values: a screen mounts on one tick and its state is recorded and captured on the next.</para>
    /// <para>Godot frees the previous screen at once, so its audio players leave the recorder's scan without an
    /// <c>audio_stop</c>. The twin destroys the previous screen immediately for the same reason.</para>
    /// </remarks>
    internal sealed class Phase8ScreensParityScene : IParityScene, IParityPostTrace
    {
        private const string HomeLogo = "CenterContainer/VBoxContainer/TitleLogo";
        private const string LastMission = "MainLayout/SectorGrid/Sector12/VBox/Level12";
        private const string LevelBadge = "MainVBox/TopCard/VBox/LevelRow/LevelBadge";
        private const string LoadingContent = "CenterContainer/MainPanel/VBoxContainer/";
        private const string TitleScene = "res://scenes/main_menu/game_home.tscn";

        private readonly Transform _canvas;
        private readonly FrontEndGlow _glow;
        private readonly List<ParityEvent> _events = new();
        private FrontEndScreen? _screen;

        /// <inheritdoc/>
        public GameObject Root { get; }

        /// <inheritdoc/>
        public Camera Camera { get; }

        /// <summary>Builds the capture camera, canvas and the services the six screens read.</summary>
        internal Phase8ScreensParityScene()
        {
            // Named like the Godot fixture root, so audio paths below it line up.
            Root = new GameObject("Phase8Screens");
            ParityAudioSession.Begin(Root);
            var audio = new GameObject("UISoundManager");
            audio.transform.SetParent(Root.transform, false);
            audio.AddComponent<UISoundManager>().Initialize();
            var cameraNode = new GameObject("Camera");
            cameraNode.transform.SetParent(Root.transform, false);
            cameraNode.transform.localPosition = new Vector3(0, 0, -10);
            Camera = cameraNode.AddComponent<Camera>();
            _glow = cameraNode.AddComponent<FrontEndGlow>();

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

            // Godot reaches these screens signed in: an approved fake browser and an empty in-memory store give a
            // ready account (mission 1 open, upgrade buttons live) with no network or real saves. The store and HTTP
            // client are restored when the root is destroyed.
            var scope = Root.AddComponent<RestoreMenuFixture>();
            scope.Store = SaveStore.Current;
            scope.Http = new HttpClient(new Phase8MenuTests.BrowserFixture());
            SaveStore.Current = new InMemorySaveStore();
            var sessions = Root.AddComponent<SessionManager>();
            sessions.Initialize();
            var auth = Root.AddComponent<AuthManager>();
            auth.Initialize(new AccountAuthentication("http://localhost/api", scope.Http, null, _ => true,
                (_, _) => Task.CompletedTask));
            sessions.Connect(auth);
            // Godot's CharacterProgressionManager autoload, whose starter bank is 250 sparks.
            var progression = Root.AddComponent<CharacterProgressionService>();
            progression.Initialize();
            progression.Connect(sessions);
            var locale = Root.AddComponent<LocaleService>();
            locale.Initialize();
            var global = Root.AddComponent<Global>();
            global.Initialize();
            global.Connect(sessions);
            // Godot: Global.set_control_prompt_visible(false) before every screen.
            global.SetControlPromptVisible(false);
            var prompts = Root.AddComponent<InputPromptService>();
            prompts.Initialize();
            prompts.Connect(global, sessions, locale);

            if (EventSystem.current == null)
            {
                var input = new GameObject("CaptureEventSystem", typeof(EventSystem));
                input.transform.SetParent(Root.transform, false);
            }
            // Every fake response is already complete, so sign-in finishes before the constructor returns.
            var login = auth.StartBrowserLoginAsync();
            Assert.That(login.IsCompleted && sessions.AccountReady, Is.True, "The fixture account did not become ready.");
            ParityAudioSession.MixBuildFrame();
        }

        /// <inheritdoc/>
        public void Tick(int tick)
        {
            switch (tick)
            {
                case 1:
                    _screen = Mount("game_home");
                    FrontEndHome.Bind(_screen);
                    Freeze(_screen);
                    break;
                case 2:
                    Mark("game_home", _screen!.Node(HomeLogo).GetComponent<RawImage>().texture != null);
                    break;
                case 5:
                    _screen = Mount("level_selection");
                    FrontEndSelectors.Bind(_screen, "level_selection");
                    break;
                case 6:
                    Mark("level_selection", !_screen!.Node(LastMission).GetComponent<Button>().interactable);
                    break;
                case 9:
                    // Godot calls OpenForOperative("Cyber Shogun"); the starter is the selected operative here.
                    _screen = Mount("operative_upgrade_screen");
                    FrontEndSelectors.Bind(_screen, "operative_upgrade_screen");
                    break;
                case 10:
                    Mark("operative_upgrade_screen", _screen!.Label(LevelBadge)!.text);
                    break;
                case 13:
                    _screen = Mount("falling_character");
                    FrontEndFallingCharacter.Bind(_screen.transform, start: new Vector2(960, 300));
                    // Godot: pause on idle frame 0 and turn 0.4 rad clockwise (Unity's z turns the other way).
                    var actor = _screen.GetComponentInChildren<FrontEndFallingCharacter>();
                    actor.enabled = false;
                    actor.transform.localRotation = Quaternion.Euler(0, 0, -.4f * Mathf.Rad2Deg);
                    Trace(actor);
                    break;
                case 14:
                    var idle = GodotRes.Load<SpriteFramesData>("res://assets/characters/rendered/cyber_shogun.tres")?.Find("idle");
                    Mark("falling_character", idle != null && idle.frames.Count > 0);
                    break;
                case 17:
                    _screen = Mount("story_intro");
                    FrontEndBriefing.Bind(_screen, () => { });
                    Freeze(_screen);
                    // Godot emits the button's pressed signal, which completes the first typed line.
                    _screen.Node("ContinueButton").GetComponent<Button>().onClick.Invoke();
                    break;
                case 18:
                    Mark("story_intro", _screen!.Node("ContinueButton").gameObject.activeInHierarchy);
                    break;
                case 21:
                    // The title is a front-end route, so the loader never reaches a scene load; it stops before polling.
                    _screen = Mount("loading_screen");
                    FrontEndLoading.Bind(_screen, TitleScene);
                    // Freezing stops the spinner's turn too: it only animates in Update, which the capture never runs.
                    Freeze(_screen);
                    break;
                case 22:
                    Mark("loading_screen", _screen!.Label(LoadingContent + "StatusLabel")!.text);
                    break;
            }
            // Godot redraws every changed control each tick; run the style refresh Unity would do next frame.
            foreach (var style in Root.GetComponentsInChildren<GodotControlStyle>())
                style.RefreshState();
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Replaces the current screen with a fresh production prefab, wired for sounds as the host does.</summary>
        private FrontEndScreen Mount(string route)
        {
            if (_screen != null) Object.DestroyImmediate(_screen.gameObject);
            _glow.enabled = FrontEndGlow.UsesEnvironment(route);
            var prefab = Resources.Load<GameObject>("FrontEnd/" + route);
            Assert.That(prefab, Is.Not.Null, "Run the Phase 8 Control converter before capturing " + route);
            var screen = Object.Instantiate(prefab, _canvas, false).AddComponent<FrontEndScreen>();
            screen.name = route;
            if (FrontEndHost.WiresButtonSounds(route)) UISoundManager.AutoWireButtons(screen.transform);
            return screen;
        }

        /// <summary>
        /// Godot's <c>set_process(false)</c> plus hiding <c>FadeOverlay</c>: stops the entrance fades and other
        /// coroutines the controllers started, and removes the fade so the settled screen is captured.
        /// </summary>
        private static void Freeze(FrontEndScreen screen)
        {
            foreach (var behaviour in screen.GetComponents<MonoBehaviour>())
                behaviour.StopAllCoroutines();
            if (screen.Node("FadeOverlay") is Transform fade) fade.gameObject.SetActive(false);
        }

        /// <summary>
        /// Reports the falling operative as Godot's recorder sees its AnimatedSprite2D scene root: the canvas
        /// position in reference pixels, the clockwise rotation, the scene's 0.37 scale (which Unity bakes into the
        /// image size) and the paused idle frame.
        /// </summary>
        private static void Trace(FrontEndFallingCharacter actor)
        {
            var node = actor.gameObject.AddComponent<ParityNode2D>();
            node.TypeName = "AnimatedSprite2D";
            node.ParityPath = "FallingCharacter";
            node.Extra = state =>
            {
                var rect = (RectTransform)actor.transform;
                state.Pos = new Vector2(rect.anchoredPosition.x, -rect.anchoredPosition.y);
                state.Rot = -Mathf.DeltaAngle(0f, rect.localEulerAngles.z) * Mathf.Deg2Rad;
                state.Scale = Vector2.one * .37f;
                state.Extra["anim"] = "idle";
                state.Extra["fr"] = 0;
                state.Extra["playing"] = actor.enabled;
            };
        }

        /// <summary>Writes the same query marker as the Godot fixture's <c>_mark</c>.</summary>
        private void Mark(string route, object value)
        {
            var marker = new ParityEvent { Type = "query" };
            marker.Fields["screen"] = route;
            marker.Fields["value"] = value;
            _events.Add(marker);
        }

        /// <inheritdoc/>
        public void Input(string action, bool pressed, float strength) { }

        /// <summary>Advances the pooled cues once per captured tick, as Godot's Movie Maker mixes one frame.</summary>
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
