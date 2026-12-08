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
    /// Phase 15 ports of the rest of the original's <c>test_touch_controls</c>: a button holds its action until its finger lifts,
    /// two fingers hold two actions, the show/hide rule (touch shows; keys and real mouse hide; touch-copied mouse does
    /// not), a thumb left on the stick while the controls hide presses nothing and resets, and teardown releases all.
    /// </summary>
    public sealed class Phase15TouchRulesTests
    {
        private GameObject _root = null!;
        private InputPromptService _prompts = null!;
        private static readonly TouchScreenMetrics Metrics =
            new(new(1920, 1080), new Rect(0, 0, 1920, 1080), 0, ScreenOrientation.LandscapeLeft);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _root = new GameObject("Phase 15 touch rules services");
            var locale = _root.AddComponent<LocaleService>();
            var game = _root.AddComponent<GameManager>();
            _prompts = _root.AddComponent<InputPromptService>();
            var global = _root.AddComponent<Global>();
            var session = _root.AddComponent<SessionManager>();
            locale.Initialize(); game.Initialize(); global.Initialize(); session.Initialize();
            _prompts.Initialize();
            _prompts.Connect(global, session, locale);
            global.Connect(session);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        private TouchControls Controls(TouchLayout layout, bool wanted = true)
        {
            var touch = TouchControls.Create(layout, _root.transform);
            touch.SetMetrics(Metrics);
            touch.SetWanted(wanted);
            return touch;
        }

        /// <summary>A touch on a button presses its action; lifting that finger releases it.</summary>
        [UnityTest]
        public IEnumerator ButtonTouchHoldsItsActionUntilRelease()
        {
            var touch = Controls(TouchLayout.Platformer);
            touch.TouchBegan(1, touch.Geometry.Buttons["jump"].center);
            Assert.That(_prompts.Actions.IsHeld("jump"), Is.True);
            touch.TouchEnded(1);
            Assert.That(_prompts.Actions.IsHeld("jump"), Is.False);
            yield return null;
        }

        /// <summary>Two fingers hold two actions; lifting a stranger finger does not release a button; teardown releases both.</summary>
        [UnityTest]
        public IEnumerator TwoFingersHoldTwoActions()
        {
            var touch = Controls(TouchLayout.Platformer);
            touch.TouchBegan(0, touch.Geometry.Buttons["jump"].center);
            touch.TouchBegan(1, touch.Geometry.Buttons["attack"].center);
            Assert.That(_prompts.Actions.IsHeld("jump"), Is.True);
            Assert.That(_prompts.Actions.IsHeld("attack"), Is.True);
            touch.TouchEnded(7);
            Assert.That(_prompts.Actions.IsHeld("jump"), Is.True, "an unrelated finger leaves jump held");
            Object.Destroy(touch.gameObject);
            yield return null;
            Assert.That(_prompts.Actions.IsHeld("jump"), Is.False);
            Assert.That(_prompts.Actions.IsHeld("attack"), Is.False);
        }

        /// <summary>A touch shows the controls; keys and a real mouse click hide them; a touch-copied mouse click does not.</summary>
        [Test]
        public void TouchShowsAndKeysHideButEmulatedMouseDoesNot()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                Assert.That(InputPromptService.HidesTouch(new HardwareInput(keyboard)), Is.True, "a key hides");
                Assert.That(InputPromptService.HidesTouch(new HardwareInput(mouse)), Is.True, "a real click hides");
                Assert.That(InputPromptService.HidesTouch(new HardwareInput(mouse, null, 0, true)), Is.False, "a copied click does not");
            }
            finally { InputSystem.RemoveDevice(keyboard); InputSystem.RemoveDevice(mouse); }
        }

        /// <summary>Controls start hidden until wanted, and touching a button reveals them.</summary>
        [UnityTest]
        public IEnumerator ControlsStartHiddenAndATouchRevealsThem()
        {
            var touch = Controls(TouchLayout.Platformer, wanted: false);
            Assert.That(touch.Shown, Is.False);
            touch.TouchBegan(0, new Vector2(960, 540));
            Assert.That(touch.Shown, Is.True);
            yield return null;
        }

        /// <summary>A thumb held on the stick when the controls hide presses nothing, and a new touch works on return.</summary>
        [UnityTest]
        public IEnumerator HiddenControlsIgnoreAHeldThumbAndResetTheJoystick()
        {
            var touch = Controls(TouchLayout.World);
            Vector2 centre = touch.Geometry.Joystick.center;
            touch.TouchBegan(1, centre);
            touch.TouchMoved(1, centre + Vector2.right * touch.Geometry.Radius);
            Assert.That(_prompts.Actions.IsHeld("world_right"), Is.True);
            touch.SetSuppressed(true);
            touch.TouchMoved(1, centre + Vector2.right * touch.Geometry.Radius);
            Assert.That(_prompts.Actions.IsHeld("world_right"), Is.False);
            touch.SetSuppressed(false);
            touch.TouchBegan(2, centre);
            touch.TouchMoved(2, centre + Vector2.right * touch.Geometry.Radius);
            Assert.That(_prompts.Actions.IsHeld("world_right"), Is.True, "a new finger takes the stick");
            Object.Destroy(touch.gameObject);
            yield return null;
            Assert.That(_prompts.Actions.IsHeld("world_right"), Is.False);
        }

        /// <summary>Losing focus releases every held control, and the lost finger is forgotten so a new touch presses again.</summary>
        [UnityTest]
        public IEnumerator ReleaseAllForgetsLostFingers()
        {
            var touch = Controls(TouchLayout.Platformer);
            touch.TouchBegan(0, touch.Geometry.Buttons["jump"].center);
            touch.ReleaseAll();
            Assert.That(_prompts.Actions.IsHeld("jump"), Is.False);
            touch.TouchBegan(2, touch.Geometry.Buttons["jump"].center);
            Assert.That(_prompts.Actions.IsHeld("jump"), Is.True);
            yield return null;
        }
    }
}
