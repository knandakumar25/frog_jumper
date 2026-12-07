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
    /// Phase 15 port of the core of Godot's <c>test_wildfire_gameplay.gd</c> (mission 2): local encounter activation,
    /// rescue and fire rules, the shielded siege battery, artillery targeting, recruit ordering and extraction gating.
    /// The aftermath and scorecard replay of the Godot file is covered by the cutscene and scorecard suites.
    /// </summary>
    public sealed class Phase15WildfireGameplayTests
    {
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

        /// <summary>A fresh solo-Shogun mission 2 with its arrival intro skipped, as the Godot suite does.</summary>
        private static ConcreteWildfireMission Mission(out GameObject root)
        {
            CampaignProgress.PrepareMission(2, "Cyber Shogun");
            root = new GameObject("level2");
            var mission = root.AddComponent<ConcreteWildfireMission>();
            return mission;
        }

        private static IEnumerator Start(ConcreteWildfireMission mission, GameObject root)
        {
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
        }

        private static T Actor<T>(GameObject root, string name) where T : Component
        {
            var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            Assert.That(t, Is.Not.Null, name);
            return t!.GetComponent<T>();
        }

        private static void Place(ConcreteWildfireMission mission, Vector2 position) =>
            mission.Player.GetComponent<GodotCharacterBody2D>().Position = position;

        /// <summary>Defeats every living member of an encounter through their production damage path.</summary>
        private static void Defeat(GameObject root, string id)
        {
            var encounter = Actor<WildfireEncounter>(root, "Encounter_" + id);
            encounter.Activate();
            foreach (var enemy in encounter.GetComponentsInChildren<IDamageable>(true).ToArray())
                enemy.TakeDamage(1000f);
        }

        /// <summary>No group is awake globally; crossing one local boundary wakes just that formation, and a cleared one never respawns.</summary>
        [UnityTest]
        public IEnumerator EncounterBoundariesAndCompletedGroupsNeverRespawn()
        {
            var mission = Mission(out var root);
            yield return Start(mission, root);
            var parry = Actor<WildfireEncounter>(root, "Encounter_road-parry");
            Assert.That(parry.Active, Is.False);
            Place(mission, new Vector2(800f, 554f));
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Assert.That(parry.Active, Is.True);
            Assert.That(Actor<WildfireEncounter>(root, "Encounter_road-dash").Active, Is.False);
            Defeat(root, "road-parry");
            yield return null;
            parry.ResetIncomplete();
            parry.Activate();
            Assert.That(parry.Completed, Is.True);
            Assert.That(parry.GetComponentsInChildren<IDamageable>(true).Length, Is.EqualTo(0));
            Object.DestroyImmediate(root);
        }

        /// <summary>Dousing alone cannot release civilians; once combat is cleared the route is permanently safe.</summary>
        [UnityTest]
        public IEnumerator RescueRequiresCombatAndFireThenSecuresTheRoute()
        {
            var mission = Mission(out var root);
            yield return Start(mission, root);
            var fire = Actor<AbilityGate>(root, "ResidentialRouteFire");
            var group = Actor<WildfireRescueGroup>(root, "Rescue_residential");
            fire.ReceiveAbility("douse", fire.Position + new Vector2(-180f, -50f), 1f);
            group.StepPhysics(0.1f);
            Assert.That(group.RouteSecured, Is.False);
            Defeat(root, "residential-route");
            group.StepPhysics(0.1f);
            Assert.That(group.RouteSecured, Is.True);
            Assert.That(fire.PermanentlySafe, Is.True);
            fire.StepPhysics(12f);
            Assert.That(fire.Cleared, Is.True, "a secured route never reignites");
            group.StepPhysics(6f);
            group.StepPhysics(6f);
            Assert.That(group.Evacuated, Is.True);
            Assert.That(mission.CivilianGroupsEvacuated, Is.EqualTo(1));
            Object.DestroyImmediate(root);
        }

        /// <summary>Ordinary traversal fire is only doused for a while, and the wrong ability fails.</summary>
        [UnityTest]
        public IEnumerator TraversalFireReignitesAndWrongAbilitiesFail()
        {
            var mission = Mission(out var root);
            yield return Start(mission, root);
            var fire = Actor<AbilityGate>(root, "FireCorridor1");
            Assert.That(fire.SecureForEvacuation(), Is.False);
            Assert.That(fire.ReceiveAbility("slam", fire.Position, 1f), Is.False);
            Assert.That(fire.ReceiveAbility("douse", fire.Position + new Vector2(-200f, -50f), 1f), Is.True);
            fire.StepPhysics(8.1f);
            Assert.That(fire.Cleared, Is.False);
            Object.DestroyImmediate(root);
        }

        /// <summary>The core ignores damage until both distinct relays fall; destroying it stops the artillery for good.</summary>
        [UnityTest]
        public IEnumerator BatteryShieldNeedsBothRelaysAndStopsTheArtillery()
        {
            var mission = Mission(out var root);
            yield return Start(mission, root);
            var battery = Actor<WildfireBattery>(root, "SiegeBattery");
            var core = battery.Core;
            core.TakeDamage(1000f);
            Assert.That(core.CurrentHealth, Is.EqualTo(210f));
            var west = battery.Relays.First(r => r.name == "Relay_west");
            west.TakeDamage(1000f);
            west.TakeDamage(1000f);   // a repeated hit cannot remove the second charge
            Assert.That(core.ShieldCharges, Is.EqualTo(1));
            battery.Relays.First(r => r.name == "Relay_east").TakeDamage(1000f);
            Assert.That(core.Shielded, Is.False);
            core.TakeDamage(1000f);
            Assert.That(battery.Destroyed, Is.True);
            Assert.That(Actor<WildfireArtillery>(root, "Artillery").Stopped, Is.True);
            Assert.That(mission.ExtractionReady, Is.False);
            Object.DestroyImmediate(root);
        }

        /// <summary>The artillery rejects safe zones, locks its target, and cancels the warning when the player is recovered.</summary>
        [UnityTest]
        public IEnumerator ArtilleryLocksTargetRejectsSafeZonesAndCancelsOnRecovery()
        {
            var mission = Mission(out var root);
            yield return Start(mission, root);
            var artillery = Actor<WildfireArtillery>(root, "Artillery");
            foreach (var point in new[] { new Vector2(5400f, 554f), new Vector2(5700f, 554f), new Vector2(9800f, 554f), new Vector2(15600f, 554f), new Vector2(28300f, 554f) })
                Assert.That(artillery.TryWarn(point), Is.False, point.ToString());
            Assert.That(artillery.TryWarn(new Vector2(2900f, 554f)), Is.True);
            Assert.That(artillery.WarningRemaining, Is.GreaterThanOrEqualTo(2f));
            Vector2 target = artillery.LockedTarget;
            Place(mission, new Vector2(3000f, 554f));
            artillery.StepPhysics(0.1f);
            Assert.That(artillery.LockedTarget, Is.EqualTo(target));
            Place(mission, new Vector2(3000f, 3000f));
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            Assert.That(artillery.WarningRemaining, Is.EqualTo(0f));
            Assert.That(mission.Player.GetComponent<GodotCharacterBody2D>().Position.y, Is.LessThan(1000f));
            Object.DestroyImmediate(root);
        }

        /// <summary>Recruits come before the gates that need them, so a solo Shogun can always progress.</summary>
        [UnityTest]
        public IEnumerator RecruitsPrecedeTheirRequiredGates()
        {
            var mission = Mission(out var root);
            yield return Start(mission, root);
            Assert.That(Actor<RecruitBeat>(root, "OceanusJoins").Position.x, Is.LessThan(Actor<AbilityGate>(root, "FireCorridor1").Position.x));
            Assert.That(Actor<RecruitBeat>(root, "TitanJoins").Position.x, Is.LessThan(Actor<AbilityGate>(root, "TitanPracticeRubble").Position.x));
            Object.DestroyImmediate(root);
        }

        /// <summary>Walking into the last portal cannot skip rescues, spires, relays or the final barrier.</summary>
        [UnityTest]
        public IEnumerator ExtractionPortalRejectsAnIncompleteMission()
        {
            var mission = Mission(out var root);
            yield return Start(mission, root);
            Place(mission, new Vector2(35100f, 554f));
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Assert.That(mission.MissionComplete, Is.False);
            Assert.That(mission.ExtractionReady, Is.False);
            Object.DestroyImmediate(root);
        }
    }
}
