using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static AxiomForce.FrontEndMenuWidgets;

namespace AxiomForce
{
    /// <summary>Owns staged menu settings, the input binding editor, and live instruction prompts.</summary>
    public sealed class FrontEndMenuSettings : MonoBehaviour
    {
        private const string Settings = "SettingsPopup";
        private const string Controls = "KeybindingsPopup";
        private const string Remap = "KeyDetectModal";
        private const string Box = FrontEndMainMenu.Box;
        private const string Actions = FrontEndMainMenu.Actions;
        private const string Options = Settings + Box + "AudioOptions/VBoxContainer/";
        private const string Instructions = "InstructionsPopup" + Box + "ScrollContainer/MarginContainer/ContentContainer/";
        private const int Special = 1 << 22;
        private static readonly string[] DisplayModes = { "Fullscreen", "Windowed Fullscreen", "Windowed" };
        private static readonly (string Action, string Key)[] RebindActions =
            { ("left", "Move Left"), ("right", "Move Right"), ("jump", "Jump"), ("escape", "Pause Game") };
        private static readonly (string Name, ControllerGlyphStyle Value)[] Styles =
        {
            ("Automatic", ControllerGlyphStyle.AutoDetect), ("Xbox 360", ControllerGlyphStyle.Xbox360),
            ("Xbox One", ControllerGlyphStyle.XboxOne), ("Xbox Series X|S", ControllerGlyphStyle.Xbox),
            ("PlayStation 5", ControllerGlyphStyle.PlayStation), ("Nintendo Switch 2", ControllerGlyphStyle.NintendoSwitch),
            ("Keyboard", ControllerGlyphStyle.Keyboard),
        };

        private FrontEndMainMenu _menu;
        private Slider _volume;
        private TMP_Dropdown _language, _display;
        private Transform _remapRows;
        private Button _accept;
        private TMP_Text _volumeLabel, _captureTitle, _detected;
        private LocaleCatalog.Language[] _languages;
        private string _action, _actionName;
        private GodotInputBinding _proposed;
        private int _openedFrame;

        /// <summary>Connects the converted settings and keyboard controls to the applied service state.</summary>
        internal void Initialize(FrontEndMainMenu menu)
        {
            _menu = menu;
            _volume = menu.Node(Options + "MasterSlider")?.GetComponent<Slider>();
            _volumeLabel = menu.GetText(Options + "VolumeLabel");
            _language = menu.Node(Options + "LanguageDropdown")?.GetComponent<TMP_Dropdown>();
            _display = menu.Node(Options + "DisplayDropdown")?.GetComponent<TMP_Dropdown>();
            _remapRows = menu.Node(Controls + Box + "ScrollContainer/RowsContainer");
            _captureTitle = menu.GetText(Remap + Box + "PromptLabel");
            _detected = menu.GetText(Remap + Box + "DetectedKeyLabel");
            menu.Wire(Settings + Actions + "ApplyButton", Apply);
            menu.Wire(Options + "ControlsButton", OpenControls);
            menu.Wire(Settings + Actions + "CloseButton", menu.Close);
            menu.Wire(Controls + Actions + "CloseKeybindingsButton", CloseControls);
            menu.Wire(Controls + Actions + "ResetDefaultsButton", ResetBindings);
            _accept = menu.Wire(Remap + Actions + "AcceptButton", ApplyBinding);
            menu.Wire(Remap + Actions + "CancelButton", CloseCapture);
            if (_volume != null) _volume.onValueChanged.AddListener(RefreshVolume);
            _languages = LocaleCatalog.All.OrderBy(language => language.Key != "english")
                .ThenBy(language => language.DisplayName, StringComparer.Ordinal).ToArray();
        }

        /// <summary>Stages the current applied values and opens settings with focus on Apply.</summary>
        internal void OpenSettings()
        {
            _volume?.SetValueWithoutNotify(GodotAudio.MasterVolumeLinear);
            SetDropdown(_language, _languages.Select(language => ArabicShaper.Shape(language.DisplayName, reverseArabicRuns: true)).ToArray(),
                Array.FindIndex(_languages, language => language.Key == LocaleService.Instance?.Language.Key));
            SetDropdown(_display, DisplayModes.Select(Translate).ToArray(), Array.IndexOf(DisplayModes, Global.Instance?.CurrentDisplayMode));
            RefreshVolume(_volume?.value ?? GodotAudio.MasterVolumeLinear);
            _menu.Open(Settings, Actions + "ApplyButton");
        }

        /// <summary>Translates dynamic settings text, preserving the staged choice when options are repopulated.</summary>
        internal void RefreshLocale()
        {
            int current = _display?.value ?? 1;
            SetDropdown(_display, DisplayModes.Select(Translate).ToArray(), current);
            RefreshVolume(_volume?.value ?? GodotAudio.MasterVolumeLinear);
            if (_menu.CurrentPanel == Controls) BuildBindings();
            if (_menu.CurrentPanel == Remap) RefreshCapture();
        }

        /// <summary>Applies audio and locale in place and saves display through the account contract.</summary>
        private void Apply()
        {
            if (_volume != null) GodotAudio.MasterVolumeLinear = _volume.value;
            if (_display != null) Global.Instance?.ApplyDisplayMode(DisplayModes[_display.value]);
            if (_language != null && _languages.Length > 0) LocaleService.Instance?.ApplyLocale(_languages[_language.value].Key);
            _menu.Close();
        }

        /// <summary>Populates a dropdown without invoking its user-edit listener.</summary>
        private static void SetDropdown(TMP_Dropdown dropdown, string[] labels, int current)
        {
            if (dropdown == null) return;
            dropdown.ClearOptions();
            dropdown.AddOptions(labels.ToList());
            dropdown.SetValueWithoutNotify(Mathf.Clamp(current, 0, Mathf.Max(0, labels.Length - 1)));
            dropdown.RefreshShownValue();
        }

        /// <summary>Updates the staged volume's localized value readout.</summary>
        private void RefreshVolume(float value)
        {
            if (_volumeLabel != null) _volumeLabel.text = $"{Translate("Volume")}   [ {Mathf.RoundToInt(value * 100)}% ]";
        }

        /// <summary>Opens the controls page and brings its reference Close action into focus.</summary>
        private void OpenControls()
        {
            BuildBindings();
            _menu.Open(Controls, Actions + "CloseKeybindingsButton");
        }

        /// <summary>Restores the Settings panel with pending choices intact.</summary>
        private void CloseControls()
        {
            _menu.Open(Settings, Box + "AudioOptions/VBoxContainer/ControlsButton");
        }

        /// <summary>Gives nested settings panels first refusal on Back.</summary>
        internal bool TryBack()
        {
            if (_menu.CurrentPanel == Controls) { CloseControls(); return true; }
            if (_menu.CurrentPanel == Remap) { CloseCapture(); return true; }
            return false;
        }

        /// <summary>Lists the reference's four remappable actions and the canonical prompt style values.</summary>
        private void BuildBindings()
        {
            if (_remapRows == null) return;
            Clear(_remapRows);
            var prompts = InputPromptService.Instance;
            foreach (var (action, key) in RebindActions)
            {
                string display = prompts?.Binding(action, false) ?? Translate("Unbound");
                var row = Row(_remapRows, action, 16, TextAnchor.MiddleLeft);
                var name = Label(row.transform, "Action", Translate(key), 16, Cyan, font: "Orbitron-VariableFont.ttf");
                var binding = Label(row.transform, "Binding", $"[ {display} ]", 18, Color.white, TextAlignmentOptions.Midline);
                name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                binding.gameObject.AddComponent<LayoutElement>().minWidth = 240f;
                Button(row.transform, "Rebind", Translate("Rebind"), () => OpenCapture(action, key), 120f, 44f, warning: true);
            }
            if (_display == null) return;
            var styleRow = Row(_remapRows, "PromptStyle", 16, TextAnchor.MiddleLeft);
            var title = Label(styleRow.transform, "Title", Translate("Input prompt style"), 18, Color.white);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var dropdown = Instantiate(_display, styleRow.transform);
            dropdown.name = "StyleDropdown";
            dropdown.gameObject.SetActive(true);
            var size = dropdown.TryGetComponent<LayoutElement>(out var existingSize) ? existingSize : dropdown.gameObject.AddComponent<LayoutElement>();
            size.minWidth = 240f;
            size.minHeight = 44f;
            int current = Array.FindIndex(Styles, item => item.Value == (prompts?.Style ?? ControllerGlyphStyle.AutoDetect));
            SetDropdown(dropdown, Styles.Select(item => Translate(item.Name)).ToArray(), current);
            dropdown.onValueChanged.AddListener(index => prompts?.SetStyle((int)Styles[index].Value));
        }

        /// <summary>Restores captured project defaults and persists them for the signed-in account.</summary>
        private void ResetBindings()
        {
            InputPromptService.Instance?.ResetDefaults(persist: true);
            BuildBindings();
        }

        /// <summary>Starts a new key capture after the menu event that opened the dialog.</summary>
        private void OpenCapture(string action, string name)
        {
            _action = action;
            _actionName = name;
            _proposed = null;
            _openedFrame = Time.frameCount;
            RefreshCapture();
            _menu.Open(Remap, Actions + "CancelButton");
        }

        /// <summary>Consumes the next supported key press before menu navigation sees that event.</summary>
        internal bool CaptureKey()
        {
            if (_menu.CurrentPanel != Remap || Time.frameCount == _openedFrame || Keyboard.current == null) return false;
            var keyboard = Keyboard.current;
            foreach (var key in keyboard.allKeys)
            {
                if (!key.wasPressedThisFrame) continue;
                int physical = PhysicalCode(key.keyCode);
                if (physical == 0) continue;
                int modifiers = GodotInputCatalog.Modifiers(keyboard);
                _proposed = GodotInputCatalog.Keyboard(physical, 0, (modifiers & 1) != 0, (modifiers & 2) != 0,
                    (modifiers & 4) != 0, (modifiers & 8) != 0);
                RefreshCapture();
                if (_proposed != null) _menu.Focus(_accept);
                return true;
            }
            return false;
        }

        /// <summary>Maps Input System key positions to the existing engine-neutral persisted Godot codes.</summary>
        private static int PhysicalCode(Key key)
        {
            if (key is >= Key.A and <= Key.Z) return 'A' + (int)key - (int)Key.A;
            if (key is >= Key.Digit1 and <= Key.Digit9) return '1' + (int)key - (int)Key.Digit1;
            if (key is >= Key.Numpad0 and <= Key.Numpad9) return Special + 134 + (int)key - (int)Key.Numpad0;
            if (key is >= Key.F1 and <= Key.F12) return Special + 28 + (int)key - (int)Key.F1;
            return key switch
            {
                Key.Digit0 => '0', Key.Space => ' ', Key.Minus => '-', Key.Equals => '=', Key.LeftBracket => '[',
                Key.RightBracket => ']', Key.Backslash => '\\', Key.Semicolon => ';', Key.Quote => '\'', Key.Backquote => '`',
                Key.Comma => ',', Key.Period => '.', Key.Slash => '/', Key.Escape => Special + 1, Key.Tab => Special + 2,
                Key.Backspace => Special + 4, Key.Enter => Special + 5, Key.NumpadEnter => Special + 6,
                Key.Insert => Special + 7, Key.Delete => Special + 8, Key.Pause => Special + 9, Key.PrintScreen => Special + 10,
                Key.Home => Special + 13, Key.End => Special + 14, Key.LeftArrow => Special + 15, Key.UpArrow => Special + 16,
                Key.RightArrow => Special + 17, Key.DownArrow => Special + 18, Key.PageUp => Special + 19, Key.PageDown => Special + 20,
                Key.LeftShift or Key.RightShift => Special + 21, Key.LeftCtrl or Key.RightCtrl => Special + 22,
                Key.LeftMeta or Key.RightMeta => Special + 23, Key.LeftAlt or Key.RightAlt => Special + 24,
                Key.CapsLock => Special + 25, Key.NumLock => Special + 26, Key.ScrollLock => Special + 27,
                Key.ContextMenu => Special + 66, Key.NumpadMultiply => Special + 129, Key.NumpadDivide => Special + 130,
                Key.NumpadMinus => Special + 131, Key.NumpadPlus => Special + 132, Key.NumpadPeriod => Special + 133,
                _ => 0,
            };
        }

        /// <summary>Displays the active remap action and a proposed key without committing it.</summary>
        private void RefreshCapture()
        {
            if (_captureTitle != null) _captureTitle.text = $"{Translate("PRESS ANY KEY TO REBIND")} [{Translate(_actionName)}]...";
            if (_detected != null) _detected.text = _proposed == null ? $"[ {Translate("AWAITING KEY INPUT...")} ]"
                : $"{Translate("PROPOSED KEY")}: [ {_proposed.Name} ]";
            if (_accept != null) _accept.interactable = _proposed != null;
        }

        /// <summary>Commits the current proposal through Phase 7's account-aware binding API.</summary>
        private void ApplyBinding()
        {
            if (_proposed == null) return;
            InputPromptService.Instance?.RebindKeyboard(_action, persist: true, _proposed);
            CloseCapture();
        }

        /// <summary>Discards capture state and returns to the rebuilt controls page.</summary>
        private void CloseCapture()
        {
            _proposed = null;
            OpenControls();
        }

        /// <summary>Refreshes the instructions' move, jump, and pause bindings for the active device.</summary>
        internal void RefreshInstructions()
        {
            var prompts = InputPromptService.Instance;
            if (prompts == null) return;
            string Binding(string action) => prompts.MarkedBinding(action);
            Instruction("ControlMove", $"{Translate("Move")}: {Translate("Left")} [ {Binding("left")} ]  |  {Translate("Right")} [ {Binding("right")} ]");
            Instruction("ControlJump", $"{Translate("Jump")}: [ {Binding("jump")} ]");
            Instruction("ControlPause", $"{Translate("Pause")}: [ {Binding("escape")} ]");
        }

        /// <summary>Uses the existing translated direction to align instructions and their inline glyphs.</summary>
        private void Instruction(string name, string text)
        {
            var label = _menu.GetText(Instructions + name);
            if (label == null) return;
            label.alignment = LocaleService.Instance?.Language.Rtl == true ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            var ink = label.color;
            ink.a = 1f;
            SetPrompt(label, text, ink, Mathf.RoundToInt(label.fontSize + 4f));
        }
    }
}
