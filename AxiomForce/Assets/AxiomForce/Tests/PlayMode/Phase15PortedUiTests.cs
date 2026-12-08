#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the script test suites <c>test_act_ii_end_screen</c> and
    /// <c>test_act_iii_start_screen</c>. Signals and node layout are both ported: the
    /// Unity screens were rebuilt on 2026-12-06 to build the same node tree as the original (see ActScreenBuilder).
    /// </summary>
    public sealed class Phase15PortedUiTests
    {
        /// <summary>Finds a descendant by object name, or null.</summary>
        private static Transform? Find(GameObject root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>Presses the Button on the named child and returns whether it existed.</summary>
        private static bool Press(GameObject root, string name)
        {
            Transform? t = Find(root, name);
            Button? b = t != null ? t.GetComponent<Button>() : null;
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        [UnityTest]
        public IEnumerator ActIIEndScreenBuildsItsHeaderAndThreeButtons()
        {
            var go = new GameObject("ActIIEndScreen");
            go.AddComponent<ActIIEndScreen>().AutoNavigate = false;
            yield return null; // Start() builds the UI on the next frame.

            Assert.That(Find(go, "HeaderTitle"), Is.Not.Null);
            Assert.That(Find(go, "ProceedButton"), Is.Not.Null);
            Assert.That(Find(go, "LevelSelectButton"), Is.Not.Null);
            Assert.That(Find(go, "MainMenuButton"), Is.Not.Null);
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActIIEndScreenButtonsRaiseTheirEvents()
        {
            // Each press needs a fresh screen because a screen navigates only once.
            string[] buttons = { "ProceedButton", "LevelSelectButton", "MainMenuButton" };
            foreach (string button in buttons)
            {
                var go = new GameObject("ActIIEndScreen");
                var screen = go.AddComponent<ActIIEndScreen>();
                screen.AutoNavigate = false;
                bool proceed = false, select = false, menu = false;
                screen.ProceedToActIII += () => proceed = true;
                screen.LevelSelectRequested += () => select = true;
                screen.MainMenuRequested += () => menu = true;
                yield return null;

                Assert.That(Press(go, button), Is.True, button);
                Assert.That(proceed, Is.EqualTo(button == "ProceedButton"), button);
                Assert.That(select, Is.EqualTo(button == "LevelSelectButton"), button);
                Assert.That(menu, Is.EqualTo(button == "MainMenuButton"), button);
                Object.Destroy(go);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ActIIEndScreenRaisesOnlyOneEventPerVisit()
        {
            var go = new GameObject("ActIIEndScreen");
            var screen = go.AddComponent<ActIIEndScreen>();
            screen.AutoNavigate = false;
            int count = 0;
            screen.ProceedToActIII += () => count++;
            screen.MainMenuRequested += () => count++;
            yield return null;

            Press(go, "ProceedButton");
            Press(go, "ProceedButton");
            Press(go, "MainMenuButton");
            Assert.That(count, Is.EqualTo(1));
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActIIIStartScreenButtonsRaiseTheirEvents()
        {
            string[] buttons = { "StartButton", "SelectButton" };
            foreach (string button in buttons)
            {
                var go = new GameObject("ActIIIStartScreen");
                var screen = go.AddComponent<ActIIIStartScreen>();
                screen.AutoNavigate = false;
                bool started = false, select = false;
                screen.OperationStarted += () => started = true;
                screen.MissionSelectRequested += () => select = true;
                yield return null;

                Assert.That(Press(go, button), Is.True, button);
                Assert.That(started, Is.EqualTo(button == "StartButton"), button);
                Assert.That(select, Is.EqualTo(button == "SelectButton"), button);
                Object.Destroy(go);
                yield return null;
            }
        }

        /// <summary>Resolves a slash-separated path of object names below <paramref name="root"/>, or null.</summary>
        private static Transform? Path(GameObject root, string path)
        {
            Transform? current = root.transform;
            foreach (string part in path.Split('/'))
            {
                current = current != null ? current.Find(part) : null;
                if (current == null) return null;
            }
            return current;
        }

        [UnityTest]
        public IEnumerator ActIIEndScreenHasTheReferenceNodeTree()
        {
            var go = new GameObject("ActIIEndScreen");
            go.AddComponent<ActIIEndScreen>().AutoNavigate = false;
            yield return null;

            string main = "RootControl/MainMargin/VBoxMain/";
            foreach (string node in new[] { "HeaderTitle", "SubheaderTitle", "SectorCardsRow", "TelemetryPanel",
                         "ButtonRow/ProceedButton", "ButtonRow/LevelSelectButton", "ButtonRow/MainMenuButton" })
                Assert.That(Path(go, main + node), Is.Not.Null, node);
            Assert.That(Path(go, main + "SectorCardsRow")!.childCount, Is.EqualTo(3));
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActIIIStartScreenHasTheReferenceNodeTreeAndSixBadges()
        {
            var go = new GameObject("ActIIIStartScreen");
            go.AddComponent<ActIIIStartScreen>().AutoNavigate = false;
            yield return null;

            string main = "RootControl/ContentMargin/MainVBox/";
            foreach (string node in new[] { "ActTitle", "ActSubtitle", "BriefingPanel/Fill/BriefingText", "SquadRow",
                         "ButtonRow/StartButton", "ButtonRow/SelectButton" })
                Assert.That(Path(go, main + node), Is.Not.Null, node);
            Assert.That(Path(go, main + "SquadRow")!.childCount, Is.EqualTo(6));
            Object.Destroy(go);
            yield return null;
        }
    }
}
