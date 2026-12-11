#nullable enable
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    /// <summary>What a mission puts on screen: scenery that stays behind the camera and world labels of a readable size.</summary>
    public sealed class MissionLayoutTests
    {
        private GameObject? _root;

        /// <summary>Starts each test with an empty physics world and running time.</summary>
        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            AxPhysicsWorld.Reset();
        }

        /// <summary>Removes the mission and restores the shared state the next test expects.</summary>
        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            Time.timeScale = 1f;
            AxPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        /// <summary>The scenery of a later mission is a screen layer behind the world, not an object at the start of it.</summary>
        [UnityTest]
        public IEnumerator LaterMissionSceneryStaysBehindTheCamera()
        {
            _root = new GameObject("level8");
            _root.AddComponent<StratosDocksMission>();
            yield return null;

            var scenery = _root.GetComponentInChildren<LaterEnvironmentView>(true);
            Assert.That(scenery, Is.Not.Null);
            var layer = scenery!.GetComponent<AxCanvasLayer>();
            Assert.That(layer, Is.Not.Null);
            Assert.That(layer!.Layer, Is.LessThan(0));
        }

        /// <summary>Every world label of Mission 3 draws letters well under a tenth of the screen's height.</summary>
        [UnityTest]
        public IEnumerator WorldLabelsAreReadableText()
        {
            _root = new GameObject("level3");
            _root.AddComponent<NeonRustMission>();
            yield return null;
            yield return null;

            var labels = _root.GetComponentsInChildren<TextMeshPro>(true);
            Assert.That(labels, Is.Not.Empty);
            foreach (var label in labels)
                Assert.That(label.fontSize, Is.LessThanOrEqualTo(2.4f), label.name);
        }

        /// <summary>Mission 3 opens with a three-line objective; the memory fragment line sits below it.</summary>
        [UnityTest]
        public IEnumerator LongObjectiveDoesNotPrintOverTheFragmentLine()
        {
            _root = new GameObject("level3");
            var mission = _root.AddComponent<NeonRustMission>();
            yield return null;
            var intro = _root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return new WaitForFixedUpdate();
            yield return null;
            mission.StepPhysics(1f / 60f);

            var panel = _root.transform.Find("MissionHUD/ObjectivePanel");
            Assert.That(panel, Is.Not.Null);
            var objective = panel!.Find("ObjectiveLabel").GetComponent<TMP_Text>();
            var fragments = panel.Find("FragmentLabel").GetComponent<RectTransform>();
            float textHeight = objective.GetPreferredValues(objective.text, objective.rectTransform.rect.width, 0f).y;
            // Both labels measure from the box's top edge: the objective starts 10 pixels down.
            Assert.That(-fragments.offsetMax.y, Is.GreaterThanOrEqualTo(10f + textHeight));
        }
    }
}
