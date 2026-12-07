#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Completability guard for missions 6 to 12. The progression rules require named enemy groups; if a mission spawns
    /// different ones it can never be finished, and tests that inject completion events do not notice. This test only
    /// finishes groups by defeating the enemies the mission actually spawns. Ability evidence (dousing, phasing and so on)
    /// is supplied directly, because the abilities have their own tests.
    /// </summary>
    public sealed class Phase15LaterMissionCompletionTests
    {
        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        private static readonly (int Level, Type Type)[] Missions =
        {
            (6, typeof(CyberGraveMission)), (7, typeof(FoundryForgeMission)), (8, typeof(StratosDocksMission)), (9, typeof(SpireOuterHullMission)),
            (10, typeof(CyberNexusMission)), (11, typeof(ApexBastionMission)), (12, typeof(JudgmentDayMission)),
        };

        private static object? Member(object target, string name)
        {
            for (Type? t = target.GetType(); t != null; t = t.BaseType)
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                if (t.GetProperty(name, flags) is { } p) return p.GetValue(target);
                if (t.GetField(name, flags) is { } f) return f.GetValue(target);
            }
            throw new MissingMemberException(target.GetType().Name, name);
        }

        [UnityTest]
        public IEnumerator EverySpawnedGroupAndBossLeadsToExtraction()
        {
            var failures = new List<string>();
            foreach (var (level, type) in Missions)
            {
                CampaignProgress.PrepareMission(level, "Cyber Shogun");
                var root = new GameObject("level" + level);
                var mission = (CodeLevel)root.AddComponent(type);
                yield return null;
                var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
                if (mission.ArrivalActive && intro != null) intro.Finish();
                yield return null;

                var evidence = (HashSet<string>)Member(mission, "_actions")!;
                var required = (HashSet<string>)Member(mission, "_requiredActions")!;
                bool CanExtract() => (bool)type.GetProperty("CanExtract")!.GetValue(mission)!;
                for (int step = 0; step < 120 && !CanExtract(); step++)
                {
                    foreach (string id in required) evidence.Add(id);
                    // Stand inside the boss defense area so manual waves and the boss can start.
                    mission.Player.ResetAtCheckpoint(new Vector2(21500f, 554f));
                    mission.StepPhysics(0.016f);
                    foreach (var encounter in root.GetComponentsInChildren<WildfireEncounter>(true))
                    {
                        encounter.Activate();
                        foreach (var enemy in encounter.GetComponentsInChildren<IDamageable>(true).ToArray()) enemy.TakeDamage(1000f);
                    }
                    var boss = root.GetComponentInChildren<CampaignBossBase>(true);
                    if (boss != null) boss.TakeDamage(10000f);
                    // Mission 6's captive pods are used by the player's attack; call the same entry point from beside each one.
                    foreach (var pod in root.GetComponentsInChildren<GenePod>(true))
                    {
                        mission.Player.ResetAtCheckpoint(pod.Position + new Vector2(0f, -46f));
                        pod.TryLiberate();
                    }
                    // Walk to each terminal or node so its objective can be accepted.
                    foreach (var objective in root.GetComponentsInChildren<PalaceObjective>(true))
                    {
                        if (objective.Kind != "Memory" || objective.Collected) continue;
                        mission.Player.ResetAtCheckpoint(objective.Position + new Vector2(0f, -46f));
                        mission.StepPhysics(0.016f);
                    }
                    yield return null;
                }
                if (!CanExtract())
                {
                    var progress = Member(mission, "Progress")!;
                    failures.Add($"mission {level} stalls at \"{progress.GetType().GetProperty("Current")!.GetValue(progress)}\"");
                }
                Object.DestroyImmediate(root);
                GodotPhysicsWorld.Reset();
                yield return null;
            }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
    }
}
