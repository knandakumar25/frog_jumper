using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AxiomForce
{
    /// <summary>The physical kinds presented by the input prompt service.</summary>
    public enum PromptInputKind { Keyboard, MouseButton, ControllerButton, ControllerAxis }

    /// <summary>Controller text labels remain consistent with the selected glyph family.</summary>
    public enum PromptControllerFamily { Unknown, Xbox, PlayStation, Nintendo }

    /// <summary>A physical binding with its localized label and optional image.</summary>
    public sealed record InputBindingToken(PromptInputKind Kind, int PhysicalCode, float AxisDirection,
        bool Shift, bool Ctrl, bool Alt, bool Meta, string Label, string? GlyphPath = null);

    /// <summary>Owns prompt context, device and cursor presentation, and account input preferences.</summary>
    public sealed partial class InputPromptService : MonoBehaviour
    {
        private const string StyleDocument = "input_prompt_settings";
        private string[] _contextActions = { "ui_up", "ui_down", "ui_accept", "ui_cancel" };
        private Global? _global;
        private SessionManager? _session;
        private LocaleService? _locale;
        private Gamepad? _activePad;

        /// <summary>The prompt service registered by Boot.</summary>
        public static InputPromptService? Instance { get; private set; }

        /// <summary>The action state shared with gameplay and touch.</summary>
        public GameActions Actions { get; private set; } = null!;

        /// <summary>The scene context whose actions appear in the shared banner.</summary>
        public string Context { get; private set; } = "menu";

        /// <summary>Ordered action names for the banner.</summary>
        public IReadOnlyList<string> ContextActions => _contextActions;

        /// <summary>Whether the last deliberate input was from a pad.</summary>
        public bool UsingController { get; private set; }

        /// <summary>Whether the current visual style presents controller actions.</summary>
        public bool IsGamepad => UsingController && Style != ControllerGlyphStyle.Keyboard;

        /// <summary>The ID of the last active pad, or -1 after it disconnects.</summary>
        public int ActiveController => _activePad?.deviceId ?? -1;

        /// <summary>Existing account style numbers, including the original Xbox, PlayStation and Nintendo choices.</summary>
        public ControllerGlyphStyle Style { get; private set; }

        /// <summary>The active set of controller images, or None for text-only prompts.</summary>
        public ControllerGlyphSet ActiveGlyphSet => GlyphSetFor(IsGamepad);

        /// <summary>Raised by device, binding, context, preference or language changes.</summary>
        public event Action? PromptsChanged;

        /// <summary>Registers and observes actions before Global restores account preferences.</summary>
        public void Initialize()
        {
            Instance = this;
            Actions = new GameActions();
            Actions.HardwareObserved += ObserveInput;
            Actions.DeviceChanged += OnDeviceChange;
        }

        /// <summary>Connects Boot's registered services before its first account preference notification.</summary>
        public void Connect(Global global, SessionManager session, LocaleService locale)
        {
            _global = global;
            _session = session;
            _locale = locale;
            global.BindingText = GetBinding;
            global.RichBindingText = GetRichBinding;
            global.KeyboardBindingsLoaded += RestoreAccountInput;
            locale.LanguageChanged += OnLanguageChanged;
            UpdateCursor();
        }

        /// <summary>Reloads both documents before notifying consumers at the account boundary.</summary>
        private void RestoreAccountInput(string keyboard)
        {
            Actions.RestoreKeyboard(keyboard);
            Style = ControllerGlyphStyle.AutoDetect;
            try
            {
                using var document = JsonDocument.Parse(_session?.ReadStateJson(StyleDocument) ?? "{}");
                if (document.RootElement.ValueKind == JsonValueKind.Object &&
                    document.RootElement.TryGetProperty("glyph_style", out var raw) &&
                    raw.ValueKind == JsonValueKind.Number && raw.TryGetDouble(out double value) &&
                    value >= 0 && value <= (int)ControllerGlyphStyle.XboxOne && Math.Floor(value) == value)
                    Style = (ControllerGlyphStyle)value;
            }
            catch (JsonException) { /* A malformed style leaves Automatic selected. */ }
            NotifyBindingsChanged();
        }

        /// <summary>Refreshes the live prompt presentation after applying the new locale font chain.</summary>
        private void OnLanguageChanged(string _) => NotifyBindingsChanged();

        /// <summary>Replaces the context action list and applies the matching cursor policy.</summary>
        public void SetContext(string context, params string[] actions)
        {
            if (Context == context && _contextActions.SequenceEqual(actions))
            {
                // A pause or cinematic can restore a captured gameplay cursor just before the same menu context returns.
                UpdateCursor();
                return;
            }
            Context = context;
            _contextActions = actions.ToArray();
            UpdateCursor();
            NotifyBindingsChanged();
        }

        /// <summary>Changes visual style and optionally queues the compatible document for the active account.</summary>
        public bool SetStyle(int style, bool persist = true)
        {
            Style = Enum.IsDefined(typeof(ControllerGlyphStyle), style) ? (ControllerGlyphStyle)style : ControllerGlyphStyle.AutoDetect;
            bool saved = !persist || _session?.WriteStateJson(StyleDocument, JsonSerializer.Serialize(new { glyph_style = (int)Style })) == true;
            NotifyBindingsChanged();
            return saved;
        }

        /// <summary>Applies an account keyboard edit and persists all four keyboard arrays when requested.</summary>
        public bool RebindKeyboard(string action, bool persist, params GodotInputBinding[] keys)
        {
            if (!Actions.RebindKeyboard(action, keys)) return false;
            return SaveRemap(persist);
        }

        /// <summary>Restores shipped keyboard defaults and optionally saves their explicit values.</summary>
        public bool ResetDefaults(bool persist = false)
        {
            Actions.RestoreKeyboard("{}");
            return SaveRemap(persist);
        }

        /// <summary>Saves the keyboard document through Global's established account-state path.</summary>
        private bool SaveRemap(bool persist)
        {
            bool saved = !persist || _global?.SaveCustomKeybindings(Actions.CaptureKeyboard()) == true;
            NotifyBindingsChanged();
            return saved;
        }

        /// <summary>Selects hardware only from deliberate activity. Emulated mouse never changes presentation.</summary>
        public void ObserveInput(HardwareInput input)
        {
            if (input.EmulatedMouse) return;
            if (input.Device is not (Keyboard or Mouse or Gamepad)) return;
            if (input.Axis is { } axis && !MeaningfulMotion(axis, input.Value)) return;
            bool controller = input.Device is Gamepad;
            bool changed = controller != UsingController || controller && !ReferenceEquals(input.Device, _activePad);
            UsingController = controller;
            if (controller) _activePad = (Gamepad)input.Device;
            UpdateCursor();
            if (changed) NotifyBindingsChanged();
        }

        /// <summary>Shares the reference's independent deliberate hardware threshold for hiding touch controls.</summary>
        public static bool HidesTouch(HardwareInput input) => !input.EmulatedMouse && (input.Axis switch
        {
            JoyAxis.TriggerLeft or JoyAxis.TriggerRight => input.Value > .5f,
            null => input.Device is Keyboard or Mouse or Gamepad,
            _ => Mathf.Abs(input.Value) > .5f
        });

        /// <summary>Applies a .4 stick floor, increased by any matching context-action deadzone.</summary>
        private bool MeaningfulMotion(JoyAxis axis, float value)
        {
            if (axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight) return value > .5f;
            float threshold = .4f;
            foreach (string action in _contextActions)
                if (Actions.Catalog.TryGetValue(action, out var definition) &&
                    definition.Bindings.Any(b => b.Kind == "axis" && b.Code == (int)axis && Math.Sign(b.Direction) == Math.Sign(value)))
                    threshold = Mathf.Max(threshold, definition.Deadzone);
            return Mathf.Abs(value) > threshold;
        }

        /// <summary>Reverts to keyboard when the active pad leaves and refreshes changed keyboard layout labels.</summary>
        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Keyboard && change == InputDeviceChange.ConfigurationChanged) NotifyBindingsChanged();
            if (device is not Gamepad) return;
            if (change is InputDeviceChange.Added or InputDeviceChange.Reconnected)
                _global?.ShowGamepadToast("🎮 GAMEPAD CONNECTED: " + device.displayName);
            if (change is InputDeviceChange.Removed or InputDeviceChange.Disconnected)
                _global?.ShowGamepadToast("⚠️ GAMEPAD DISCONNECTED");
            if (!ReferenceEquals(device, _activePad)) return;
            if (change is InputDeviceChange.Removed or InputDeviceChange.Disconnected or InputDeviceChange.Disabled)
            {
                _activePad = null;
                UsingController = false;
                UpdateCursor();
            }
            NotifyBindingsChanged();
        }

        /// <summary>Shows the pointer for desktop menus, isometric and world use with keyboard and mouse.</summary>
        private void UpdateCursor()
        {
            if (!Application.isBatchMode) GodotMouse.Mode = UsingController || Context == "platformer"
                ? GodotMouseMode.Hidden : GodotMouseMode.Visible;
        }

        /// <summary>Publishes a complete presentation invalidation to legacy and new widgets.</summary>
        public void NotifyBindingsChanged()
        {
            _global?.OnPromptsChanged(IsGamepad);
            PromptsChanged?.Invoke();
        }

        /// <summary>Unsubscribes account, locale and hardware observers as Boot is torn down.</summary>
        private void OnDestroy()
        {
            if (!ReferenceEquals(_global, null))
            {
                _global.KeyboardBindingsLoaded -= RestoreAccountInput;
                _global.BindingText = null;
                _global.RichBindingText = null;
            }
            if (!ReferenceEquals(_locale, null)) _locale.LanguageChanged -= OnLanguageChanged;
            Actions?.Dispose();
            if (ReferenceEquals(Instance, this)) Instance = null;
        }
    }
}
