#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AxiomForce.Tests
{
    /// <summary>Checks shared transition lifecycle through the production host and converted controls.</summary>
    public sealed class Phase8NavigationTests
    {
        /// <summary>Loads an unported destination and returns to the menu from the visible recovery button.</summary>
        [UnityTest]
        public IEnumerator UnavailableDestinationCanReturnToMenu()
        {
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            try
            {
                host.Load("res://scenes/levels/unavailable_test_scene.tscn");
                Assert.That(host.CurrentScreenId, Is.EqualTo("loading_screen"));
                const string recovery = "CenterContainer/MainPanel/VBoxContainer/ReturnToMenu";
                float deadline = Time.realtimeSinceStartup + 5;
                Transform? control;
                do
                {
                    yield return null;
                    control = host.GetComponentInChildren<FrontEndScreen>().Node(recovery);
                } while (control == null && Time.realtimeSinceStartup < deadline);
                Assert.That(control, Is.Not.Null);
                var button = control!.GetComponent<Button>();
                Assert.That(button.gameObject.activeInHierarchy, Is.True);
                button.onClick.Invoke();
                // A gameplay-originated recovery activates Boot before mounting the menu.
                deadline = Time.realtimeSinceStartup + 5;
                while (host.CurrentScreenId != "main_menu" && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(host.CurrentScreenId, Is.EqualTo("main_menu"));
            }
            finally
            {
                Object.Destroy(host.gameObject);
            }
            yield return null;
        }

        /// <summary>Skips deployment and the briefing, then checks the same shared loading boundary.</summary>
        [UnityTest]
        public IEnumerator DeploymentAndBriefingSkipUseTheLoadingBoundary()
        {
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            host.Deploy(new DeploymentRequest(LevelCatalog.ScenePath(1)));
            Assert.That(host.CurrentScreenId, Is.EqualTo("deployment_cutscene"));
            host.GetComponentInChildren<FrontEndScreen>().Node("UI/Skip").GetComponent<Button>().onClick.Invoke();
            Assert.That(host.CurrentScreenId, Is.EqualTo("story_intro"));
            host.GetComponentInChildren<FrontEndScreen>().Node("SkipButton").GetComponent<Button>().onClick.Invoke();
            Assert.That(host.CurrentScreenId, Is.EqualTo("loading_screen"));
            Object.Destroy(host.gameObject);
            yield return null;
        }

        /// <summary>Resumes with the previous simulation speed and cursor after pausing an active view.</summary>
        [UnityTest]
        public IEnumerator PauseRestoresTimeAndFocus()
        {
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            var previousTime = Time.timeScale;
            var previousMouse = GodotMouse.Mode;
            Time.timeScale = .5f;
            try
            {
                FrontEndHost.OpenPause();
                var resume = host.GetComponentInChildren<FrontEndScreen>().Node("ColorRect2/VBoxContainer/Resume").GetComponent<Button>();
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(resume.gameObject));
                resume.onClick.Invoke();
                Assert.That(Time.timeScale, Is.EqualTo(.5f));
                Assert.That(GodotMouse.Mode, Is.EqualTo(previousMouse));
                Assert.That(host.CurrentScreenId, Is.Empty);
            }
            finally
            {
                Time.timeScale = previousTime;
                Object.Destroy(host.gameObject);
            }
            yield return null;
        }
    }
}
