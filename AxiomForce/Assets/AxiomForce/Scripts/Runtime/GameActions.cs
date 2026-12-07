using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace AxiomForce
{
    /// <summary>An input used to select prompt presentation or dismiss touch controls.</summary>
    public readonly record struct HardwareInput(InputDevice Device, JoyAxis? Axis = null, float Value = 0,
        bool EmulatedMouse = false);

    /// <summary>Samples the captured Input System bindings and merges independent touch sources into the same actions.</summary>
    public sealed class GameActions : IDisposable
    {
        private sealed class State
        {
            public bool Held;
            public float Strength;
            public int PressFrame = -1;
            public int ReleaseFrame = -1;
        }

        private static readonly string[] Remappable = { "left", "right", "jump", "escape" };
        private readonly Dictionary<string, GodotInputAction> _catalog = new(StringComparer.Ordinal);
        private readonly Dictionary<string, State> _states = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<(GodotInputBinding Binding, AxisControl Control)>> _controls = new();
        private readonly Dictionary<object, IReadOnlyDictionary<string, float>> _virtual = new();
        private readonly List<HardwareInput> _pending = new();

        /// <summary>Observes deliberate input after physical state is available to action consumers.</summary>
        public event Action<HardwareInput>? HardwareObserved;

        /// <summary>Reports hardware removal and layout changes after the action cache has been rebuilt.</summary>
        public event Action<InputDevice, InputDeviceChange>? DeviceChanged;

        /// <summary>Starts observing Unity's input events and populates the effective default actions.</summary>
        public GameActions()
        {
            foreach (var (action, definition) in GodotInputCatalog.Defaults)
            {
                _catalog.Add(action, definition);
                _states.Add(action, new State());
            }
            ResolveControls();
            InputSystem.onDeviceChange += OnDeviceChange;
            InputSystem.onEvent += OnBeforeEvent;
            InputState.onChange += OnStateChange;
            InputSystem.onAfterUpdate += OnAfterUpdate;
        }

        /// <summary>The current catalog, including the signed-in account's keyboard entries.</summary>
        public IReadOnlyDictionary<string, GodotInputAction> Catalog => _catalog;

        /// <summary>Whether any source holds an action. A controller at the deadzone boundary can hold with zero strength.</summary>
        public bool IsHeld(string action) => _states.TryGetValue(action, out var state) && state.Held;

        /// <summary>Whether the aggregate action first became held in the current frame.</summary>
        public bool WasPressed(string action) => _states.TryGetValue(action, out var state) && state.PressFrame == Time.frameCount;

        /// <summary>Whether the final held source was released in the current frame.</summary>
        public bool WasReleased(string action) => _states.TryGetValue(action, out var state) && state.ReleaseFrame == Time.frameCount;

        /// <summary>Returns the maximum normalized contribution from any hardware or touch source.</summary>
        public float Strength(string action) => _states.TryGetValue(action, out var state) ? state.Strength : 0;

        /// <summary>Replaces a touch owner's contributions as a batch. An empty batch releases only that owner.</summary>
        public void SetVirtualSource(object owner, IReadOnlyDictionary<string, float>? strengths)
        {
            if (strengths == null || strengths.Count == 0) _virtual.Remove(owner);
            else _virtual[owner] = strengths.ToDictionary(pair => pair.Key, pair => Mathf.Clamp01(pair.Value), StringComparer.Ordinal);
            Sample();
        }

        /// <summary>Starts from shipped keyboard defaults on each account load, then applies valid overrides.</summary>
        public void RestoreKeyboard(string json)
        {
            foreach (string action in Remappable) _catalog[action] = GodotInputCatalog.Defaults[action];
            try
            {
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (string action in Remappable)
                    {
                        if (!document.RootElement.TryGetProperty(action, out var row) || row.ValueKind != JsonValueKind.Array) continue;
                        var keys = row.EnumerateArray().Select(ReadKey).OfType<GodotInputBinding>().Distinct().ToArray();
                        if (keys.Length != 0 || row.GetArrayLength() == 0) ReplaceKeyboard(action, keys);
                    }
                }
            }
            catch (JsonException) { /* Missing or malformed account data leaves the shipped keyboard bindings active. */ }
            ResolveControls();
            Sample();
        }

        /// <summary>Updates a supported action's keyboard entries while keeping every mouse or controller entry.</summary>
        public bool RebindKeyboard(string action, params GodotInputBinding[] keys)
        {
            if (!Remappable.Contains(action) || keys.Any(key => key.Kind != "key")) return false;
            var valid = keys.Select(key => GodotInputCatalog.Keyboard(key.Physical, key.Keycode,
                key.Shift, key.Ctrl, key.Alt, key.Meta)).OfType<GodotInputBinding>().ToArray();
            if (valid.Length != keys.Length) return false;
            ReplaceKeyboard(action, valid.Distinct());
            ResolveControls();
            Sample();
            return true;
        }

        /// <summary>Serializes the four remappable actions using the existing account chord record schema.</summary>
        public string CaptureKeyboard() => JsonSerializer.Serialize(Remappable.ToDictionary(action => action, action =>
            _catalog[action].Bindings.Where(input => input.Kind == "key").Select(input => new
            {
                physical = input.Physical, keycode = input.Keycode, shift = input.Shift, ctrl = input.Ctrl,
                alt = input.Alt, meta = input.Meta
            })));

        /// <summary>Changes only keyboard entries, using Godot's original append order for overrides.</summary>
        private void ReplaceKeyboard(string action, IEnumerable<GodotInputBinding> keys)
        {
            var current = _catalog[action];
            _catalog[action] = current with { Bindings = current.Bindings.Where(input => input.Kind != "key").Concat(keys).ToArray() };
        }

        /// <summary>Reads a legacy numeric physical key or a structured chord. Unsupported or malformed keys are ignored.</summary>
        private static GodotInputBinding? ReadKey(JsonElement input)
        {
            if (input.ValueKind == JsonValueKind.Number)
                return GodotInputCatalog.Keyboard(ReadNumber(input), 0, false, false, false, false);
            if (input.ValueKind != JsonValueKind.Object) return null;
            int Number(string name) => input.TryGetProperty(name, out var value) ? ReadNumber(value) : 0;
            bool Flag(string name) => input.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
            return GodotInputCatalog.Keyboard(Number("physical"), Number("keycode"), Flag("shift"),
                Flag("ctrl"), Flag("alt"), Flag("meta"));
        }

        /// <summary>Accepts JSON integers and integral legacy floating-point values within the keycode range.</summary>
        private static int ReadNumber(JsonElement input) =>
            input.ValueKind == JsonValueKind.Number && input.TryGetDouble(out double value) &&
            value > 0 && value <= int.MaxValue && Math.Floor(value) == value ? (int)value : 0;

        /// <summary>Resolves each binding against every enabled device, with no current-pad restriction.</summary>
        private void ResolveControls()
        {
            _controls.Clear();
            foreach (var (action, definition) in _catalog)
            {
                var resolved = new List<(GodotInputBinding, AxisControl)>();
                _controls.Add(action, resolved);
                foreach (var input in definition.Bindings)
                foreach (var device in InputSystem.devices)
                    if (device.enabled && GodotInputCatalog.Resolve(input, device) is { } control) resolved.Add((input, control));
            }
        }

        /// <summary>Updates the cache and releases disconnected hardware without clearing another source's hold.</summary>
        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            ResolveControls();
            Sample();
            DeviceChanged?.Invoke(device, change);
        }

        /// <summary>Finds deliberate edges and axis movement from the new event before Unity overwrites its old state.</summary>
        private void OnBeforeEvent(InputEventPtr input, InputDevice device)
        {
            _pending.Clear();
            if (input.type != StateEvent.Type && input.type != DeltaStateEvent.Type) return;
            if (device is Keyboard or Mouse or Gamepad && PressedPhysicalButton(input, device))
                _pending.Add(new(device));
            if (device is Mouse mouse && mouse.delta.ReadValueFromEvent(input, out Vector2 delta) && delta.sqrMagnitude >= 16f)
                _pending.Add(new(mouse));
            if (device is not Gamepad pad) return;
            InspectAxis(pad, pad.leftStick.x, JoyAxis.LeftX, 1, input);
            InspectAxis(pad, pad.leftStick.y, JoyAxis.LeftY, -1, input);
            InspectAxis(pad, pad.rightStick.x, JoyAxis.RightX, 1, input);
            InspectAxis(pad, pad.rightStick.y, JoyAxis.RightY, -1, input);
            InspectAxis(pad, pad.leftTrigger, JoyAxis.TriggerLeft, 1, input);
            InspectAxis(pad, pad.rightTrigger, JoyAxis.TriggerRight, 1, input);
        }

        /// <summary>Detects a new physical button edge even when the event also changes a stick or trigger.</summary>
        private static bool PressedPhysicalButton(InputEventPtr input, InputDevice device)
        {
            foreach (var changed in input.EnumerateChangedControls(device))
            {
                if (changed is not ButtonControl button || button.synthetic || button.isPressed) continue;
                if (device is Gamepad pad && (button == pad.leftTrigger || button == pad.rightTrigger || button.parent is StickControl))
                    continue;
                if (button.ReadUnprocessedValueFromEvent(input, out float value) && value >= button.pressPointOrDefault)
                    return true;
            }
            return false;
        }

        /// <summary>Queues changed pad axes in Godot's sign convention for prompt and touch policies.</summary>
        private void InspectAxis(Gamepad pad, AxisControl control, JoyAxis axis, int sign, InputEventPtr input)
        {
            if (control.ReadUnprocessedValueFromEvent(input, out float value) &&
                !Mathf.Approximately(control.ReadUnprocessedValue(), value))
                _pending.Add(new(pad, axis, value * sign));
        }

        /// <summary>Samples each physical event, preserving a press and release that both occur in one frame.</summary>
        private void OnStateChange(InputDevice device, InputEventPtr input)
        {
            if (!input.valid || device is not (Keyboard or Mouse or Gamepad)) return;
            Sample();
            foreach (var observed in _pending)
                if (observed.Device == device) HardwareObserved?.Invoke(observed);
            _pending.Clear();
        }

        /// <summary>Also samples device resets and state changes without an input event.</summary>
        private void OnAfterUpdate() => Sample();

        /// <summary>Combines normalized strengths and records edges on the aggregate held state.</summary>
        private void Sample()
        {
            foreach (var (action, state) in _states)
            {
                bool held = false;
                float strength = 0;
                foreach (var (binding, control) in _controls[action])
                {
                    // A controller or keyboard can be unplugged between frames; reading its old control throws.
                    if (!control.device.added) continue;
                    float raw = control.ReadUnprocessedValue();
                    if (binding.Kind == "axis")
                    {
                        float deadzone = _catalog[action].Deadzone;
                        held |= raw >= deadzone;
                        strength = Mathf.Max(strength, GodotAxisBinding.Strength(raw, deadzone));
                    }
                    else if (raw >= .5f && MatchesChord(action, binding, control.device))
                    {
                        held = true;
                        strength = 1;
                    }
                }
                foreach (var source in _virtual.Values)
                    if (source.TryGetValue(action, out float value) && value > 0)
                    {
                        held = true;
                        strength = Mathf.Max(strength, value);
                    }
                if (held && !state.Held) state.PressFrame = Time.frameCount;
                if (!held && state.Held) state.ReleaseFrame = Time.frameCount;
                state.Held = held;
                state.Strength = strength;
            }
        }

        /// <summary>Allows extra modifiers for gameplay except Shift+Tab, while built-in UI commands use specific chords.</summary>
        private static bool MatchesChord(string action, GodotInputBinding binding, InputDevice device)
        {
            if (device is not Keyboard keyboard) return true;
            return GodotInputCatalog.MatchesModifiers(GodotInputCatalog.Modifiers(keyboard),
                GodotKeyChord.Remap(binding.Modifiers, binding.CommandOrControl),
                action.StartsWith("ui_", StringComparison.Ordinal), binding.Name == "Tab");
        }

        /// <summary>Unregisters the input handlers and discards all transient source state.</summary>
        public void Dispose()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            InputSystem.onEvent -= OnBeforeEvent;
            InputState.onChange -= OnStateChange;
            InputSystem.onAfterUpdate -= OnAfterUpdate;
            _virtual.Clear();
        }
    }
}
