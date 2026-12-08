#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the original's <c>test_campaign_levels</c>: all twelve code-built missions load, the squad follows the
    /// story schedule, every shrine and objective stands on a platform reachable with conservative jump limits, gate walls
    /// meet a floor, and the Level 2 to 4 gates only yield to the right ability and prerequisites.
    /// </summary>
    public sealed class Phase15CampaignLevelsTests
    {
        // Conservative limits from the original test: the weakest jump clears about 177 px up and 256 px across.
        private const float MaxUp = 160f;
        private const float MaxGapLevel = 200f;
        private const float MaxGapDrop = 260f;

        private static readonly Type[] Missions =
        {
            typeof(PalaceMission), typeof(ConcreteWildfireMission), typeof(NeonRustMission), typeof(ShatteredAegisMission),
            typeof(NamesWithoutNumbersMission), typeof(CyberGraveMission), typeof(FoundryForgeMission), typeof(StratosDocksMission),
            typeof(SpireOuterHullMission), typeof(CyberNexusMission), typeof(ApexBastionMission), typeof(JudgmentDayMission),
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

        private static IEnumerator Begin(int level, Action<CodeLevel, GameObject> body)
        {
            CampaignProgress.PrepareMission(level, "Cyber Shogun");
            var root = new GameObject("level" + level);
            var mission = (CodeLevel)root.AddComponent(Missions[level - 1]);
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            body(mission, root);
            Object.DestroyImmediate(root);
            AxPhysicsWorld.Reset();
        }

        private struct Surface { public float Left, Right, Top; public string Name; }

        /// <summary>Standable rectangles from the geometry; movers span their whole travel and gates are doors, not floors.</summary>
        private static List<Surface> Surfaces(GameObject root)
        {
            var list = new List<Surface>();
            foreach (Transform node in root.transform.Find("PalaceGeometry"))
            {
                if (node.name == "WorldCeiling") continue;
                var body = node.GetComponent<AxStaticBody2D>();
                if (body == null) continue;
                Vector2 pos = body.Position;
                if (node.TryGetComponent<PalacePlatform>(out var platform))
                {
                    if (platform.Surface == PalaceSurface.Gate) continue;
                    list.Add(new Surface { Left = pos.x, Right = pos.x + platform.Size.x, Top = pos.y, Name = node.name });
                }
                else if (node.TryGetComponent<PalaceMovingPlatform>(out var mover))
                {
                    list.Add(new Surface { Left = pos.x, Right = pos.x + mover.Size.x + Mathf.Max(mover.Travel.x, 0f), Top = pos.y, Name = node.name });
                }
            }
            return list;
        }

        private static HashSet<int> Reachable(List<Surface> surfaces, Vector2 start)
        {
            var seen = new HashSet<int>();
            var queue = new Stack<int>();
            for (int i = 0; i < surfaces.Count; i++)
            {
                var s = surfaces[i];
                if (start.x >= s.Left && start.x <= s.Right && Mathf.Abs(start.y - s.Top) < 8f && seen.Add(i)) queue.Push(i);
            }
            while (queue.Count > 0)
            {
                var a = surfaces[queue.Pop()];
                for (int j = 0; j < surfaces.Count; j++)
                {
                    if (seen.Contains(j)) continue;
                    var b = surfaces[j];
                    float gap = Mathf.Max(0f, Mathf.Max(b.Left - a.Right, a.Left - b.Right));
                    float up = a.Top - b.Top;
                    bool ok = up <= MaxUp && (up > 100f ? gap <= 120f : up >= -40f ? gap <= MaxGapLevel : gap <= MaxGapDrop);
                    if (ok) { seen.Add(j); queue.Push(j); }
                }
            }
            return seen;
        }

        /// <summary>The original-space position of whichever component on the actor exposes one.</summary>
        private static Vector2? PositionOf(Transform node)
        {
            foreach (var component in node.GetComponents<MonoBehaviour>())
            {
                var property = component.GetType().GetProperty("Position", typeof(Vector2));
                if (property != null) return (Vector2)property.GetValue(component)!;
            }
            return null;
        }

        /// <summary>Every mission has its player, combat HUD, pause-capable UI and world ceiling.</summary>
        [UnityTest]
        public IEnumerator AllLevelsLoadWithPlayerHudAndCeiling()
        {
            for (int level = 1; level <= 12; level++)
            {
                yield return Begin(level, (m, r) =>
                {
                    Assert.That(m.Player, Is.Not.Null);
                    Assert.That(r.GetComponentInChildren<CyberCombatHud>(true), Is.Not.Null);
                    Assert.That(r.transform.Find("PalaceGeometry/WorldCeiling"), Is.Not.Null);
                });
            }
        }

        /// <summary>The squad size at the start of missions 1 to 4 follows the story.</summary>
        [Test]
        public void SquadAtEachLevelStartFollowsTheStory()
        {
            var expected = new[] { 1, 1, 3, 5 };
            for (int level = 1; level <= 4; level++)
                Assert.That(CampaignProgress.PrepareMission(level, "Cyber Shogun").Unlocked.Count, Is.EqualTo(expected[level - 1]), "level " + level);
        }

        /// <summary>Shrines, fragments and mission targets stand on platforms reachable from the start.</summary>
        [UnityTest]
        public IEnumerator EveryObjectiveStandsOnAReachablePlatform()
        {
            var failures = new List<string>();
            int checkedTargets = 0;
            for (int level = 1; level <= 12; level++)
            {
                yield return Begin(level, (m, r) =>
                {
                    var surfaces = Surfaces(r);
                    // The original reads the spawn point before any physics frame, so use the declared start rather than the live body.
                    var start = (Vector2)typeof(CodeLevel).GetProperty("StartPosition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(m)! + new Vector2(0f, 46f);
                    var reachable = Reachable(surfaces, start);
                    if (reachable.Count == 0) failures.Add($"level {level}: no surface under the start {start}");
                    int fragments = 0;
                    foreach (Transform node in r.transform.Find("Actors"))
                    {
                        string n = node.name;
                        bool target = n.StartsWith("Shrine") || n.StartsWith("MemoryFragment") || n == "ExtractionGate" || n == "DataBlade"
                            || n == "DemolitionBeacon" || n.StartsWith("BiometricSpire");
                        if (!target) continue;
                        var point = PositionOf(node);
                        if (point == null) { failures.Add($"level {level}: {n} has no position"); continue; }
                        checkedTargets++;
                        var p = point.Value;
                        // The original's name filter only sees the first fragment (later duplicates get generated names). The others
                        // float at the original positions, so they only need to be within jump reach of a reachable platform.
                        bool floating = n.StartsWith("MemoryFragment") && fragments++ > 0;
                        bool ok = floating
                            ? reachable.Any(i => p.x >= surfaces[i].Left - 80f && p.x <= surfaces[i].Right + 80f && surfaces[i].Top - p.y >= -8f && surfaces[i].Top - p.y <= 200f)
                            : reachable.Any(i => p.x >= surfaces[i].Left - 4f && p.x <= surfaces[i].Right + 4f && Mathf.Abs(p.y - surfaces[i].Top) < 8f);
                        if (!ok) failures.Add($"level {level}: {n} at {p} is not " + (floating ? "within jump reach" : "on a reachable platform"));
                    }
                });
            }
            Assert.That(checkedTargets, Is.GreaterThan(30), "the target filter must match real actors");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        /// <summary>A gate wall that stops short of the ground could be walked under.</summary>
        [UnityTest]
        public IEnumerator GateWallsReachAFloor()
        {
            var failures = new List<string>();
            for (int level = 1; level <= 12; level++)
            {
                yield return Begin(level, (m, r) =>
                {
                    var surfaces = Surfaces(r);
                    foreach (var platform in r.transform.Find("PalaceGeometry").GetComponentsInChildren<PalacePlatform>(true))
                    {
                        if (platform.Surface != PalaceSurface.Gate) continue;
                        Vector2 pos = platform.GetComponent<AxStaticBody2D>().Position;
                        float bottom = pos.y + platform.Size.y;
                        float x = pos.x + platform.Size.x * 0.5f;
                        if (!surfaces.Any(s => x >= s.Left - 1f && x <= s.Right + 1f && Mathf.Abs(s.Top - bottom) < 8f))
                            failures.Add($"level {level}: gate {platform.name} bottom {bottom} does not meet a floor");
                    }
                });
            }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        private static AbilityGate Gate(GameObject root, string name) =>
            root.GetComponentsInChildren<AbilityGate>(true).First(g => g.name == name);

        /// <summary>Level 2 fire only yields to dousing and rubble only to a slam.</summary>
        [UnityTest]
        public IEnumerator Level2FireNeedsOceanusAndRubbleNeedsTitan()
        {
            yield return Begin(2, (m, r) =>
            {
                var fire = Gate(r, "FireCorridor1");
                var rubble = Gate(r, "MembraneRubble");
                OperativeRoster.Current.Unlock("Oceanus");
                OperativeRoster.Current.Unlock("Apex Titan");
                Assert.That(fire.ReceiveAbility("slam", fire.Position + new Vector2(-100f, -50f), 1f), Is.False);
                Assert.That(fire.ReceiveAbility("douse", fire.Position + new Vector2(-100f, -50f), 1f), Is.True);
                Assert.That(rubble.ReceiveAbility("douse", rubble.Position + new Vector2(-100f, -50f), 1f), Is.False);
                Assert.That(rubble.ReceiveAbility("slam", rubble.Position + new Vector2(-100f, -50f), 1f), Is.True);
            });
        }

        /// <summary>The Level 3 relay rejects resonance until every prerequisite is done, then blacks out comms.</summary>
        [UnityTest]
        public IEnumerator Level3RelayBlacksOutCommsForPhoeniciaOnly()
        {
            yield return Begin(3, (m, r) =>
            {
                var mission = (NeonRustMission)m;
                var relay = Gate(r, "CommRelay");
                Assert.That(relay.ReceiveAbility("slam", relay.Position, 1f), Is.False);
                Assert.That(relay.ReceiveAbility("resonate", relay.Position, 1f), Is.False);
                Assert.That(mission.CommsBlackedOut, Is.False);
                int[] groups = { 3, 4, 3, 2, 4, 5, 5 };
                for (int s = 1; s <= 7; s++)
                    for (int g = 1; g <= groups[s - 1]; g++) mission.CompleteCombatEvent($"encounter:s{s}-{g}");
                foreach (string id in new[] { "shipment:freight", "shipment:runoff", "recruit:aura", "lesson:aura", "shipment:harmonic",
                             "uplink:west", "uplink:east", "coupler:west", "coupler:east" })
                    mission.CompleteCombatEvent(id);
                mission.CompleteCombatEvent("encounter:s7-4");
                mission.CompleteCombatEvent("encounter:s7-5");
                Assert.That(relay.ReceiveAbility("resonate", relay.Position + new Vector2(-150f, 0f), 1f), Is.True);
                Assert.That(mission.CommsBlackedOut, Is.True);
            });
        }

        /// <summary>Levels 3 and 4 each have an always-on lethal laser curtain.</summary>
        [UnityTest]
        public IEnumerator Level3And4LaserCurtainsAreLethalWithoutPhase()
        {
            foreach (int level in new[] { 3, 4 })
            {
                yield return Begin(level, (m, r) =>
                {
                    Assert.That(r.GetComponentsInChildren<CyberLaserGrid2D>(true).Any(l => l.AlwaysActive && l.Damage >= 999f), Is.True,
                        $"level {level} needs a lethal laser curtain");
                    Assert.That(m.Player.IsPhased, Is.False);
                });
            }
        }

        /// <summary>Reaching the Level 4 arena without the objectives spawns no boss and opens no crossing.</summary>
        [UnityTest]
        public IEnumerator Level4ArenaRequiresObjectives()
        {
            yield return Begin(4, (m, r) =>
            {
                var mission = (ShatteredAegisMission)m;
                m.Player.ResetAtCheckpoint(new Vector2(22000f, 554f));
                m.StepPhysics(0.016f);
                Assert.That(mission.Boss, Is.Null);
                Assert.That(r.GetComponentsInChildren<PalacePlatform>(true).First(p => p.name == "BorderWall").IsOpen, Is.False);
                Assert.That(mission.BossDefeated, Is.False);
            });
        }
    }
}
