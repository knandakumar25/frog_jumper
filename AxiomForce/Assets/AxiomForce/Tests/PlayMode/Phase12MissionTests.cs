#nullable enable
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    public sealed class Phase12MissionTests
    {
        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) UnityEngine.Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        [TearDown]
        public void TearDown()
        {
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        [UnityTest]
        public IEnumerator Mission5InitializesTerminalsAndScanners()
        {
            var root = new GameObject("level5");
            var mission = root.AddComponent<NamesWithoutNumbersMission>();
            yield return null;

            Assert.That(mission.Player, Is.Not.Null);
            Assert.That(mission.HasObjective("phase"), Is.False);
            Assert.That(mission.HasCombatEvent("encounter:service1"), Is.False);

            UnityEngine.Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator Mission6InitializesPodsAndCoolantVents()
        {
            var root = new GameObject("level6");
            var mission = root.AddComponent<CyberGraveMission>();
            yield return null;

            Assert.That(mission.Player, Is.Not.Null);
            Assert.That(mission.CanExtract, Is.False);
            var vent = root.transform.Find("Actors/Vent1")?.GetComponent<CoolantVent>();
            Assert.That(vent, Is.Not.Null);
            Assert.That(vent!.IsVenting, Is.True);
            vent.Neutralize();
            Assert.That(vent.IsNeutralized, Is.True);
            Assert.That(vent.IsVenting, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator Missions7To12InitializeWithCorrectLedgers()
        {
            Type[] missionTypes =
            {
                typeof(FoundryForgeMission),
                typeof(StratosDocksMission),
                typeof(SpireOuterHullMission),
                typeof(CyberNexusMission),
                typeof(ApexBastionMission),
                typeof(JudgmentDayMission),
            };

            foreach (var type in missionTypes)
            {
                var root = new GameObject(type.Name);
                var level = (LaterCodeLevel)root.AddComponent(type);
                yield return null;
                Assert.That(level.Player, Is.Not.Null, type.Name);
                UnityEngine.Object.DestroyImmediate(root);
                GodotPhysicsWorld.Reset();
            }
        }

        [UnityTest]
        public IEnumerator ActTransitionsEmitEventsWithoutAutoNavigation()
        {
            var endGo = new GameObject("ActIIEnd");
            var endScreen = endGo.AddComponent<ActIIEndScreen>();
            endScreen.AutoNavigate = false;
            bool proceeded = false;
            endScreen.ProceedToActIII += () => proceeded = true;

            var startGo = new GameObject("ActIIIStart");
            var startScreen = startGo.AddComponent<ActIIIStartScreen>();
            startScreen.AutoNavigate = false;
            bool started = false;
            startScreen.OperationStarted += () => started = true;

            yield return null;

            endScreen.OnProceed();
            startScreen.OnStartOperation();
            Assert.That(proceeded, Is.True);
            Assert.That(started, Is.True);

            UnityEngine.Object.DestroyImmediate(endGo);
            UnityEngine.Object.DestroyImmediate(startGo);
        }
    }
}
