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
    /// Phase 15 port of the original's <c>test_phase4_hazards_and_audio</c>: hazard defaults match the original scenes, and
    /// missions 2 to 4 each build at least two hazards (laser grids, surge floors or operative gates) under Actors.
    /// </summary>
    public sealed class Phase15HazardTests
    {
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

        /// <summary>Laser grid defaults: 240 long, 25 damage, active.</summary>
        [Test]
        public void LaserGridDefaultsMatchReference()
        {
            var go = new GameObject("laser");
            var laser = go.AddComponent<CyberLaserGrid2D>();
            Assert.That(laser.BeamLength, Is.EqualTo(240f));
            Assert.That(laser.Damage, Is.EqualTo(25f));
            Assert.That(laser.IsLaserActive, Is.True);
            Object.DestroyImmediate(go);
        }

        /// <summary>Hazard floor defaults: 200 wide, 20 damage, surging.</summary>
        [Test]
        public void HazardFloorDefaultsMatchReference()
        {
            var go = new GameObject("floor");
            var floor = go.AddComponent<CyberHazardFloor2D>();
            Assert.That(floor.FloorWidth, Is.EqualTo(200f));
            Assert.That(floor.Damage, Is.EqualTo(20f));
            Assert.That(floor.IsSurging, Is.True);
            Object.DestroyImmediate(go);
        }

        /// <summary>Missions 2, 3 and 4 each hold at least two hazards or operative gates under Actors.</summary>
        [UnityTest]
        public IEnumerator EarlyMissionsContainHazards()
        {
            foreach (int number in new[] { 2, 3, 4 })
            {
                CampaignProgress.PrepareMission(number, "Cyber Shogun");
                var root = new GameObject("level" + number);
                var type = typeof(CodeLevel).Assembly.GetType("AxiomForce." + (number == 2 ? "ConcreteWildfireMission" : number == 3 ? "NeonRustMission" : "ShatteredAegisMission"))!;
                var mission = (CodeLevel)root.AddComponent(type);
                yield return null;
                var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
                if (mission.ArrivalActive && intro != null) intro.Finish();
                yield return null;
                var actors = root.transform.Find("Actors");
                Assert.That(actors, Is.Not.Null, "mission " + number);
                int hazards = actors!.Cast<Transform>().Count(t =>
                    t.GetComponent<CyberLaserGrid2D>() != null || t.GetComponent<CyberHazardFloor2D>() != null || t.GetComponent<AbilityGate>() != null);
                Assert.That(hazards, Is.GreaterThanOrEqualTo(2), "mission " + number);
                Object.DestroyImmediate(root);
                AxPhysicsWorld.Reset();
                yield return null;
            }
        }
    }
}
