#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 ports of the objective-ledger tests in Godot's <c>test_neon_rust_gameplay.gd</c> and
    /// <c>test_aegis_fortress.gd</c> (missions 3 and 4): defended targets, encounter caps and rewards, recruit
    /// prerequisites, fall recovery, the two gun routes, and checkpoint persistence. Seeded ledger events are diagnostic,
    /// as in the Godot suites. The aftermath and boss-arena replays are covered by the cutscene and boss suites.
    /// </summary>
    public sealed class Phase15LaterMissionGameplayTests
    {
        private static readonly string[] BeforeGun =
        {
            "encounter:s1-3", "interlock:approach", "encounter:s2-1", "encounter:s2-2", "recruit:surya", "lesson:bulwark",
            "crossing:bulwark", "encounter:s3-3", "coolant:intake", "encounter:s4-3",
        };

        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        private static T Actor<T>(GameObject root, string name) where T : Component
        {
            var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            Assert.That(t, Is.Not.Null, name);
            return t!.GetComponent<T>();
        }

        private static void Place(CodeLevel mission, Vector2 position) =>
            mission.Player.GetComponent<GodotCharacterBody2D>().Position = position;

        private static Vector2 Where(CodeLevel mission) => mission.Player.GetComponent<GodotCharacterBody2D>().Position;

        /// <summary>Starts a mission with its arrival intro finished through the public handoff.</summary>
        private static IEnumerator Begin<T>(int number, System.Action<T, GameObject> ready) where T : CodeLevel
        {
            CampaignProgress.PrepareMission(number, "Cyber Shogun");
            var root = new GameObject("level" + number);
            var mission = root.AddComponent<T>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            ready(mission, root);
            Object.DestroyImmediate(root);
        }

        private static void Defeat(GameObject root, string id)
        {
            var encounter = Actor<WildfireEncounter>(root, "Encounter_" + id);
            encounter.Activate();
            foreach (var enemy in encounter.GetComponentsInChildren<IDamageable>(true).ToArray()) enemy.TakeDamage(1000f);
        }

        private static void SeedToRelay(NeonRustMission m)
        {
            foreach (string id in new[] { "s2-4", "s3-3", "s5-4", "s6-5", "s7-1", "s7-2", "s7-3" }) m.CompleteCombatEvent("encounter:" + id);
            foreach (string id in new[] { "barrier:insertion", "shipment:freight", "shipment:runoff", "recruit:aura", "lesson:aura", "shipment:harmonic", "uplink:west", "uplink:east", "coupler:west", "coupler:east" })
                m.CompleteCombatEvent(id);
            m.CompleteCombatEvent("encounter:s7-4");
            m.CompleteCombatEvent("encounter:s7-5");
        }

        /// <summary>No correct ability bypasses live defenders; once they fall the target accepts exactly one use.</summary>
        [UnityTest]
        public IEnumerator NeonRustDefendedTargetsRejectWrongAndPrematureAbilities()
        {
            yield return Begin<NeonRustMission>(3, (m, r) =>
            {
                var shipment = Actor<AbilityGate>(r, "FreightShipment");
                Assert.That(shipment.ReceiveAbility("slam", shipment.Position, 1f), Is.False);
                Assert.That(shipment.ReceiveAbility("douse", shipment.Position, 1f), Is.False);
                Defeat(r, "s2-4");
                Assert.That(shipment.ReceiveAbility("slam", shipment.Position + new Vector2(-160f, -46f), 1f), Is.True);
                Assert.That(shipment.ReceiveAbility("slam", shipment.Position, 1f), Is.False, "the second use does nothing");
                Assert.That(m.HasCombatEvent("shipment:freight"), Is.True);
                Assert.That(m.HasCombatEvent("encounter:s2-1"), Is.False);
            });
        }

        /// <summary>Three living actors prevent a fourth member spawning; an incomplete retry cannot farm the first slot.</summary>
        [UnityTest]
        public IEnumerator NeonRustEncounterCapFiniteCompletionAndNoDuplicateRewards()
        {
            yield return Begin<NeonRustMission>(3, (m, r) =>
            {
                var first = Actor<WildfireEncounter>(r, "Encounter_s1-1");
                var second = Actor<WildfireEncounter>(r, "Encounter_s1-2");
                first.Activate();
                second.Activate();
                Assert.That(second.Active, Is.False, "the cap stops a second group");
                first.GetComponentsInChildren<IDamageable>(true)[0].TakeDamage(1000f);
                int score = r.GetComponentInChildren<LevelGameManager>(true).Points;
                first.ResetIncomplete();
                first.Activate();
                first.GetComponentsInChildren<IDamageable>(true).First(d => ((Component)d) != null).TakeDamage(1000f);
                Assert.That(r.GetComponentInChildren<LevelGameManager>(true).Points, Is.EqualTo(score), "no reward farming");
                Defeat(r, "s1-1");
                Assert.That(first.Completed, Is.True);
                first.ResetIncomplete();
                first.Activate();
                Assert.That(first.Active, Is.False, "a completed group never respawns");
            });
        }

        /// <summary>Aura cannot join before her prerequisites; Mirage cannot join before the relay.</summary>
        [UnityTest]
        public IEnumerator NeonRustRecruitPrerequisites()
        {
            yield return Begin<NeonRustMission>(3, (m, r) =>
            {
                var aura = Actor<RecruitBeat>(r, "PhoeniciaJoins");
                aura.Trigger();
                Assert.That(aura.Triggered, Is.False);
                SeedToRelay(m);
                aura.Trigger();
                var mirage = Actor<RecruitBeat>(r, "MirageJoins");
                mirage.Trigger();
                Assert.That(mirage.Triggered, Is.False);
            });
        }

        /// <summary>Fall recovery keeps every completed objective and the mission resumes.</summary>
        [UnityTest]
        public IEnumerator NeonRustRecoveryRetainsObjectives()
        {
            // Drives its own mission: recovery needs physics frames, which Begin's synchronous callback cannot wait for.
            CampaignProgress.PrepareMission(3, "Cyber Shogun");
            var root = new GameObject("level3");
            var mission = root.AddComponent<NeonRustMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            SeedToRelay(mission);
            foreach (string id in new[] { "shipment:freight", "shipment:runoff", "lesson:aura", "shipment:harmonic", "uplink:west", "uplink:east", "coupler:west", "coupler:east" })
            {
                Place(mission, new Vector2(200f, 3000f));
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Assert.That(mission.HasCombatEvent(id), Is.True, id);
                Assert.That(Where(mission).y, Is.LessThan(1000f));
                Assert.That(mission.GameplaySuspended, Is.False);
            }
            Assert.That(mission.CommsBlackedOut, Is.False);
            Object.DestroyImmediate(root);
        }

        /// <summary>Structural invariants: safe practice beam, seven shrines and thirty encounters.</summary>
        [UnityTest]
        public IEnumerator NeonRustPracticeBeamShrineAndEncounterCounts()
        {
            yield return Begin<NeonRustMission>(3, (m, r) =>
            {
                Assert.That(Actor<CyberLaserGrid2D>(r, "MiragePracticeBeam").Damage, Is.EqualTo(0f));
                var actors = r.transform.Find("Actors");
                Assert.That(actors, Is.Not.Null);
                int shrines = actors!.Cast<Transform>().Count(t => t.name.StartsWith("Shrine"));
                int encounters = actors.Cast<Transform>().Count(t => t.name.StartsWith("Encounter_"));
                Assert.That(shrines, Is.EqualTo(7));
                Assert.That(encounters, Is.EqualTo(30));
            });
        }

        /// <summary>Both Aegis gun routes converge on one ledger event and reject early or repeated abilities.</summary>
        [UnityTest]
        public IEnumerator AegisBothGunRoutesConvergeAndRejectPrematureOperation()
        {
            foreach (string route in new[] { "GunCoolant", "MaintenanceBreach" })
            {
                bool done = false;
                yield return Begin<ShatteredAegisMission>(4, (m, r) =>
                {
                    var gate = Actor<AbilityGate>(r, route);
                    string tag = gate.RequiredTag;
                    Vector2 origin = gate.Position + new Vector2(-150f, -46f);
                    Assert.That(gate.ReceiveAbility(tag, origin, 1f), Is.False, route + " early");
                    foreach (string e in BeforeGun) m.CompleteCombatEvent(e);
                    Assert.That(gate.ReceiveAbility(tag, origin, 1f), Is.True, route + " after the defenders");
                    Assert.That(m.HasCombatEvent("guns:western"), Is.True);
                    Assert.That(gate.ReceiveAbility(tag, origin, 1f), Is.False, route + " repeated");
                    done = true;
                });
                Assert.That(done, Is.True);
            }
        }

        /// <summary>Each Aegis checkpoint keeps progress, and a defeated Voss never respawns.</summary>
        [UnityTest]
        public IEnumerator AegisCheckpointsRetainProgressAndDefeatedVossStaysDown()
        {
            CampaignProgress.PrepareMission(4, "Cyber Shogun");
            var root = new GameObject("level4");
            var mission = root.AddComponent<ShatteredAegisMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            foreach (string e in BeforeGun.Concat(new[] { "guns:western", "lesson:blink", "encounter:s5-3", "curtain:inner", "boss:voss" }))
                mission.CompleteCombatEvent(e);
            foreach (var checkpoint in new[] { new Vector2(3950f, 554f), new Vector2(7850f, 554f), new Vector2(11900f, 554f), new Vector2(20750f, 554f), new Vector2(25100f, 554f) })
            {
                Place(mission, checkpoint);
                for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
                Vector2 saved = mission.CheckpointPosition;
                Assert.That(saved.x, Is.EqualTo(checkpoint.x).Within(1f), "checkpoint " + checkpoint.x);
                Place(mission, new Vector2(checkpoint.x, 3000f));
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Assert.That(Where(mission).x, Is.EqualTo(saved.x).Within(1f));
                Assert.That(mission.BossDefeated, Is.True);
                Assert.That(mission.HasCombatEvent("lesson:bulwark"), Is.True);
                Assert.That(mission.Boss, Is.Null);
            }
            Object.DestroyImmediate(root);
        }
    }
}
