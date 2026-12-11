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
    /// Phase 15 port of a first group of <c>test_input_prompts</c> checks, on the Unity input layer:
    /// out-of-range style numbers fall back to automatic, every console style draws from its own glyph
    /// folder, the keyboard style keeps the controller active but shows text, and a missing action reads
    /// "Unbound". The original suite has 25 tests; the rest are listed in docs/PHASE15_PARITY_REPORT.md.
    /// The fixture mirrors <c>Phase7InputTests</c>: virtual devices, no accounts backend.
    /// </summary>
    public sealed class Phase15InputPromptTests
    {
        private GameObject _root = null!;
        private InputPromptService _prompts = null!;
        private Keyboard _keyboard = null!;
        private Gamepad _pad = null!;

        /// <summary>Registers deterministic devices and the prompt service.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();
            _root = new GameObject("Phase 15 input services");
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

        /// <summary>Removes the services and virtual devices.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
            foreach (InputDevice device in new InputDevice[] { _keyboard, _pad })
                if (device.added) InputSystem.RemoveDevice(device);
        }

        [Test]
        public void OutOfRangeStylesFallBackToAutomatic()
        {
            _prompts.SetStyle(999, false);
            Assert.That(_prompts.Style, Is.EqualTo(ControllerGlyphStyle.AutoDetect));
            _prompts.SetStyle(-1, false);
            Assert.That(_prompts.Style, Is.EqualTo(ControllerGlyphStyle.AutoDetect));
            _prompts.SetStyle(7, false);
            Assert.That(_prompts.Style, Is.EqualTo(ControllerGlyphStyle.AutoDetect));
            _prompts.SetStyle((int)ControllerGlyphStyle.XboxOne, false);
            Assert.That(_prompts.Style, Is.EqualTo(ControllerGlyphStyle.XboxOne));
        }

        [Test]
        public void ForcedConsoleStylesDrawFromTheirOwnGlyphFolders()
        {
            _prompts.ObserveInput(new(_pad));
            var expected = new (ControllerGlyphStyle Style, string Folder)[]
            {
                (ControllerGlyphStyle.Xbox360, "xbox_360"), (ControllerGlyphStyle.XboxOne, "xbox_one"),
                (ControllerGlyphStyle.Xbox, "xbox_series"), (ControllerGlyphStyle.PlayStation, "ps5"),
                (ControllerGlyphStyle.NintendoSwitch, "switch2"),
            };
            foreach ((ControllerGlyphStyle style, string folder) in expected)
            {
                _prompts.SetStyle((int)style, false);
                string? path = _prompts.Tokens("ui_accept")[0].GlyphPath;
                Assert.That(path, Is.Not.Null.And.Contain("/" + folder + "/"), style.ToString());
                Assert.That(AssetPaths.Exists(path!), Is.True, path);
            }
        }

        [Test]
        public void KeyboardStyleKeepsTheControllerActiveButShowsText()
        {
            _prompts.ObserveInput(new(_pad));
            _prompts.SetStyle((int)ControllerGlyphStyle.Keyboard, false);
            Assert.That(_prompts.UsingController, Is.True);
            Assert.That(_prompts.IsGamepad, Is.False);
            Assert.That(_prompts.Binding("ui_accept"), Is.EqualTo("Enter / Space"));
        }

        [Test]
        public void MissingActionsReadAsUnbound()
        {
            Assert.That(_prompts.Binding("__no_such_action"), Is.EqualTo("Unbound"));
        }
    }
}
