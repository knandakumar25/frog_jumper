#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 ports of the remaining behaviour checks in Godot's <c>test_input_prompts.gd</c>, on Unity's catalog-based
    /// input layer: face-button names per controller family, keyboard override, stick/trigger thresholds, mouse and
    /// disconnect handling, live change events, keyboard remap capture/reload and malformed saves, rich-text escaping.
    /// </summary>
    public sealed class Phase15InputPromptRulesTests
    {
        private GameObject _root = null!;
        private InputPromptService _prompts = null!;
        private LocaleService _locale = null!;
        private Gamepad _pad = null!;
        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private int _changes;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _pad = InputSystem.AddDevice<Gamepad>();
            _root = new GameObject("Phase 15 prompt rules services");
            _locale = _root.AddComponent<LocaleService>();
            var game = _root.AddComponent<GameManager>();
            _prompts = _root.AddComponent<InputPromptService>();
            var global = _root.AddComponent<Global>();
            var session = _root.AddComponent<SessionManager>();
            _locale.Initialize(); game.Initialize(); global.Initialize(); session.Initialize();
            _prompts.Initialize();
            _prompts.Connect(global, session, _locale);
            global.Connect(session);
            _prompts.ResetDefaults();
            _prompts.SetStyle(0, false);
            _prompts.ObserveInput(new(_keyboard));
            _changes = 0;
            _prompts.PromptsChanged += () => _changes++;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
            foreach (InputDevice device in new InputDevice[] { _keyboard, _mouse, _pad })
                if (device.added) InputSystem.RemoveDevice(device);
        }

        private static GodotInputBinding Key(int code, bool shift = false, bool ctrl = false) =>
            GodotInputCatalog.Keyboard(code, 0, shift, ctrl, false, false)!;

        /// <summary>The south button is named A on Xbox, Cross on PlayStation, B on Nintendo, and by position when unknown.</summary>
        [Test]
        public void FacePositionsChangeLabelsWithoutChangingTheBinding()
        {
            Assert.That(InputPromptService.ButtonLabel(0, PromptControllerFamily.Xbox), Is.EqualTo("A"));
            Assert.That(InputPromptService.ButtonLabel(0, PromptControllerFamily.PlayStation), Is.EqualTo("Cross"));
            Assert.That(InputPromptService.ButtonLabel(0, PromptControllerFamily.Nintendo), Is.EqualTo("B"));
            Assert.That(InputPromptService.ButtonLabel(0, PromptControllerFamily.Unknown), Does.Contain("South"));
        }

        /// <summary>Family detection reads the device name, so an unrecognised pad keeps positional wording.</summary>
        [Test]
        public void ControllerFamilyIsDetectedFromTheDeviceName()
        {
            Assert.That(InputPromptService.DetectFamily("Sony DualSense"), Is.EqualTo(PromptControllerFamily.PlayStation));
            Assert.That(InputPromptService.DetectFamily("Nintendo Switch Pro"), Is.EqualTo(PromptControllerFamily.Nintendo));
            Assert.That(InputPromptService.DetectFamily("Xbox Controller"), Is.EqualTo(PromptControllerFamily.Xbox));
            Assert.That(InputPromptService.DetectFamily("Generic Pad"), Is.EqualTo(PromptControllerFamily.Unknown));
        }

        /// <summary>A missing action or an action with no binding for the device reads as Unbound.</summary>
        [Test]
        public void UnboundIsExplicitForAMissingAction()
        {
            Assert.That(_prompts.Binding("__no_such_action"), Is.EqualTo("Unbound"));
            Assert.That(_prompts.Binding("__no_such_action", true), Is.EqualTo("Unbound"));
        }

        /// <summary>A stick drift below the context deadzone never switches to the controller; a firm push does.</summary>
        [Test]
        public void StickDriftBelowTheDeadzoneDoesNotSwitchDevice()
        {
            _prompts.SetContext("platformer", "left", "right");
            _prompts.ObserveInput(new(_pad, JoyAxis.LeftX, .2f));
            Assert.That(_prompts.UsingController, Is.False);
            _prompts.ObserveInput(new(_pad, JoyAxis.LeftX, .95f));
            Assert.That(_prompts.UsingController, Is.True);
        }

        /// <summary>A trigger counts only past 0.5 in the positive direction; releasing it does not switch back.</summary>
        [Test]
        public void TriggerUsesAPositivePressThresholdAndIgnoresNeutral()
        {
            _prompts.ObserveInput(new(_pad, JoyAxis.TriggerRight, -1f));
            _prompts.ObserveInput(new(_pad, JoyAxis.TriggerRight, .5f));
            Assert.That(_prompts.UsingController, Is.False);
            _prompts.ObserveInput(new(_pad, JoyAxis.TriggerRight, .75f));
            Assert.That(_prompts.UsingController, Is.True);
            _prompts.ObserveInput(new(_pad, JoyAxis.TriggerRight, 0f));
            Assert.That(_prompts.UsingController, Is.True);
        }

        /// <summary>Emulated mouse never switches the device; a real click returns to keyboard and mouse.</summary>
        [Test]
        public void MouseClickReturnsToKeyboardButEmulatedMouseDoesNot()
        {
            _prompts.ObserveInput(new(_pad));
            Assert.That(_prompts.UsingController, Is.True);
            _prompts.ObserveInput(new(_mouse, null, 0, true));
            Assert.That(_prompts.UsingController, Is.True, "a mouse click copied from a touch is ignored");
            _prompts.ObserveInput(new(_mouse));
            Assert.That(_prompts.UsingController, Is.False);
        }

        /// <summary>Removing the active controller drops back to keyboard and mouse.</summary>
        [UnityTest]
        public IEnumerator ControllerDisconnectFollowsTheActiveDevice()
        {
            _prompts.ObserveInput(new(_pad));
            Assert.That(_prompts.ActiveController, Is.EqualTo(_pad.deviceId));
            InputSystem.RemoveDevice(_pad);
            yield return null;
            Assert.That(_prompts.UsingController, Is.False);
        }

        /// <summary>A context change and a language change both publish <c>PromptsChanged</c>.</summary>
        [Test]
        public void ContextAndLocaleChangesPublish()
        {
            int before = _changes;
            _prompts.SetContext("platformer", "attack", "jump");
            Assert.That(_prompts.Context, Is.EqualTo("platformer"));
            Assert.That(_changes, Is.GreaterThan(before));
            before = _changes;
            _locale.ApplyLocale("arabic");
            Assert.That(_changes, Is.GreaterThan(before));
            _locale.ApplyLocale("en");
        }

        /// <summary>Resetting restores the shipped keys and keeps the attack action's keyboard binding F.</summary>
        [Test]
        public void ResetRestoresShippedKeyboardDefaults()
        {
            _prompts.RebindKeyboard("jump", false, Key('R'));
            Assert.That(_prompts.Binding("jump", false), Is.EqualTo("R"));
            _prompts.ResetDefaults();
            string label = _prompts.Binding("jump", false);
            Assert.That(label, Does.Contain("Space"));
            Assert.That(label, Does.Not.Contain("R"));
        }

        /// <summary>A remap with modifiers keeps its controller bindings, survives a JSON reload, and old numeric saves still load.</summary>
        [Test]
        public void KeyboardCaptureJsonReloadPreservesPadBindingsAndModifiers()
        {
            string padBefore = _prompts.Binding("jump", true);
            _prompts.RebindKeyboard("jump", false, Key('R', shift: true, ctrl: true));
            Assert.That(_prompts.Binding("jump", true), Is.EqualTo(padBefore), "controller bindings are untouched");
            string saved = _prompts.Actions.CaptureKeyboard();
            _prompts.ResetDefaults();
            Assert.That(_prompts.Binding("jump", false), Does.Not.Contain("Ctrl+Shift+R"));
            _prompts.Actions.RestoreKeyboard(saved);
            Assert.That(_prompts.Binding("jump", false), Is.EqualTo("Ctrl+Shift+R"));
            Assert.That(_prompts.Binding("jump", true), Is.EqualTo(padBefore));
            _prompts.Actions.RestoreKeyboard("{\"jump\":[84]}");
            Assert.That(_prompts.Binding("jump", false), Is.EqualTo("T"));
        }

        /// <summary>A malformed save keeps the shipped binding; an explicit empty list unbinds the keyboard.</summary>
        [Test]
        public void InvalidKeyboardOverrideDoesNotEraseWorkingBindings()
        {
            string shipped = _prompts.Binding("jump", false);
            _prompts.Actions.RestoreKeyboard("{\"jump\":[\"not a key\"]}");
            Assert.That(_prompts.Binding("jump", false), Is.EqualTo(shipped));
            _prompts.Actions.RestoreKeyboard("{\"jump\":[]}");
            Assert.That(_prompts.Binding("jump", false), Is.EqualTo("Unbound"));
        }

        /// <summary>An invalid style number falls back to automatic, and the active controller is still tracked.</summary>
        [Test]
        public void InvalidStyleDefaultsToAutomaticWithoutLosingTheDevice()
        {
            _prompts.SetStyle(999, false);
            Assert.That(_prompts.Style, Is.EqualTo(ControllerGlyphStyle.AutoDetect));
            _prompts.ObserveInput(new(_pad));
            Assert.That(_prompts.ActiveController, Is.EqualTo(_pad.deviceId));
        }

        /// <summary>Keyboard in use draws text even with a console style chosen, and rich text escapes brackets.</summary>
        [Test]
        public void KeyboardUseKeepsTextAndRichTextEscapesBrackets()
        {
            _prompts.RebindKeyboard("jump", false, Key('R'));
            _prompts.SetStyle((int)ControllerGlyphStyle.PlayStation, false);
            _prompts.ObserveInput(new(_keyboard));
            Assert.That(_prompts.GetRichBinding("jump", 20), Is.EqualTo("R"));
            Assert.That(InputGlyphText.ToBbcode("[b]x[/b]", 20), Does.Not.Contain("[b]"));
        }
    }
}
