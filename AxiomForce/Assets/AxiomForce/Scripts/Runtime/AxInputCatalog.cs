using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;

namespace AxiomForce
{
    /// <summary>The original's numeric controller positions retained in save-independent input metadata.</summary>
    public enum JoyButton { A, B, X, Y, Back, Guide, Start, LeftStick, RightStick, LeftShoulder, RightShoulder, DpadUp, DpadDown, DpadLeft, DpadRight }

    /// <summary>The original's signed axis indices, with negative Y pointing up.</summary>
    public enum JoyAxis { LeftX, LeftY, RightX, RightY, TriggerLeft, TriggerRight }

    /// <summary>One effective action captured after the original registered its project and runtime defaults.</summary>
    public sealed record AxInputAction(float Deadzone, AxInputBinding[] Bindings);

    /// <summary>The native metadata that Unity's action importer cannot carry, including persisted key identities.</summary>
    public sealed record AxInputBinding(string Kind, string Control, int Device = -1, int Physical = 0,
        int Keycode = 0, string Name = "", int Code = 0, float Direction = 0,
        bool Shift = false, bool Ctrl = false, bool Alt = false, bool Meta = false,
        [property: JsonPropertyName("command_or_control")] bool CommandOrControl = false, int Location = 0)
    {
        /// <summary>Builds the mask for this platform, preserving the Windows-captured Command-or-Control policy.</summary>
        public int Modifiers =>
            (Shift ? 1 : 0) + (Ctrl ? 2 : 0) + (Alt ? 4 : 0) + (Meta ? 8 : 0);
    }

    /// <summary>Provides the captured defaults and resolves old or newly saved the original keyboard codes.</summary>
    public static class AxInputCatalog
    {
        private const int Special = 1 << 22;
        private static IReadOnlyDictionary<string, AxInputAction>? _defaults;

        /// <summary>Reads the runtime description generated from the same native capture as the Unity asset.</summary>
        public static IReadOnlyDictionary<string, AxInputAction> Defaults => _defaults ??=
            JsonSerializer.Deserialize<Dictionary<string, AxInputAction>>(
                Resources.Load<TextAsset>("Phase7Input").text,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        /// <summary>Builds a keyboard binding only for a usable saved key identity.</summary>
        public static AxInputBinding? Keyboard(int physical, int keycode, bool shift, bool ctrl, bool alt, bool meta)
        {
            int code = physical != 0 ? physical : keycode;
            var (path, name) = KeyIdentity(code);
            if (path.Length == 0) return null;
            return new("key", "<Keyboard>/" + path, Physical: physical, Keycode: keycode,
                Name: name, Shift: shift, Ctrl: ctrl, Alt: alt, Meta: meta);
        }

        /// <summary>Translates the original's legacy ASCII and special key values into Unity keyboard control names.</summary>
        private static (string Path, string Name) KeyIdentity(int code)
        {
            if (code is >= 'A' and <= 'Z' or >= 'a' and <= 'z')
                return (char.ToLowerInvariant((char)code).ToString(), char.ToUpperInvariant((char)code).ToString());
            if (code is >= '0' and <= '9') return ("digit" + (char)code, ((char)code).ToString());
            if (code >= Special + 28 && code <= Special + 51)
                return ($"f{code - Special - 27}", $"F{code - Special - 27}");
            if (code >= Special + 134 && code <= Special + 143)
                return ($"numpad{code - Special - 134}", $"Kp {code - Special - 134}");
            return code switch
            {
                32 => ("space", "Space"), '-' => ("minus", "Minus"), '=' => ("equals", "Equal"),
                '[' => ("leftBracket", "BracketLeft"), ']' => ("rightBracket", "BracketRight"),
                '\\' => ("backslash", "BackSlash"), ';' => ("semicolon", "Semicolon"),
                '\'' => ("quote", "Apostrophe"), '`' => ("backquote", "QuoteLeft"),
                ',' => ("comma", "Comma"), '.' => ("period", "Period"), '/' => ("slash", "Slash"),
                Special + 1 => ("escape", "Escape"), Special + 2 => ("tab", "Tab"),
                Special + 4 => ("backspace", "Backspace"), Special + 5 => ("enter", "Enter"),
                Special + 6 => ("numpadEnter", "Kp Enter"), Special + 7 => ("insert", "Insert"),
                Special + 8 => ("delete", "Delete"), Special + 9 => ("pause", "Pause"),
                Special + 10 => ("printScreen", "Print"), Special + 13 => ("home", "Home"),
                Special + 14 => ("end", "End"), Special + 15 => ("leftArrow", "Left"),
                Special + 16 => ("upArrow", "Up"), Special + 17 => ("rightArrow", "Right"),
                Special + 18 => ("downArrow", "Down"), Special + 19 => ("pageUp", "PageUp"),
                Special + 20 => ("pageDown", "PageDown"), Special + 21 => ("shift", "Shift"),
                Special + 22 => ("ctrl", "Ctrl"), Special + 23 => ("leftMeta", "Meta"),
                Special + 24 => ("alt", "Alt"), Special + 25 => ("capsLock", "CapsLock"),
                Special + 26 => ("numLock", "NumLock"), Special + 27 => ("scrollLock", "ScrollLock"),
                Special + 66 => ("contextMenu", "Menu"), Special + 129 => ("numpadMultiply", "Kp Multiply"),
                Special + 130 => ("numpadDivide", "Kp Divide"), Special + 131 => ("numpadMinus", "Kp Subtract"),
                Special + 132 => ("numpadPlus", "Kp Add"), Special + 133 => ("numpadPeriod", "Kp Period"),
                _ => ("", "")
            };
        }

        /// <summary>Finds a logical key on the active layout; physical bindings always use the captured location.</summary>
        internal static AxisControl? Resolve(AxInputBinding binding, InputDevice device)
        {
            if (binding.Kind == "key" && device is Keyboard keyboard && binding.Physical == 0 && binding.Name.Length == 1)
            {
                var logical = keyboard.FindKeyOnCurrentKeyboardLayout(binding.Name);
                if (logical != null) return logical;
            }
            return InputControlPath.TryFindControl(device, binding.Control) as AxisControl;
        }

        /// <summary>Reads the modifier positions of the keyboard that owns a pressed key.</summary>
        internal static int Modifiers(Keyboard keyboard) =>
            (keyboard.shiftKey.isPressed ? 1 : 0) + (keyboard.ctrlKey.isPressed ? 2 : 0) +
            (keyboard.altKey.isPressed ? 4 : 0) + (keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed ? 8 : 0);

        /// <summary>Matches required modifiers, reserving Shift+Tab for its more specific action.</summary>
        internal static bool MatchesModifiers(int held, int required, bool exact, bool tab, int self = 0) =>
            (held & required) == required &&
            (!tab || (held & 1) == (required & 1)) &&
            (!exact || (held & ~self) == (required & ~self));
    }

    /// <summary>Mirrors the original's key chord and Tab precedence in the Unity asset's native actions.</summary>
    public sealed class AxKeyChord : InputBindingComposite<float>
    {
        [InputControl(layout = "Button")] public int key;
        [InputControl(layout = "Button")] public int modifier;
        public int modifiers;
        public int exact;
        public int tab;
        public int autoremap;

        /// <summary>Registers the composite before the project-wide action asset resolves its controls.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            InputSystem.RegisterBindingComposite<AxKeyChord>();
            InputSystem.RegisterBindingComposite<AxAxisBinding>();
        }

#if UNITY_EDITOR
        /// <summary>Registers the same composite for action-asset import and edit-mode tools.</summary>
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterEditor() => Register();
#endif

        /// <summary>Returns the pressed value of a key on any keyboard whose own modifier state matches.</summary>
        public override float ReadValue(ref InputBindingCompositeContext context)
        {
            foreach (var part in context.controls)
            {
                if (part.part != key || part.control is not KeyControl control || !control.isPressed) continue;
                var keyboard = (Keyboard)control.device;
                int required = Remap(modifiers, autoremap != 0);
                if (AxInputCatalog.MatchesModifiers(AxInputCatalog.Modifiers(keyboard), required, exact != 0, tab != 0))
                    return 1f;
            }
            return 0f;
        }

        /// <summary>Reports the composite magnitude for Input System action arbitration.</summary>
        public override float EvaluateMagnitude(ref InputBindingCompositeContext context) => ReadValue(ref context);

        /// <summary>Maps the auto-remapped Control bit to Command on macOS.</summary>
        internal static int Remap(int mask, bool enabled) =>
            enabled && Application.platform is RuntimePlatform.OSXEditor or RuntimePlatform.OSXPlayer ? (mask & ~2) | 8 : mask;
    }

    /// <summary>Applies the captured action deadzone directly to raw signed controls in the Unity action asset.</summary>
    public sealed class AxAxisBinding : InputBindingComposite<float>
    {
        [InputControl(layout = "Axis")] public int direction;
        public float deadzone;

        /// <summary>Returns the strongest directional contribution from any device bound to this composite.</summary>
        public override float ReadValue(ref InputBindingCompositeContext context)
        {
            float value = 0;
            foreach (var part in context.controls)
                if (part.part == direction && part.control is AxisControl axis)
                    value = Mathf.Max(value, Strength(axis.ReadUnprocessedValue(), deadzone));
            return value;
        }

        /// <summary>Reports that direction's normalized magnitude for native action arbitration.</summary>
        public override float EvaluateMagnitude(ref InputBindingCompositeContext context) => ReadValue(ref context);

        /// <summary>Removes one original deadzone before normalizing the remaining analog travel.</summary>
        internal static float Strength(float raw, float deadzone) => Mathf.Clamp01((raw - deadzone) / (1 - deadzone));
    }
}
