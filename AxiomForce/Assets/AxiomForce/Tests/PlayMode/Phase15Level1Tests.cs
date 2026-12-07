#nullable enable
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 ports of Godot's <c>test_level1_2d_cyber_shogun.gd</c> and <c>test_phase4_hazards_and_audio.gd</c>:
    /// Level 1's platformer world, its parry lesson, shield, checkpoints and chasm recovery, and the hazard defaults.
    /// </summary>
    public sealed class Phase15Level1Tests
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

        private static PalaceMission Level1(out GameObject root)
        {
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            root = new GameObject("level1");
            return root.AddComponent<PalaceMission>();
        }

        private static void Move(CyberShogun player, Vector2 position) =>
            player.GetComponent<GodotCharacterBody2D>().Position = position;

        /// <summary>Raises the player's <c>ParryDeflected</c> event, which only the player itself can fire in play.</summary>
        private static void Deflect(CyberShogun player)
        {
            var field = typeof(CyberShogun).GetField("ParryDeflected", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "ParryDeflected backing field");
            ((System.Action<Component?>?)field!.GetValue(player))?.Invoke(player);
        }

        private static Transform? FindDeep(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>Level 1 builds a platformer: operative, HUD, geometry, objectives and three fragments.</summary>
        [UnityTest]
        public IEnumerator Level1LoadsThePlatformerWorld()
        {
            var mission = Level1(out var root);
            yield return null;
            Assert.That(mission.Player, Is.Not.Null);
            Assert.That(root.GetComponentInChildren<CyberCombatHud>(true), Is.Not.Null);
            foreach (string name in new[] { "DojoGate", "SkyFerry", "DemolitionBeacon", "DataBlade", "ExtractionGate" })
                Assert.That(FindDeep(root.transform, name), Is.Not.Null, name);
            Assert.That(mission.FragmentTotal, Is.EqualTo(3));
            Object.DestroyImmediate(root);
        }

        /// <summary>Every operative keeps its registry profile in the platformer controller.</summary>
        [UnityTest]
        public IEnumerator AllSixOperativesKeepTheirProfiles()
        {
            var mission = Level1(out var root);
            yield return null;
            foreach (string operative in new[] { "Cyber Shogun", "Oceanus", "Surya Prime", "Mirage Blade", "Apex Titan", "Aura Phoenicia" })
            {
                mission.Player!.ApplyOperativeProfile(operative);
                Assert.That(mission.Player.ActiveProfile.DisplayName, Is.EqualTo(operative));
            }
            Object.DestroyImmediate(root);
        }

        /// <summary>The beacon is shielded until two parried shots overload it; then the gate and the Data-Blade unlock.</summary>
        [UnityTest]
        public IEnumerator BeaconOpensTheGateAndUnlocksTheDataBlade()
        {
            var mission = Level1(out var root);
            yield return null;
            var player = mission.Player!;
            var beacon = FindDeep(root.transform, "DemolitionBeacon")!.GetComponent<PalaceObjective>();
            var blade = FindDeep(root.transform, "DataBlade")!.GetComponent<PalaceObjective>();

            Move(player, blade.Position + new Vector2(0f, -60f));
            mission.CollectNearbyObjectives();
            Assert.That(mission.DataBladeRecovered, Is.False);

            beacon.TakeDamage(1000f);   // shield up: strikes do nothing
            Assert.That(mission.BeaconNeutralized, Is.False);
            Assert.That(beacon.Shielded, Is.True);

            Move(player, beacon.Position + new Vector2(-200f, -50f));
            Deflect(player);
            Deflect(player);
            Assert.That(beacon.Shielded, Is.False);
            beacon.TakeDamage(1000f);
            Assert.That(mission.BeaconNeutralized, Is.True);

            Move(player, blade.Position + new Vector2(0f, -60f));
            mission.CollectNearbyObjectives();
            Assert.That(mission.DataBladeRecovered, Is.True);
            yield return null;
            Assert.That(mission.CurrentObjective.ToLowerInvariant(), Does.Contain("extraction"));
            Object.DestroyImmediate(root);
        }

        /// <summary>A parry too far from the beacon does not count toward its shield.</summary>
        [UnityTest]
        public IEnumerator DistantParryDoesNotOverloadTheShield()
        {
            var mission = Level1(out var root);
            yield return null;
            var beacon = FindDeep(root.transform, "DemolitionBeacon")!.GetComponent<PalaceObjective>();
            Move(mission.Player!, new Vector2(300f, 550f));
            Deflect(mission.Player!);
            Assert.That(beacon.Shielded, Is.True);
            Object.DestroyImmediate(root);
        }

        /// <summary>The squad is Shogun alone; his parry lesson appears near the lesson marker and completes on use.</summary>
        [UnityTest]
        public IEnumerator Level1TeachesParryWithASoloSquad()
        {
            var mission = Level1(out var root);
            yield return null;
            var lesson = FindDeep(root.transform, "ParryLesson")!.GetComponent<RecruitBeat>();
            Assert.That(OperativeRoster.Current.Unlocked.Count, Is.EqualTo(1));
            Assert.That(lesson.Triggered, Is.False);
            Move(mission.Player!, lesson.Position + new Vector2(0f, -50f));
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Assert.That(lesson.Triggered, Is.True);
            Assert.That(mission.PromptText.ToUpperInvariant(), Does.Contain("KINETIC PARRY"));
            mission.Player!.TriggerSignatureAbility();
            Assert.That(lesson.Completed, Is.True);
            Assert.That(mission.PromptText, Is.EqualTo(""));
            Object.DestroyImmediate(root);
        }

        /// <summary>Falling into a chasm returns the operative to the active checkpoint.</summary>
        [UnityTest]
        public IEnumerator ChasmFallRecoversAtTheCheckpoint()
        {
            var mission = Level1(out var root);
            yield return null;
            Vector2 checkpoint = mission.CheckpointPosition;
            Move(mission.Player!, new Vector2(1300f, 1200f));
            for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
            Vector2 now = mission.Player!.GetComponent<GodotCharacterBody2D>().Position;
            Assert.That(now.y, Is.LessThan(900f));
            Assert.That(Vector2.Distance(now, checkpoint), Is.LessThan(200f));
            Object.DestroyImmediate(root);
        }

        /// <summary>Reaching a shrine stores it as the new respawn point.</summary>
        [UnityTest]
        public IEnumerator ShrineUpdatesTheCheckpoint()
        {
            var mission = Level1(out var root);
            yield return null;
            var shrine = FindDeep(root.transform, "ShrineGorge")!.GetComponent<PalaceObjective>();
            Move(mission.Player!, shrine.Position + new Vector2(0f, -50f));
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            Assert.That(shrine.Activated, Is.True);
            Assert.That(Mathf.Abs(mission.CheckpointPosition.x - shrine.Position.x), Is.LessThan(5f));
            Object.DestroyImmediate(root);
        }

        /// <summary>Hazard defaults from Phase 4: laser grid length, damage and state; surge floor width, damage and state.</summary>
        [UnityTest]
        public IEnumerator HazardPrefabsCarryTheirDefaults()
        {
            var laserPrefab = Resources.Load<GameObject>("Phase10/cyber_laser_grid_2d");
            var floorPrefab = Resources.Load<GameObject>("Phase10/cyber_hazard_floor_2d");
            Assert.That(laserPrefab, Is.Not.Null);
            Assert.That(floorPrefab, Is.Not.Null);
            var laser = Object.Instantiate(laserPrefab!).GetComponent<CyberLaserGrid2D>();
            var floor = Object.Instantiate(floorPrefab!).GetComponent<CyberHazardFloor2D>();
            yield return null;
            Assert.That(laser.BeamLength, Is.EqualTo(240f));
            Assert.That(laser.Damage, Is.EqualTo(25f));
            Assert.That(laser.IsLaserActive, Is.True);
            Assert.That(floor.FloorWidth, Is.EqualTo(200f));
            Assert.That(floor.Damage, Is.EqualTo(20f));
            Assert.That(floor.IsSurging, Is.True);
            Object.DestroyImmediate(laser.gameObject);
            Object.DestroyImmediate(floor.gameObject);
        }
    }
}
