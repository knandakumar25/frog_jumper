using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>Drives Unity's real Input System event path against the Boot services and shipping touch prefab.</summary>
    public sealed class Phase7InputTests
    {
        private GameObject _root = null!;
        private InputPromptService _prompts = null!;
        private LocaleService _locale = null!;
        private GameManager _game = null!;
        private Keyboard _keyboard = null!;
        private Gamepad _pad = null!;
        private Gamepad _otherPad = null!;
        private Mouse _mouse = null!;
        private Touchscreen _screen = null!;

        /// <summary>Registers deterministic devices and the runtime service without contacting the accounts backend.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();
            _otherPad = InputSystem.AddDevice<Gamepad>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _screen = InputSystem.AddDevice<Touchscreen>();
            _root = new GameObject("Phase 7 services");
            _locale = _root.AddComponent<LocaleService>();
            _game = _root.AddComponent<GameManager>();
            _prompts = _root.AddComponent<InputPromptService>();
            var global = _root.AddComponent<Global>();
            var session = _root.AddComponent<SessionManager>();
            _locale.Initialize();
            _game.Initialize();
            global.Initialize();
            session.Initialize();
            _prompts.Initialize();
            _prompts.Connect(global, session, _locale);
            global.Connect(session);
            yield return null;
        }

        /// <summary>Clears all virtual devices and scene bindings after each test.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
            foreach (InputDevice device in new InputDevice[] { _keyboard, _pad, _otherPad, _mouse, _screen })
                if (device.added) InputSystem.RemoveDevice(device);
        }

        /// <summary>Checks signed raw axes, inclusive boundaries, distinct thresholds and all-pad aggregation.</summary>
        [UnityTest]
        public IEnumerator DeadzonesAndConnectedDevices()
        {
            var actions = _prompts.Actions;
            Pad(_pad, -.199f);
            Assert.That(actions.IsHeld("world_left"), Is.False);
            Pad(_pad, -.2f);
            Assert.That(actions.IsHeld("world_left"), Is.True);
            Assert.That(actions.Strength("world_left"), Is.Zero);
            Assert.That(actions.IsHeld("iso_move_left"), Is.False);
            Pad(_pad, -.25f);
            Assert.That(actions.IsHeld("iso_move_left"), Is.True);
            Assert.That(actions.IsHeld("left"), Is.False);
            Pad(_pad, -.5f);
            Assert.That(actions.IsHeld("left"), Is.True);
            Assert.That(actions.Strength("left"), Is.Zero);
            Pad(_otherPad, -.75f);
            Assert.That(actions.Strength("left"), Is.EqualTo(.5f).Within(.001f));
            Assert.That(InputSystem.actions.FindAction("left").ReadValue<float>(), Is.EqualTo(.5f).Within(.001f));
            Pad(_pad, .75f);
            Assert.That(actions.IsHeld("left") && actions.IsHeld("right"), Is.True);
            InputSystem.RemoveDevice(_otherPad);
            Assert.That(actions.IsHeld("left"), Is.False);
            Assert.That(actions.IsHeld("right"), Is.True);
            yield return null;
        }

        /// <summary>Checks modifier precedence and both edges when a key is tapped within one input update.</summary>
        [UnityTest]
        public IEnumerator ShiftTabAndFastTransitions()
        {
            var actions = _prompts.Actions;
            KeyState(Key.Tab);
            Assert.That(actions.IsHeld("squad_next"), Is.True);
            Assert.That(actions.IsHeld("squad_previous"), Is.False);
            yield return null;
            KeyState(Key.Tab, Key.LeftShift, Key.F);
            Assert.That(actions.IsHeld("squad_next"), Is.False);
            Assert.That(actions.WasReleased("squad_next"), Is.True);
            Assert.That(actions.WasPressed("squad_previous"), Is.True);
            Assert.That(actions.IsHeld("attack"), Is.True);
            yield return null;
            Assert.That(actions.WasPressed("squad_previous"), Is.False);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            Assert.That(actions.WasPressed("jump") && actions.WasReleased("jump"), Is.True);
            Assert.That(actions.IsHeld("jump"), Is.False);
        }

        /// <summary>Verifies the prompt thresholds, cursor policy, family forcing and active-pad fallback.</summary>
        [UnityTest]
        public IEnumerator DeliberateDeviceChanges()
        {
            _prompts.SetContext("platformer", "left");
            Assert.That(Cursor.visible, Is.False);
            Pad(_pad, -.5f);
            Assert.That(_prompts.UsingController, Is.False);
            Pad(_pad, -.51f);
            Assert.That(_prompts.ActiveController, Is.EqualTo(_pad.deviceId));
            _prompts.SetStyle((int)ControllerGlyphStyle.PlayStation, false);
            Assert.That(_prompts.Tokens("ui_accept")[0].GlyphPath, Does.Contain("/ps5/"));
            _prompts.SetStyle((int)ControllerGlyphStyle.Keyboard, false);
            Assert.That(_prompts.IsGamepad, Is.False);
            Assert.That(_prompts.Binding("ui_accept"), Is.EqualTo("Enter / Space"));
            Assert.That(_prompts.UsingController, Is.True);
            _prompts.SetStyle(0, false);
            _prompts.SetContext("world", "world_left");
            _prompts.ObserveInput(new(_keyboard));
            InputSystem.QueueStateEvent(_pad, new GamepadState { leftTrigger = .5f }.WithButton(GamepadButton.North));
            InputSystem.Update();
            Assert.That(_prompts.ActiveController, Is.EqualTo(_pad.deviceId));
            Assert.That(_prompts.UsingController, Is.True);
            Pad(_otherPad, -.4f);
            Assert.That(_prompts.ActiveController, Is.EqualTo(_pad.deviceId));
            Pad(_otherPad, -.401f);
            Assert.That(_prompts.ActiveController, Is.EqualTo(_otherPad.deviceId));
            _prompts.ObserveInput(new(_mouse, EmulatedMouse: true));
            Assert.That(_prompts.IsGamepad, Is.True);
            MouseDelta(new(3, 0));
            Assert.That(_prompts.IsGamepad, Is.True);
            MouseDelta(new(4, 0));
            Assert.That(_prompts.IsGamepad, Is.False);
            Assert.That(Cursor.visible, Is.True);
            Pad(_otherPad, -.7f);
            InputSystem.RemoveDevice(_otherPad);
            Assert.That(_prompts.ActiveController, Is.EqualTo(-1));
            Assert.That(_prompts.UsingController, Is.False);
            yield return null;
        }

        /// <summary>Checks EnhancedTouch ownership, hardware overlap, cancellation, pause and scene teardown.</summary>
        [UnityTest]
        public IEnumerator TouchAndHardwareShareAnActionWithoutFalseRelease()
        {
            var touch = TouchControls.Create(TouchLayout.Platformer, _root.transform);
            var metrics = new TouchScreenMetrics(new(1920, 1080), new Rect(0, 0, 1920, 1080), 0, ScreenOrientation.LandscapeLeft);
            touch.SetMetrics(metrics);
            var actions = _prompts.Actions;
            Assert.That(touch.Shown, Is.False);
            Finger(1, TouchPhase.Began, metrics, touch.Geometry.Buttons["jump"].center);
            Finger(2, TouchPhase.Began, metrics, touch.Geometry.Buttons["attack"].center);
            var centre = touch.Geometry.Joystick.center;
            Finger(3, TouchPhase.Began, metrics, centre);
            Finger(3, TouchPhase.Moved, metrics, centre + new Vector2(-.6f, -.8f) * touch.Geometry.Radius);
            Assert.That(touch.Shown && actions.IsHeld("jump") && actions.IsHeld("attack"), Is.True);
            Assert.That(actions.Strength("left"), Is.EqualTo(.6f).Within(.002f));
            var caption = touch.transform.Find("Surface/Touch_jump/Caption").GetComponent<TMP_Text>();
            string prompt = _prompts.GetContextText();
            _locale.ApplyLocale("es");
            Assert.That(caption.text, Is.EqualTo(_locale.Translate("Jump").ToUpperInvariant()).And.Not.EqualTo("JUMP"));
            Assert.That(_prompts.GetContextText(), Is.Not.EqualTo(prompt));
            Assert.That(actions.IsHeld("jump") && actions.IsHeld("attack"), Is.True);
            Finger(1, TouchPhase.Canceled, metrics, touch.Geometry.Buttons["jump"].center);
            Assert.That(actions.IsHeld("jump"), Is.False);
            Assert.That(actions.IsHeld("attack"), Is.True);
            yield return null;
            KeyState(Key.F);
            Assert.That(touch.Shown, Is.False);
            Assert.That(actions.IsHeld("left"), Is.False);
            Assert.That(actions.IsHeld("attack"), Is.True);
            Assert.That(actions.WasReleased("attack"), Is.False);
            KeyState();
            Assert.That(actions.WasReleased("attack"), Is.True);

            touch.TouchBegan(10, touch.Geometry.Buttons["jump"].center);
            _game.SetGameState(GameManager.State.Paused);
            Assert.That(touch.Shown || actions.IsHeld("jump"), Is.False);
            _game.SetGameState(GameManager.State.Gameplay);
            touch.TouchBegan(11, touch.Geometry.Buttons["jump"].center);
            touch.SendMessage("OnApplicationFocus", false);
            Assert.That(actions.IsHeld("jump"), Is.False);
            touch.TouchBegan(12, touch.Geometry.Buttons["jump"].center);
            touch.UseLayout(TouchLayout.World);
            Assert.That(actions.IsHeld("jump"), Is.False);
            touch.TouchBegan(13, touch.Geometry.Buttons["world_attack"].center);
            touch.SetMetrics(metrics with { Orientation = ScreenOrientation.LandscapeRight });
            Assert.That(actions.IsHeld("world_attack"), Is.False);
            touch.TouchBegan(14, touch.Geometry.Buttons["world_attack"].center);
            Object.Destroy(touch.gameObject);
            yield return null;
            Assert.That(actions.IsHeld("world_attack"), Is.False);
        }

        /// <summary>Changing the active cue language preserves the English clip, playback position, and game state.</summary>
        [UnityTest]
        public IEnumerator LiveSubtitleRefreshKeepsTheRecording()
        {
            var node = new GameObject("subtitle", typeof(RectTransform));
            node.transform.SetParent(_root.transform);
            var view = node.AddComponent<SubtitleBinding>();
            var audio = node.AddComponent<AudioSource>();
            var cue = EnglishSpeechCatalog.Get("m01.intro")!;
            audio.clip = AssetPaths.Load<AudioClip>(cue.AudioPath);
            Assert.That(audio.clip, Is.Not.Null);
            view.SetCue(cue.Id, cue.Text, cue.SubtitleKey);
            _game.SetGameState(GameManager.State.Gameplay);
            audio.Play();
            yield return null;
            audio.timeSamples = audio.clip.frequency / 3;
            var clip = audio.clip;
            int before = audio.timeSamples;
            double start = AudioSettings.dspTime;
            string english = node.GetComponent<TMP_Text>().text;
            _locale.ApplyLocale("he");
            Assert.That(node.GetComponent<TMP_Text>().text, Is.Not.EqualTo(english));
            Assert.That(node.GetComponent<TMP_Text>().text, Is.EqualTo(EnglishSpeechCatalog.Subtitle(cue)));
            Assert.That(node.GetComponent<TMP_Text>().isRightToLeftText, Is.True);
            Assert.That(audio.clip, Is.SameAs(clip));
            double elapsedSamples = (AudioSettings.dspTime - start) * clip.frequency;
            // The mixer advances on its own thread while Unity updates text and font fallbacks.
            AudioSettings.GetDSPBufferSize(out int buffer, out _);
            Assert.That(audio.timeSamples, Is.InRange(before, before + Mathf.CeilToInt((float)elapsedSamples) + buffer * 2));
            Assert.That(audio.isPlaying, Is.True);
            Assert.That(_game.CurrentState, Is.EqualTo(GameManager.State.Gameplay));
        }

        /// <summary>Schedules a state event for a raw left-stick direction on the requested controller.</summary>
        private static void Pad(Gamepad pad, float x)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(x, 0) });
            InputSystem.Update();
        }

        /// <summary>Applies a keyboard snapshot during this test frame.</summary>
        private void KeyState(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }

        /// <summary>Applies one hardware mouse movement event.</summary>
        private void MouseDelta(Vector2 delta)
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState { delta = delta });
            InputSystem.Update();
        }

        /// <summary>Sends one native TouchState event to EnhancedTouch using the fixture's exact screen transform.</summary>
        private void Finger(int id, TouchPhase phase, TouchScreenMetrics metrics, Vector2 logical)
        {
            Vector2 pixel = new(logical.x * metrics.Scale, metrics.Pixels.y - logical.y * metrics.Scale);
            InputSystem.QueueStateEvent(_screen, new TouchState { touchId = id, phase = phase, position = pixel });
            InputSystem.Update();
        }
    }
}
