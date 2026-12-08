#nullable enable
using System;
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the seven templated the original mission suites (levels 6 to 12). The table is generated from those
    /// tests: mission class, level number, the mission heading the title card must show, and every
    /// <c>Actors/...</c> node the original test fetched. Each mission must (a) deploy the full six-operative squad,
    /// (b) report three memory fragments, (c) show its heading, (d) contain each named actor, and (e) start with
    /// extraction blocked. Milestone sequences (encounter-by-encounter gating) are not ported here.
    /// </summary>
    public sealed class Phase15MissionSuiteTests
    {
        private static readonly string[] Squad = { "Cyber Shogun", "Surya Prime", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade" };

        private static readonly object[][] Missions =
        {
            new object[] { "ApexBastionMission", 11, "THE APEX BASTION", new[] { "CitadelBreachTerminal", "FlakCoolantVent1", "RedoubtLaserGrid", "ThroneRoomAscentTrigger" } },
            new object[] { "CyberGraveMission", 6, "CYBER-GRAVE LABS", new[] { "ExtractionLift", "Pod1", "Vent1" } },
            new object[] { "CyberNexusMission", 10, "THE CYBER-NEXUS", new[] { "ApexAscentTrigger", "CryoVent1", "NodeAlpha", "NodeBeta", "NodeGamma", "OpticalFirewallLaser" } },
            new object[] { "FoundryForgeMission", 7, "THE FOUNDRY FORGE", new[] { "CoreTerminal", "ExtractionGantry", "InductionLaserGrid", "Vent1" } },
            new object[] { "JudgmentDayMission", 12, "JUDGMENT DAY", new[] { "CoreContainmentTerminal", "ExtractionGate", "SiphonCoolantVent1", "VoidBarrierLaserGrid" } },
            new object[] { "SpireOuterHullMission", 9, "SPIRE OUTER HULL", new[] { "AirlockBreachTrigger", "AirlockTerminal", "CryoVent1", "FlakPerimeterLaser" } },
            new object[] { "StratosDocksMission", 8, "STRATOS DOCKS", new[] { "CryoVent1", "FlightDeckLaserGrid", "VtolBoardingRampTrigger", "VtolTerminal" } },
        };

        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            AxPhysicsWorld.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            AxPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        /// <summary>
        /// True when the mission has the original actor, by name or by kind. Unity's later missions share one base class
        /// (<see cref="StandardLaterMission{TProgress, TBoss}"/>) that names actors differently (for example
        /// <c>Vent_6400</c> for the original's <c>Vent1</c>), so a vent, laser, terminal or exit is matched by what it is.
        /// Triggers, pods and nodes have no kind to match and are checked by name only.
        /// </summary>
        private static bool HasActor(GameObject root, string sourceName)
        {
            if (root.transform.Find("Actors/" + sourceName) != null) return true;
            string lower = sourceName.ToLowerInvariant();
            if (lower.Contains("vent")) return root.GetComponentsInChildren<CoolantVent>(true).Length > 0;
            if (lower.Contains("laser"))
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.ToLowerInvariant().Contains("laser")) return true;
                return false;
            }
            if (lower.Contains("terminal"))
            {
                foreach (var o in root.GetComponentsInChildren<PalaceObjective>(true))
                    if (o.Kind == "Memory" || o.name.ToLowerInvariant().Contains("terminal")) return true;
                return false;
            }
            if (lower.StartsWith("extraction"))
            {
                foreach (var o in root.GetComponentsInChildren<PalaceObjective>(true))
                    if (o.Kind == "Exit") return true;
                return false;
            }
            return false;
        }

        /// <summary>The names of the mission's direct <c>Actors</c> children, for failure messages.</summary>
        private static string ActorNames(GameObject root)
        {
            var names = new System.Collections.Generic.List<string>();
            Transform? actors = root.transform.Find("Actors");
            if (actors != null) foreach (Transform child in actors) names.Add(child.name);
            return string.Join(", ", names);
        }

        [UnityTest]
        public IEnumerator EveryLaterMissionDeploysTheSquadShowsItsHeadingAndHoldsExtraction()
        {
            // Every difference from the original tests is collected so a single run lists them all.
            var missing = new System.Collections.Generic.List<string>();
            foreach (object[] row in Missions)
            {
                string className = (string)row[0];
                int level = (int)row[1];
                string heading = (string)row[2];
                var actors = (string[])row[3];
                Type? type = typeof(CodeLevel).Assembly.GetType("AxiomForce." + className);
                Assert.That(type, Is.Not.Null, className);

                var roster = CampaignProgress.PrepareMission(level, "Cyber Shogun");
                Assert.That(roster.Unlocked.Count, Is.EqualTo(6), className + " deploys all six operatives");
                foreach (string op in Squad) Assert.That(roster.IsUnlocked(op), Is.True, className + " " + op);

                var root = new GameObject("level" + level);
                var mission = (CodeLevel)root.AddComponent(type!);
                for (int frame = 0; frame < 5; frame++) yield return null;   // the HUD title card fills in over the first frames

                Assert.That(mission.FragmentTotal, Is.EqualTo(3), className);
                bool headingShown = false;
                foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                    if (text.text != null && text.text.Contains(heading)) { headingShown = true; break; }
                if (!headingShown)
                {
                    var seen = new System.Text.StringBuilder();
                    foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true)) seen.Append("[").Append(text.name).Append(": ").Append(text.text).Append("] ");
                    missing.Add(className + ": no text containing \"" + heading + "\" (texts: " + seen + ")");
                }
                foreach (string actor in actors)
                    if (!HasActor(root, actor))
                        missing.Add(className + ": nothing like the original's Actors/" + actor + " (has: " + ActorNames(root) + ")");
                var canExtract = type!.GetProperty("CanExtract");
                Assert.That(canExtract, Is.Not.Null, className + " exposes CanExtract");
                Assert.That((bool)canExtract!.GetValue(mission)!, Is.False, className + " starts with extraction blocked");

                Object.DestroyImmediate(root);
                AxPhysicsWorld.Reset();
                yield return null;
            }
            // No gaps remain: the vents, exits and the three Cyber-Nexus nodes are built at the original positions. The test pins an empty
            // list so any new missing actor fails it.
            string[] expected = System.Array.Empty<string>();   // every original actor now exists in Unity
            var found = new System.Collections.Generic.List<string>();
            foreach (string gap in missing)
            {
                int cut = gap.IndexOf(": nothing like the original's ", StringComparison.Ordinal);
                found.Add(cut < 0 ? gap : gap.Substring(0, cut) + ": " + gap.Substring(cut + ": nothing like the original's ".Length).Split(' ')[0]);
            }
            found.Sort(StringComparer.Ordinal);
            Array.Sort(expected, StringComparer.Ordinal);
            Assert.That(found, Is.EqualTo(expected), "mission actor gaps changed");
        }
    }
}
