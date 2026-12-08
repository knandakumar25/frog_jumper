#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the original's <c>test_character_upgrade_screen</c> binding tests: the augmentation screen opens for
    /// each of the six operatives and shows that operative's upper-cased name. The roster also hosts the upgrade panel
    /// and keeps it hidden until the Upgrade button is pressed.
    /// </summary>
    public sealed class Phase15UpgradeScreenTests
    {
        private static readonly string[] Squad = { "Cyber Shogun", "Oceanus", "Surya Prime", "Mirage Blade", "Apex Titan", "Aura Phoenicia" };

        private static string NameLabel(FrontEndHost host) =>
            host.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "OperativeName").text;

        /// <summary>Opening the screen for each operative binds that operative's name.</summary>
        [UnityTest]
        public IEnumerator UpgradeScreenBindsEveryOperative()
        {
            // The standalone screen reads the selected operative from Global, so the test supplies one.
            var services = new GameObject("Phase 15 upgrade services");
            var locale = services.AddComponent<LocaleService>();
            var game = services.AddComponent<GameManager>();
            var global = services.AddComponent<Global>();
            var session = services.AddComponent<SessionManager>();
            locale.Initialize();
            game.Initialize();
            global.Initialize();
            session.Initialize();
            global.Connect(session);
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            yield return null;
            Assert.That(Global.Instance, Is.Not.Null);
            foreach (string operative in Squad)
            {
                Global.Instance!.SelectedCharacter = operative;
                host.Show("operative_upgrade_screen");
                yield return null;
                StringAssert.Contains(operative.ToUpperInvariant(), NameLabel(host).ToUpperInvariant());
            }
            Object.Destroy(host.gameObject);
            Object.Destroy(services);
            yield return null;
        }

        /// <summary>The roster hosts a hidden upgrade panel.</summary>
        [UnityTest]
        public IEnumerator RosterHostsAHiddenUpgradePanel()
        {
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            yield return null;
            host.Show("character_selection");
            yield return null;
            var panel = host.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "OperativeUpgradeScreen");
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel!.gameObject.activeSelf, Is.False);
            Object.Destroy(host.gameObject);
            yield return null;
        }
    }
}
