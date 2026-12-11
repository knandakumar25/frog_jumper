#nullable enable
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>How a mission ends (its epilogue, then its results) and the objective line of the later missions.</summary>
    public sealed class MissionEndingTests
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

        /// <summary>Every mission with an epilogue plays it first and shows the results only when it is over.</summary>
        [UnityTest]
        public IEnumerator EpiloguePlaysBeforeTheResults(
            [Values(typeof(PalaceMission), typeof(ConcreteWildfireMission), typeof(NeonRustMission),
                typeof(NamesWithoutNumbersMission), typeof(CyberGraveMission), typeof(FoundryForgeMission),
                typeof(StratosDocksMission), typeof(SpireOuterHullMission), typeof(CyberNexusMission),
                typeof(ApexBastionMission), typeof(JudgmentDayMission))] Type type)
        {
            CodeLevel? mission = null;
            yield return Open(type, m => mission = m);
            Complete(mission!);

            var epilogue = _root!.GetComponentInChildren<CutsceneOverlayBase>();
            Assert.That(epilogue, Is.Not.Null, "an epilogue starts");
            var results = _root.GetComponentInChildren<CyberVictoryScorecard>(true).transform.Find("RootPanel").gameObject;
            Assert.That(results.activeSelf, Is.False, "results wait for the epilogue");
            Assert.That(Time.timeScale, Is.Zero);
            var combatHud = _root.transform.Find("CyberCombatHud").GetComponent<Canvas>();
            Assert.That(combatHud.enabled, Is.False, "the combat HUD does not draw over the scene");

            yield return null;
            if (!epilogue!.HasFinished) epilogue.Finish();
            yield return null;

            Assert.That(results.activeSelf, Is.True);
            Assert.That(combatHud.enabled, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        /// <summary>Leaving the mission during its epilogue does not leave the game stopped.</summary>
        [UnityTest]
        public IEnumerator LeavingDuringTheEpilogueGivesGameTimeBack()
        {
            CodeLevel? mission = null;
            yield return Open(typeof(StratosDocksMission), m => mission = m);
            Complete(mission!);
            yield return null;

            Object.DestroyImmediate(_root);

            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        /// <summary>Missions 7 to 12 name their own first step instead of the generic line.</summary>
        [UnityTest]
        public IEnumerator LaterMissionsNameTheirObjective()
        {
            (Type Type, string First)[] cases =
            {
                (typeof(FoundryForgeMission), "Breach volcanic rift perimeter"),
                (typeof(StratosDocksMission), "Infiltrate perimeter gantry catwalks"),
                (typeof(SpireOuterHullMission), "Infiltrate exterior gantry catwalks"),
                (typeof(CyberNexusMission), "Infiltrate Main Ingress Gantry"),
                (typeof(ApexBastionMission), "Secure Stratospheric Summit Gantry"),
                (typeof(JudgmentDayMission), "Secure Singularity Ingress Gantry"),
            };
            foreach (var (type, first) in cases)
            {
                CodeLevel? mission = null;
                yield return Open(type, m => mission = m);
                mission!.StepPhysics(1f / 60f);
                Assert.That(mission.CurrentObjective, Is.EqualTo(first), type.Name);
                Object.DestroyImmediate(_root);
                AxPhysicsWorld.Reset();
            }
        }

        /// <summary>Builds a mission and skips its arrival scene, if it has one.</summary>
        private IEnumerator Open(Type type, Action<CodeLevel> ready)
        {
            _root = new GameObject(type.Name);
            var mission = (CodeLevel)_root.AddComponent(type);
            yield return null;
            var intro = _root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            ready(mission);
        }

        /// <summary>Runs the completion every mission calls when the operative extracts.</summary>
        private static void Complete(CodeLevel mission) =>
            typeof(CodeLevel).GetMethod("CompleteMission", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(mission, null);
    }
}
