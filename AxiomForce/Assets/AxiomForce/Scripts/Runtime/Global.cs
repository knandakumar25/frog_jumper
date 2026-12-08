using System;
using System.Collections;
using System.Text.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace AxiomForce
{
    /// <summary>Application-wide campaign, presentation, and signed-in settings shared by menus and missions.</summary>
    public sealed class Global : MonoBehaviour
    {
        private const string DefaultDisplayMode = "Windowed Fullscreen";
        private const string SettingsKey = "user_settings";
        private const string KeybindingsKey = "user_keybindings";
        private SessionManager? _sessions;
        private Coroutine? _centerWindow;
        private int? _previousSleepTimeout;

        /// <summary>The shared state component registered during Boot.</summary>
        public static Global? Instance { get; private set; }

        /// <summary>Whether the current gameplay scene reached the exit.</summary>
        public bool ReachedFinish { get; set; }

        /// <summary>Operative selected for campaign play.</summary>
        public string SelectedCharacter { get; set; } = OperativeRoster.Starter;

        /// <summary>Highest mission reached in the currently selected campaign.</summary>
        public int UnlockedLevels { get; set; } = 1;

        /// <summary>The selected account display mode.</summary>
        public string CurrentDisplayMode { get; private set; } = DefaultDisplayMode;

        /// <summary>Legacy menu music player reference, left available to scene owners.</summary>
        public AxAudioStreamPlayer? MenuMusicPlayer { get; set; }

        /// <summary>Whether the active prompt presentation uses gamepad controls.</summary>
        public bool IsGamepadMode { get; private set; }

        /// <summary>Whether a scene has kept the generic controls visible.</summary>
        public bool ControlPromptVisible { get; private set; } = true;

        /// <summary>Notifies consumers after the active input scheme or its presentation changes.</summary>
        public event Action<bool>? InputDeviceChanged;

        /// <summary>Notifies the prompt banner when its content or visibility changed.</summary>
        public event Action? PromptChanged;

        /// <summary>Passes device notification text to the presentation layer.</summary>
        public event Action<string>? GamepadToastRequested;

        /// <summary>Passes the account's saved keyboard mapping document to the input layer.</summary>
        public event Action<string>? KeyboardBindingsLoaded;

        /// <summary>Resolves the display string for each action when the input layer provides bindings.</summary>
        public Func<string, string>? BindingText { get; set; }

        /// <summary>Resolves formatted binding text or controller glyphs when the input layer is present.</summary>
        public Func<string, int, string>? RichBindingText { get; set; }

        /// <summary>Registers the global state and applies the default window mode for a desktop player.</summary>
        public void Initialize()
        {
            Instance = this;
            OperativeRoster.BeginLevel(1);
            if (!HasPlayerDisplay) return;
            Cursor.visible = true;
            _previousSleepTimeout = Screen.sleepTimeout;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            ApplyWindowPresentation(CurrentDisplayMode);
        }

        /// <summary>Wires account settings after all managers have registered.</summary>
        public void Connect(SessionManager sessions)
        {
            if (_sessions != null) _sessions.AccountLoaded -= OnAccountLoaded;
            _sessions = sessions;
            _sessions.AccountLoaded += OnAccountLoaded;
            LoadSavedSettings();
        }

        /// <summary>Refreshes settings and discards the outgoing account's campaign state.</summary>
        private void OnAccountLoaded(bool signedIn)
        {
            if (!signedIn)
            {
                ReachedFinish = false;
                SelectedCharacter = OperativeRoster.Starter;
                UnlockedLevels = 1;
                OperativeRoster.BeginLevel(1);
            }
            LoadSavedSettings();
        }

        /// <summary>Applies saved display and input preferences or defaults for a new or signed-out account.</summary>
        public void LoadSavedSettings()
        {
            LoadCustomKeybindings();
            string mode = DefaultDisplayMode;
            string? settings = _sessions?.ReadStateJson(SettingsKey);
            if (!string.IsNullOrEmpty(settings))
            {
                try
                {
                    using var doc = JsonDocument.Parse(settings);
                    var root = doc.RootElement;
                    if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("display_mode", out var value)
                        && value.ValueKind == JsonValueKind.String)
                        mode = value.GetString() ?? DefaultDisplayMode;
                }
                catch (JsonException)
                {
                    Debug.LogWarning("Display settings could not be read.");
                }
            }
            if (CurrentDisplayMode == mode) return;
            CurrentDisplayMode = mode;
            ApplyWindowPresentation(mode);
        }

        /// <summary>Applies a chosen display mode immediately, then saves the choice to the signed-in account.</summary>
        public void ApplyDisplayMode(string mode)
        {
            CurrentDisplayMode = mode;
            ApplyWindowPresentation(mode);
            SaveUserSettings();
        }

        /// <summary>Queues the current display preference for the active account.</summary>
        public bool SaveUserSettings() =>
            _sessions?.WriteStateJson(SettingsKey, JsonSerializer.Serialize(new { display_mode = CurrentDisplayMode })) == true;

        /// <summary>Emits the saved input mapping for the keyboard binding loader.</summary>
        public void LoadCustomKeybindings() =>
            KeyboardBindingsLoaded?.Invoke(_sessions?.ReadStateJson(KeybindingsKey) ?? "{}");

        /// <summary>Queues a keyboard mapping captured by the input service without changing controller defaults.</summary>
        public bool SaveCustomKeybindings(string bindingsJson)
        {
            bool saved = _sessions?.WriteStateJson(KeybindingsKey, bindingsJson) == true;
            OnPromptsChanged(IsGamepadMode);
            return saved;
        }

        /// <summary>Advances mission selection without regressing replay progress or exposing Mission 13.</summary>
        public void UnlockNextLevel(int currentLevel)
        {
            if (currentLevel >= UnlockedLevels && currentLevel < LevelCatalog.Count)
                UnlockedLevels = currentLevel + 1;
            else if (currentLevel == LevelCatalog.Count)
                Debug.Log("Global: Campaign Complete! All sectors liberated.");
        }

        /// <summary>Requests a redraw of the generic context prompt after a locale or binding change.</summary>
        public void UpdatePromptText() => PromptChanged?.Invoke();

        /// <summary>Updates the active input scheme and refreshes legacy prompt listeners.</summary>
        public void OnPromptsChanged(bool isGamepad)
        {
            IsGamepadMode = isGamepad;
            UpdatePromptText();
            InputDeviceChanged?.Invoke(isGamepad);
        }

        /// <summary>Allows a scene to hide the generic prompt until its own contextual hint is dismissed.</summary>
        public void SetControlPromptVisible(bool visible)
        {
            ControlPromptVisible = visible;
            UpdatePromptText();
        }

        /// <summary>Formats the plain menu navigation, select, and back prompt.</summary>
        public string GetNavPrompt() =>
            $"{Label("Navigate")}: [ {Binding("ui_up")} / {Binding("ui_down")} ]   |   {Label("Select")}: [ {Binding("ui_accept")} ]   |   {Label("Back")}: [ {Binding("ui_cancel")} ]";

        /// <summary>Formats the plain start prompt for the home screen.</summary>
        public string GetHomePrompt() => $"{Label("Select")}: [ {Binding("home_start")} ]";

        /// <summary>Formats navigation with the supplied rich binding renderer and escaped source labels.</summary>
        public string GetNavPromptRich(int height) =>
            $"{Label("Navigate", rich: true)}: [lb] {Binding("ui_up", height)} / {Binding("ui_down", height)} [rb]   |   " +
            $"{Label("Select", rich: true)}: [lb] {Binding("ui_accept", height)} [rb]   |   {Label("Back", rich: true)}: [lb] {Binding("ui_cancel", height)} [rb]";

        /// <summary>Formats the home-screen prompt with the supplied rich binding renderer.</summary>
        public string GetHomePromptRich(int height) => $"{Label("Select", rich: true)}: [lb] {Binding("home_start", height)} [rb]";

        /// <summary>Formats the legacy advance and skip prompt for story scenes.</summary>
        public string GetStoryPrompt() => $"{Label("Advance")}: [ {Binding("story_advance")} ]   |   {Label("Skip")}: [ {Binding("story_skip")} ]";

        /// <summary>Publishes a toast request for the prompt UI.</summary>
        public void ShowGamepadToast(string message) => GamepadToastRequested?.Invoke(message);

        /// <summary>Loads an original audio stream and turns looping on for MP3 menu tracks.</summary>
        public AxAudioStream? LoadMp3Stream(string resPath)
        {
            var stream = AxAudioStream.Load(resPath);
            if (stream != null && resPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) stream.Loop = true;
            return stream;
        }

        /// <summary>Legacy call retained for scene scripts. Menu tracks now belong to their scenes.</summary>
        public void PlayAudioTrack(string _) { }

        /// <summary>Legacy call retained while the home scene owns its playback.</summary>
        public void PlayHomeMusic() { }

        /// <summary>Legacy call retained while each menu owns its playback.</summary>
        public void PlayMenuMusic() { }

        /// <summary>Legacy call retained while each menu owns its stop behavior.</summary>
        public void StopMenuMusic() { }

        /// <summary>Reads a translated caption and escapes brackets when used as rich prompt text.</summary>
        private static string Label(string key, bool rich = false)
        {
            string text = LocaleService.Instance?.Translate(key) ?? key;
            return rich ? EscapePrompt(text) : text;
        }

        /// <summary>Reads the current binding label, using the action identity until bindings are available.</summary>
        private string Binding(string action, int? height = null)
        {
            string text = BindingText?.Invoke(action) ?? action;
            return height is int pixels ? RichBindingText?.Invoke(action, pixels) ?? EscapePrompt(text) : text;
        }

        /// <summary>Quotes binding/caption brackets individually to avoid treating translated text as formatting.</summary>
        private static string EscapePrompt(string text) =>
            string.Concat(System.Linq.Enumerable.Select(text, c => c == '[' ? "[lb]" : c == ']' ? "[rb]" : c.ToString()));

        /// <summary>Window operations apply to an actual standalone game window.</summary>
        private static bool HasPlayerDisplay =>
            Application.isPlaying && !Application.isEditor && !Application.isBatchMode &&
            SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        /// <summary>Implements the three the original window modes after preferences are selected or restored.</summary>
        private void ApplyWindowPresentation(string mode)
        {
            if (!HasPlayerDisplay) return;
            if (_centerWindow != null)
            {
                StopCoroutine(_centerWindow);
                _centerWindow = null;
            }
            switch (mode)
            {
                case DefaultDisplayMode:
                    Screen.fullScreenMode = FullScreenMode.MaximizedWindow;
                    break;
                case "Windowed":
                    Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                    _centerWindow = StartCoroutine(CenterWindow());
                    break;
                default:
                    Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
                    break;
            }
        }

        /// <summary>Centers the player after Unity has applied its end-of-frame resize.</summary>
        private IEnumerator CenterWindow()
        {
            yield return null;
            var display = Screen.mainWindowDisplayInfo;
            if (display.width > 0 && display.height > 0)
                Screen.MoveMainWindowTo(display, new Vector2Int((display.width - 1280) / 2, (display.height - 720) / 2));
            _centerWindow = null;
        }

        /// <summary>Unwires the account and restores the previous screen timeout.</summary>
        private void OnDestroy()
        {
            if (_sessions != null) _sessions.AccountLoaded -= OnAccountLoaded;
            if (Instance != this) return;
            if (_previousSleepTimeout is int timeout) Screen.sleepTimeout = timeout;
            Instance = null;
        }
    }
}
