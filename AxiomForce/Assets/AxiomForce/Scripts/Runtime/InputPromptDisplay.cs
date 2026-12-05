using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AxiomForce
{
    /// <summary>Formats accessible text and controller images from the effective action catalog.</summary>
    public sealed partial class InputPromptService
    {
        /// <summary>Formats plain binding text for the active presentation.</summary>
        public string GetBinding(string action) => Binding(action);

        /// <summary>Shows every distinct current binding, or a localized Unbound label.</summary>
        public string Binding(string action, bool? controller = null) => string.Join(" / ",
            Tokens(action, controller).Select(token => token.Label).Distinct());

        /// <summary>Returns the current context in the text-only banner format.</summary>
        public string GetContextText() => string.Join("   |   ",
            _contextActions.Select(action => $"{ActionLabel(action)}: [ {Binding(action)} ]"));

        /// <summary>Formats one binding as Godot-compatible BBCode for existing rich consumers.</summary>
        public string GetRichBinding(string action, int height) => InputGlyphText.ToBbcode(MarkedBinding(action), height);

        /// <summary>Formats the active context, retaining translated text and inline glyph paths.</summary>
        public string GetRichContextText(int height) => InputGlyphText.ToBbcode(MarkedContextText(), height);

        /// <summary>Formats a context with inline image markers for both uGUI and the existing rich text renderer.</summary>
        public string MarkedContextText() => string.Join("   |   ",
            _contextActions.Select(action => $"{ActionLabel(action)}: [ {MarkedBinding(action)} ]"));

        /// <summary>Carries optional controller images alongside readable fallback labels.</summary>
        public string MarkedBinding(string action, bool? controller = null) => string.Join(" / ",
            Tokens(action, controller).Select(token => token.GlyphPath is { } path
                ? InputGlyphText.Mark(path, token.Label) : token.Label).Distinct());

        /// <summary>Provides each physical binding with its current localized description and optional glyph image.</summary>
        public IReadOnlyList<InputBindingToken> Tokens(string action, bool? controller = null)
        {
            bool pad = controller ?? IsGamepad;
            var glyphs = GlyphSetFor(pad);
            string[] sources = action switch
            {
                "story_skip" => new[] { action, "escape", "ui_cancel" },
                "deployment_skip" => new[] { action, "ui_cancel", "ui_accept" },
                _ => new[] { action }
            };
            var tokens = new List<InputBindingToken>();
            foreach (string source in sources)
            {
                if (!Actions.Catalog.TryGetValue(source, out var definition)) continue;
                foreach (var input in definition.Bindings)
                {
                    if (pad != (input.Kind is "axis" or "button")) continue;
                    var token = Token(input, glyphs);
                    if (!tokens.Contains(token)) tokens.Add(token);
                }
            }
            if (tokens.Count == 0)
                tokens.Add(new(pad ? PromptInputKind.ControllerButton : PromptInputKind.Keyboard, -1, 0,
                    false, false, false, false, T("Unbound")));
            return tokens;
        }

        /// <summary>Converts the engine-neutral binding record to its active hardware language and label.</summary>
        private InputBindingToken Token(GodotInputBinding input, ControllerGlyphSet glyphs)
        {
            var kind = input.Kind switch
            {
                "key" => PromptInputKind.Keyboard,
                "mouse" => PromptInputKind.MouseButton,
                "axis" => PromptInputKind.ControllerAxis,
                _ => PromptInputKind.ControllerButton
            };
            int code = kind == PromptInputKind.Keyboard ? (input.Physical != 0 ? input.Physical : input.Keycode) : input.Code;
            var family = Family();
            string label = kind switch
            {
                PromptInputKind.Keyboard => T(KeyboardLabel(input)),
                PromptInputKind.MouseButton => T(code switch
                {
                    1 => "Left mouse", 2 => "Right mouse", 3 => "Middle mouse", 4 => "Wheel up",
                    5 => "Wheel down", 6 => "Wheel left", 7 => "Wheel right", _ => $"Mouse {code}"
                }),
                PromptInputKind.ControllerAxis => T(AxisLabel((JoyAxis)code, input.Direction, family)),
                _ => T(ButtonLabel(code, family))
            };
            int mask = GodotKeyChord.Remap(input.Modifiers, input.CommandOrControl);
            var modifiers = new List<string>();
            if ((mask & 2) != 0 && input.Name != "Ctrl") modifiers.Add(T("Ctrl"));
            if ((mask & 4) != 0 && input.Name != "Alt") modifiers.Add(T("Alt"));
            if ((mask & 1) != 0 && input.Name != "Shift") modifiers.Add(T("Shift"));
            if ((mask & 8) != 0 && input.Name != "Meta") modifiers.Add(T("Meta"));
            modifiers.Add(label);
            return new(kind, code, input.Direction, (mask & 1) != 0, (mask & 2) != 0,
                (mask & 4) != 0, (mask & 8) != 0, string.Join("+", modifiers),
                ControllerGlyphCatalog.Path(glyphs, kind, code, input.Direction));
        }

        /// <summary>Uses the active keyboard's character for a physical letter, preserving native labels for named keys.</summary>
        private static string KeyboardLabel(GodotInputBinding input)
        {
            if (input.Physical == 0 || input.Name.Length != 1 || Keyboard.current is not { } keyboard) return input.Name;
            string? current = GodotInputCatalog.Resolve(input, keyboard)?.displayName;
            return current?.Length == 1 ? current.ToUpperInvariant() : input.Name;
        }

        /// <summary>Resolves a forced style, a console platform, and finally the active hardware identity.</summary>
        private ControllerGlyphSet GlyphSetFor(bool pad)
        {
            if (!pad || Style == ControllerGlyphStyle.Keyboard) return ControllerGlyphSet.None;
            return ControllerGlyphCatalog.ForcedSet(Style) ?? PlatformGlyphSet() ?? DetectActiveSet();
        }

        /// <summary>Identifies console players by Unity's platform names even in an Editor without their modules.</summary>
        private static ControllerGlyphSet? PlatformGlyphSet() => Application.platform.ToString() switch
        {
            "GameCoreXboxOne" or "GameCoreXboxSeries" or "XboxOne" => ControllerGlyphSet.XboxSeries,
            "PS5" => ControllerGlyphSet.PS5,
            "Switch2" => ControllerGlyphSet.Switch2,
            _ => null
        };

        /// <summary>Chooses text labels with the same device identity precedence as the glyph path.</summary>
        private PromptControllerFamily Family()
        {
            var set = ControllerGlyphCatalog.ForcedSet(Style) ?? PlatformGlyphSet() ?? DetectActiveSet();
            return set != ControllerGlyphSet.None ? ControllerGlyphCatalog.FamilyOf(set) :
                DetectFamily(_activePad == null ? "" : DeviceIdentity(_activePad));
        }

        /// <summary>Combines the driver's product name and Unity's inferred controller layout.</summary>
        private static string DeviceIdentity(Gamepad pad) =>
            string.Join(" ", pad.description.manufacturer, pad.description.product, pad.displayName, pad.layout);

        /// <summary>Prefers USB IDs reported by a HID layout, falling back to its product and layout names.</summary>
        private ControllerGlyphSet DetectActiveSet()
        {
            if (_activePad == null) return ControllerGlyphSet.None;
            int vendor = 0, product = 0;
            string capabilities = _activePad.description.capabilities;
            if (!string.IsNullOrEmpty(capabilities))
            {
                try
                {
                    using var document = JsonDocument.Parse(capabilities);
                    if (document.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        vendor = DeviceId(document.RootElement, "vendorId");
                        product = DeviceId(document.RootElement, "productId");
                    }
                }
                catch (JsonException) { /* A device with no readable capabilities still has a layout name. */ }
            }
            return ControllerGlyphCatalog.Detect(DeviceIdentity(_activePad), vendor, product);
        }

        /// <summary>Reads either spelling of driver USB ID without treating missing metadata as a match.</summary>
        private static int DeviceId(JsonElement capabilities, string name) =>
            capabilities.TryGetProperty(name, out var id) ? ControllerGlyphCatalog.ParseId(id.ToString()) : 0;

        /// <summary>Returns the current locale text or the original source label.</summary>
        private static string Translate(string source) => LocaleService.Instance?.Translate(source) ?? source;

        /// <summary>Maps recognized reported identities, leaving unknown pads with neutral position labels.</summary>
        public static PromptControllerFamily DetectFamily(string identity)
        {
            string name = identity.ToLowerInvariant();
            if (name.Contains("playstation") || name.Contains("dualshock") || name.Contains("dualsense") || name.Contains("sony") || name.Contains("ps4") || name.Contains("ps5")) return PromptControllerFamily.PlayStation;
            if (name.Contains("nintendo") || name.Contains("switch") || name.Contains("joy-con")) return PromptControllerFamily.Nintendo;
            if (name.Contains("xbox") || name.Contains("xinput") || name.Contains("microsoft")) return PromptControllerFamily.Xbox;
            return PromptControllerFamily.Unknown;
        }

        /// <summary>Names physical positions without changing the button's gameplay assignment.</summary>
        public static string ButtonLabel(int code, PromptControllerFamily family)
        {
            if (code < 4 && code >= 0) return family switch {
                PromptControllerFamily.Xbox => new[] { "A", "B", "X", "Y" }[code],
                PromptControllerFamily.PlayStation => new[] { "Cross", "Circle", "Square", "Triangle" }[code],
                PromptControllerFamily.Nintendo => new[] { "B", "A", "Y", "X" }[code],
                _ => new[] { "South face", "East face", "West face", "North face" }[code] };
            return (JoyButton)code switch {
                JoyButton.Back => family == PromptControllerFamily.PlayStation ? "Create / Share" : family == PromptControllerFamily.Nintendo ? "Minus" : "Back / View",
                JoyButton.Start => family == PromptControllerFamily.PlayStation ? "Options" : family == PromptControllerFamily.Nintendo ? "Plus" : "Start / Menu",
                JoyButton.Guide => "Guide", JoyButton.LeftStick => "Left stick press", JoyButton.RightStick => "Right stick press",
                JoyButton.LeftShoulder => family == PromptControllerFamily.PlayStation ? "L1" : family == PromptControllerFamily.Nintendo ? "L" : family == PromptControllerFamily.Xbox ? "LB" : "Left shoulder",
                JoyButton.RightShoulder => family == PromptControllerFamily.PlayStation ? "R1" : family == PromptControllerFamily.Nintendo ? "R" : family == PromptControllerFamily.Xbox ? "RB" : "Right shoulder",
                JoyButton.DpadUp => "D-pad up", JoyButton.DpadDown => "D-pad down", JoyButton.DpadLeft => "D-pad left", JoyButton.DpadRight => "D-pad right",
                _ => $"Button {code}" };
        }

        /// <summary>Names signed stick directions and controller-family trigger positions.</summary>
        private static string AxisLabel(JoyAxis axis, float direction, PromptControllerFamily family) => axis switch {
            JoyAxis.LeftX => direction < 0 ? "Left stick left" : "Left stick right",
            JoyAxis.LeftY => direction < 0 ? "Left stick up" : "Left stick down",
            JoyAxis.RightX => direction < 0 ? "Right stick left" : "Right stick right",
            JoyAxis.RightY => direction < 0 ? "Right stick up" : "Right stick down",
            JoyAxis.TriggerLeft => family == PromptControllerFamily.PlayStation ? "L2" : family == PromptControllerFamily.Nintendo ? "ZL" : family == PromptControllerFamily.Xbox ? "LT" : "Left trigger",
            JoyAxis.TriggerRight => family == PromptControllerFamily.PlayStation ? "R2" : family == PromptControllerFamily.Nintendo ? "ZR" : family == PromptControllerFamily.Xbox ? "RT" : "Right trigger",
            _ => $"Axis {(int)axis} {direction:+0;-0;0}" };

        /// <summary>Localizes labels and short direction combinations with English fallback.</summary>
        private static string T(string source)
        {
            string translated = Translate(source);
            if (translated != source) return translated;
            // Stick and wheel labels are short combinations of independently localized terms.
            foreach (string stem in new[] { "Left stick", "Right stick", "Wheel", "D-pad" })
                if (source.StartsWith(stem + " ", StringComparison.Ordinal))
                {
                    string suffix = source.Substring(stem.Length + 1);
                    suffix = char.ToUpperInvariant(suffix[0]) + suffix.Substring(1);
                    return Translate(stem) + " " + Translate(suffix);
                }
            return source;
        }
        /// <summary>Provides user-facing action titles for the compatibility banner.</summary>
        private static string ActionLabel(string action) => T(action switch {
            "ui_up" => "Up", "ui_down" => "Down", "ui_left" => "Left", "ui_right" => "Right",
            "ui_accept" => "Select", "ui_cancel" => "Back", "escape" => "Pause", "jump" => "Jump",
            "home_start" => "Select", "story_advance" => "Advance", "story_skip" or "cinematic_skip" or "cinematic_skip_back" or "deployment_skip" => "Skip",
            "iso_primary_attack" or "world_attack" => "Attack", "iso_special_ability" => "Ability",
            "iso_dash" => "Dash", "iso_pause" => "Pause", "iso_interact" or "world_interact" => "Interact",
            "world_map" => "Map", "squad_next" or "world_swap" => "Switch Operative", "squad_previous" => "Previous operative",
            "world_zoom_in" => "Zoom in", "world_zoom_out" => "Zoom out", "world_run" => "Run",
            "iso_move_left" or "world_left" => "Left", "iso_move_right" or "world_right" => "Right",
            "iso_move_up" or "world_up" => "Up", "iso_move_down" or "world_down" => "Down",
            "world_bike" => "Bike", "world_dodge" => "Dodge", "world_defend" => "Guard",
            "attack" => "Attack", "karate" => "Ability", "dash" => "Dash", "left" => "Left", "right" => "Right", _ => action });
    }
}
