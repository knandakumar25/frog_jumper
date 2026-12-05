using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading;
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
    /// <summary>Records the menu's isolated browser, save and Settings fixtures at all three Phase 8 sizes.</summary>
    public sealed class Phase8MenuParityTests
    {
        /// <summary>Runs the same deterministic menu sequence in each approved Windows viewport.</summary>
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator MenuFixturesRecordEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p8_menu.json"));
            string output = Path.Combine(repo, "parity", "runs", "p8", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                var result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Renders settled states of the production main menu using one synthetic account and fixed save row.</summary>
    public sealed class Phase8MenuParityScene : IParityScene, IParityOverlay, IParityPostTrace
    {
        /// <summary>Advances the pooled UI cues once per captured tick, as Movie Maker mixes one frame.</summary>
        public void AfterTrace(int tick)
        {
            GodotAudio.IdleStep();
            GodotAudio.MixFrame();
        }

        private readonly Phase8CaptureOverlay _overlay;

        /// <inheritdoc/>
        public void HideOverlay() => _overlay.HideOverlay();

        /// <inheritdoc/>
        public void RenderOverlay(Camera baseCamera, RenderTexture target) => _overlay.RenderOverlay(baseCamera, target);

        /// <inheritdoc/>
        public void ShowAll() => _overlay.ShowAll();

        private const string Actions = "/VBoxContainer/ButtonContainer/";
        private const string Settings = "SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/";
        private const string Sessions = "ContinuePopup/VBoxContainer/ScrollContainer/SessionsContainer";
        private readonly List<ParityEvent> _events = new();
        private readonly MenuSaveFixture _store = new();
        private readonly FrontEndScreen _screen;
        private readonly FrontEndBackdrop _backdrop;
        private TaskCompletionSource<bool> _approval;

        /// <inheritdoc/>
        public GameObject Root { get; }

        /// <inheritdoc/>
        public Camera Camera { get; }

        /// <summary>Creates the shipping menu under the capture camera and isolates service state.</summary>
        public Phase8MenuParityScene()
        {
            Root = new GameObject("Phase8Menu");
            ParityAudioSession.Begin(Root);
            // Godot's UISoundManager autoload; it must exist before the menu wires its buttons.
            var audio = new GameObject("UISoundManager");
            audio.transform.SetParent(Root.transform, false);
            audio.AddComponent<UISoundManager>().Initialize();
            var camera = new GameObject("Camera");
            camera.transform.SetParent(Root.transform, false);
            camera.transform.localPosition = new Vector3(0, 0, -10);
            Camera = camera.AddComponent<Camera>();
            camera.AddComponent<FrontEndGlow>();
            var scope = Root.AddComponent<RestoreMenuFixture>();
            scope.Store = SaveStore.Current;
            scope.Http = new HttpClient(new Phase8MenuTests.BrowserFixture());
            SaveStore.Current = _store;
            var sessions = Root.AddComponent<SessionManager>();
            sessions.Initialize();
            var auth = Root.AddComponent<AuthManager>();
            auth.Initialize(new AccountAuthentication("http://localhost/api", scope.Http, null, _ => true, WaitForApproval));
            sessions.Connect(auth);
            var locale = Root.AddComponent<LocaleService>();
            locale.Initialize();
            var global = Root.AddComponent<Global>();
            global.Initialize();
            global.Connect(sessions);
            var prompts = Root.AddComponent<InputPromptService>();
            prompts.Initialize();
            prompts.Connect(global, sessions, locale);

            var canvas = new GameObject("CaptureCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(Root.transform, false);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera;
            var pixels = GodotViewport.PixelSize.Value;
            Vector2 view = (Vector2)pixels / FrontEndHost.ViewScale(pixels.x, pixels.y);
            var rect = (RectTransform)canvas.transform;
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = view;
            rect.localScale = Vector3.one / 100f;
            rect.localPosition = new Vector3(-view.x / 200f, view.y / 200f, 0f);
            // The banner is drawn after the glow, as production's screen overlay is (see Phase8CaptureOverlay).
            _overlay = Phase8CaptureOverlay.Create(Root.transform, Camera, canvas, global, prompts);
            if (EventSystem.current == null)
                new GameObject("CaptureEventSystem", typeof(EventSystem)).transform.SetParent(Root.transform, false);

            var prefab = Resources.Load<GameObject>("FrontEnd/main_menu");
            Assert.That(prefab, Is.Not.Null, "Run the Phase 8 Control converter before recording the main menu.");
            _screen = Object.Instantiate(prefab, rect, false).AddComponent<FrontEndScreen>();
            FrontEndMainMenu.Bind(_screen);
            _screen.GetComponent<FrontEndMainMenu>().PanelMotionEnabled = false;
            _backdrop = _screen.GetComponentInChildren<FrontEndBackdrop>();
            _backdrop.MotionEnabled = false;
            ParityAudioSession.MixBuildFrame();
        }

        /// <inheritdoc/>
        public void Tick(int tick)
        {
            switch (tick)
            {
                case 1:
                    Emit("guest");
                    break;
                case 3:
                    Click("ProfileContainer/BrowserSignInUI/AUTH_LOGIN");
                    Assert.That(AuthManager.Instance.IsWaiting, Is.True);
                    Emit("browser_waiting");
                    break;
                case 5:
                    _approval.SetResult(true);
                    Assert.That(AuthManager.Instance.CurrentUser?.Username, Is.EqualTo("parity-operative"));
                    Assert.That(SessionManager.Instance.AccountReady, Is.False);
                    Emit("account_loading");
                    break;
                case 7:
                    _store.Documents.SetResult(new Dictionary<string, string>());
                    Assert.That(SessionManager.Instance.AccountReady, Is.True);
                    Click("ButtonContainer/Play");
                    Emit("new_game");
                    break;
                case 21:
                    Click("NewGamePopup" + Actions + "CancelButton");
                    Click("ButtonContainer/ContinueButton");
                    Emit("continue");
                    break;
                case 35:
                    Click(Sessions + "/Campaign1/Delete");
                    Emit("delete");
                    break;
                case 49:
                    Click("ConfirmPopup" + Actions + "YesButton");
                    Emit("save_failed");
                    break;
                case 51:
                    Click("ConfirmPopup" + Actions + "NoButton");
                    Click(Sessions + "/PurgeActions/PurgeAll");
                    Emit("purge");
                    break;
                case 65:
                    Click("ConfirmPopup" + Actions + "NoButton");
                    Click("ContinuePopup/VBoxContainer/BackButton");
                    Click("ButtonContainer/Settings");
                    break;
                case 66:
                    OpenDropdown("LanguageDropdown");
                    Emit("language");
                    break;
                case 69:
                    // The package's deferred list object can still render in an in-frame screenshot.
                    var language = _screen.Node(Settings + "LanguageDropdown");
                    language.Find("Dropdown List")?.gameObject.SetActive(false);
                    language.gameObject.SetActive(false);
                    language.gameObject.SetActive(true);
                    OpenDropdown("DisplayDropdown");
                    Emit("display");
                    break;
            }
            // Godot redraws every changed control each tick; run the style refresh Unity would do next frame.
            foreach (var style in Root.GetComponentsInChildren<GodotControlStyle>())
                style.RefreshState();
            Canvas.ForceUpdateCanvases();
            _backdrop.Sample(0f);
        }

        /// <inheritdoc/>
        public void Input(string action, bool pressed, float strength) { }

        /// <inheritdoc/>
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var copy = _events.ToArray();
            _events.Clear();
            return copy;
        }

        /// <summary>Holds the mock browser before its successful approval response.</summary>
        private Task WaitForApproval(TimeSpan _, CancellationToken cancellation)
        {
            _approval = new TaskCompletionSource<bool>();
            cancellation.Register(() => _approval.TrySetCanceled());
            return _approval.Task;
        }

        /// <summary>Sends a fixture click through the actual authored or code-generated button.</summary>
        private void Click(string path)
        {
            var button = _screen.Node(path).GetComponent<Button>();
            Assert.That(button.IsInteractable(), Is.True, path);
            button.onClick.Invoke();
        }

        /// <summary>Opens the real uGUI template so its options are present in the capture.</summary>
        private void OpenDropdown(string name)
        {
            Canvas.ForceUpdateCanvases();
            var dropdown = _screen.Node(Settings + name).GetComponent<TMP_Dropdown>();
            // This capture samples dozens of ticks inside one Unity frame, before Unity dispatches the newly visible dropdown's Start.
            // TMP initializes its tween runner there, even when the fixture samples a zero-duration expansion.
            var start = typeof(TMP_Dropdown).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(start, Is.Not.Null, "The TMP dropdown's initialization entry point changed.");
            start.Invoke(dropdown, null);
            dropdown.alphaFadeSpeed = 0f;
            dropdown.Show();
            Assert.That(dropdown.IsExpanded, Is.True, name);
            // The body places the list Godot's way in its LateUpdate, which a same-frame capture never reaches.
            dropdown.GetComponent<CyberDropdownBody>().PlaceList();
        }

        /// <summary>Writes the same stable state event as the Godot recorder.</summary>
        private void Emit(string state)
        {
            var item = new ParityEvent { Type = "query" };
            item.Fields.Add("screen", "main_menu");
            item.Fields.Add("state", state);
            _events.Add(item);
        }

        /// <summary>Supplies a fixed save row, deferred account load and repeatable deletion outage.</summary>
        private sealed class MenuSaveFixture : ISaveStore
        {
            private static readonly SaveSlot Slot = new(1, OperativeRoster.Starter, 1, 0, 0, "2157-01-01T00:00:00Z", "2157-01-01T00:00:00Z", 0);
            internal readonly TaskCompletionSource<Dictionary<string, string>> Documents = new();

            /// <inheritdoc/>
            public Task<Dictionary<string, string>> GetAccountDocsAsync() => Documents.Task;
            /// <inheritdoc/>
            public Task<IReadOnlyList<SaveSlot>> ListSlotsAsync() => Task.FromResult<IReadOnlyList<SaveSlot>>(new[] { Slot });
            /// <inheritdoc/>
            public Task<SlotSnapshot> GetSlotAsync(int id) => Task.FromResult(new SlotSnapshot(Slot, new Dictionary<string, SlotDoc>()));
            /// <inheritdoc/>
            public Task<bool> DeleteSlotAsync(int id) => Task.FromException<bool>(new SaveStoreException("The save service could not be reached."));
            /// <inheritdoc/>
            public Task<int> DeleteAllSlotsAsync() => Task.FromResult(0);
            /// <inheritdoc/>
            public Task<SaveSlot> CreateSlotAsync(string character) => Task.FromResult(Slot);
            /// <inheritdoc/>
            public Task<CommitResult> CommitAsync(int id, SlotCommit commit) => throw new NotSupportedException();
            /// <inheritdoc/>
            public Task PutAccountDocAsync(string key, string value) => Task.CompletedTask;
        }
    }

    /// <summary>Restores the test process's save transport when the recorder destroys the fixture.</summary>
    internal sealed class RestoreMenuFixture : MonoBehaviour
    {
        internal ISaveStore Store;
        internal HttpClient Http;

        /// <summary>Closes the synthetic HTTP client and restores the baseline store.</summary>
        private void OnDestroy()
        {
            SaveStore.Current = Store;
            Http.Dispose();
        }
    }
}
