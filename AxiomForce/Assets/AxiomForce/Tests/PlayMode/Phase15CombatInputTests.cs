#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the original's <c>test_combat_input_map</c>: the player actions exist, attack answers to the F key and
    /// the controller's west (Xbox X) button, and the other combat keys (Q, Shift, C, Escape) never read as attack.
    /// </summary>
    public sealed class Phase15CombatInputTests
    {
        private GameObject _root = null!;
        private InputPromptService _prompts = null!;
        private Keyboard _keyboard = null!;
        private Gamepad _pad = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();
            _root = new GameObject("Phase 15 combat input services");
            var locale = _root.AddComponent<LocaleService>();
            var game = _root.AddComponent<GameManager>();
            _prompts = _root.AddComponent<InputPromptService>();
            var global = _root.AddComponent<Global>();
            var session = _root.AddComponent<SessionManager>();
            locale.Initialize();
            game.Initialize();
            global.Initialize();
            session.Initialize();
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
            foreach (InputDevice device in new InputDevice[] { _keyboard, _pad })
                if (device.added) InputSystem.RemoveDevice(device);
        }

        private void Keys(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }

        [UnityTest]
        public IEnumerator PlayerActionsExist()
        {
            var actions = _prompts.Actions;
            foreach (string action in new[] { "attack", "left", "right", "jump", "escape" })
                Assert.That(actions.IsHeld(action), Is.False, action + " is a known action that starts released");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AttackAnswersToTheFKeyAndTheControllersWestButton()
        {
            var actions = _prompts.Actions;
            Keys(Key.F);
            Assert.That(actions.IsHeld("attack"), Is.True, "F attacks");
            Keys();
            Assert.That(actions.IsHeld("attack"), Is.False);
            InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.West));
            InputSystem.Update();
            Assert.That(actions.IsHeld("attack"), Is.True, "controller west button attacks");
            InputSystem.QueueStateEvent(_pad, new GamepadState());
            InputSystem.Update();
            yield return null;
        }

        [UnityTest]
        public IEnumerator OtherCombatKeysDoNotReadAsAttack()
        {
            var actions = _prompts.Actions;
            foreach (Key key in new[] { Key.Q, Key.LeftShift, Key.C, Key.Escape })
            {
                Keys(key);
                Assert.That(actions.IsHeld("attack"), Is.False, key + " is not attack");
            }
            Keys();
            yield return null;
        }
    }
}
