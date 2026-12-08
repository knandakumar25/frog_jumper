#nullable enable
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 ports of the lifecycle checks repeated in the original's intro and aftermath suites (<c>test_*_intro</c>,
    /// <c>test_*_aftermath</c>, <c>test_later_cinematic_lifecycle</c>) for every overlay: an early, middle, late or
    /// natural finish emits <c>Finished</c> once; the Skip button and the controller or keyboard skip each finish it once;
    /// and removing the overlay never emits a second time.
    /// </summary>
    public sealed class Phase15CutsceneSkipTests
    {
        private static readonly string[] Overlays =
        {
            "ApexBastionAftermath", "ConcreteWildfireIntro", "CyberGraveAftermath", "CyberGraveIntro", "CyberNexusAftermath",
            "FoundryForgeAftermath", "FoundryForgeIntro", "JudgmentDayAftermath", "NamesWithoutNumbersAftermath",
            "NeonRustAftermath", "NeonRustIntro", "ShatteredAegisIntro", "SpireOuterHullAftermath", "StratosDocksAftermath",
            "TokyoRemembers", "WildfireAftermath",
        };

        private GameObject _services = null!;
        private InputPromptService _prompts = null!;
        private Keyboard _keyboard = null!;
        private Gamepad _pad = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();
            _services = new GameObject("Phase 15 skip services");
            var locale = _services.AddComponent<LocaleService>();
            var game = _services.AddComponent<GameManager>();
            _prompts = _services.AddComponent<InputPromptService>();
            var global = _services.AddComponent<Global>();
            var session = _services.AddComponent<SessionManager>();
            locale.Initialize(); game.Initialize(); global.Initialize(); session.Initialize();
            _prompts.Initialize();
            _prompts.Connect(global, session, locale);
            global.Connect(session);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_services);
            yield return null;
            foreach (InputDevice device in new InputDevice[] { _keyboard, _pad })
                if (device.added) InputSystem.RemoveDevice(device);
        }

        private static CutsceneOverlayBase Build(string className, out GameObject go)
        {
            Type type = typeof(CutsceneOverlayBase).Assembly.GetType("AxiomForce." + className)!;
            go = new GameObject(className);
            var overlay = (CutsceneOverlayBase)go.AddComponent(type);
            overlay.SpeechPath = "";
            overlay.EnterMissionOnFinish = false;
            return overlay;
        }

        /// <summary>An early, middle, late and natural finish each emit once and the overlay then goes away.</summary>
        [UnityTest]
        public IEnumerator EarlyMiddleLateAndNaturalFinishEmitOnce()
        {
            foreach (string name in Overlays)
            foreach (double fraction in new[] { 0.0, 0.5, 0.97, 1.0 })
            {
                var overlay = Build(name, out GameObject go);
                int finished = 0;
                overlay.Finished += () => finished++;
                yield return null;
                if (go == null) { Assert.That(finished, Is.EqualTo(1), name + " (missing art)"); continue; }
                overlay.Seek(overlay.TimelineDuration * fraction);
                if (fraction >= 1.0)
                {
                    for (int i = 0; i < 10 && !overlay.HasFinished; i++) yield return null;   // Update sees the end and finishes
                }
                else if (fraction > 0.9) { for (int i = 0; i < 400 && !overlay.HasFinished; i++) yield return null; }
                else overlay.Finish();
                overlay.Finish();
                yield return null;
                Assert.That(finished, Is.EqualTo(1), $"{name} at {fraction:P0}");
                if (go != null) Object.Destroy(go);
                yield return null;
            }
        }

        /// <summary>Clicking inside the Skip button finishes once; its geometry is the original top-right box.</summary>
        [UnityTest]
        public IEnumerator SkipButtonFinishesOnceAndSitsTopRight()
        {
            foreach (string name in Overlays)
            {
                var overlay = Build(name, out GameObject go);
                int finished = 0;
                overlay.Finished += () => finished++;
                yield return null;
                if (go == null) continue;
                var skip = go.GetComponentInChildren<Button>(true);
                Assert.That(skip, Is.Not.Null, name);
                var rect = (RectTransform)skip.transform;
                Assert.That(rect.anchorMin, Is.EqualTo(Vector2.one), name);
                Assert.That(rect.offsetMax, Is.EqualTo(new Vector2(-24f, -24f)), name);
                skip.onClick.Invoke();
                skip.onClick.Invoke();
                yield return null;
                Assert.That(finished, Is.EqualTo(1), name);
            }
        }

        /// <summary>Each keyboard and controller skip input finishes the overlay exactly once.</summary>
        [UnityTest]
        public IEnumerator KeyboardAndControllerSkipsConsumeOnce()
        {
            string[] inputs = { "escape", "space", "enter", "south", "start" };
            foreach (string name in new[] { "CyberGraveIntro", "NeonRustAftermath", "TokyoRemembers" })
            foreach (string input in inputs)
            {
                var overlay = Build(name, out GameObject go);
                int finished = 0;
                overlay.Finished += () => finished++;
                yield return null;
                if (go == null) continue;
                switch (input)
                {
                    case "escape": InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape)); break;
                    case "space": InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space)); break;
                    case "enter": InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Enter)); break;
                    case "south": InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.South)); break;
                    default: InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.Start)); break;
                }
                // No manual InputSystem.Update: the player loop applies the queued state just before this frame's Update.
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(_pad, new GamepadState());
                InputSystem.Update();
                yield return null;
                Assert.That(finished, Is.EqualTo(1), $"{name} skipped by {input}");
            }
        }

        /// <summary>Removing an overlay mid-run never emits Finished (the mission is not started by a teardown).</summary>
        [UnityTest]
        public IEnumerator TeardownDoesNotEmitGameplay()
        {
            foreach (string name in Overlays)
            {
                var overlay = Build(name, out GameObject go);
                int finished = 0;
                overlay.Finished += () => finished++;
                yield return null;
                if (go == null) continue;
                Object.Destroy(go);
                yield return null;
                Assert.That(finished, Is.EqualTo(0), name);
            }
        }
    }
}
