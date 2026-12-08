#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    public sealed class Phase11MissionTests
    {
        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            AxPhysicsWorld.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            AxPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        /// <summary>
        /// Missions 2 to 4 open with an arrival intro that freezes the mission (the original did the same; its tests call Finish on
        /// the intro node first). Finishing it returns the mission to normal play for the checks below.
        /// </summary>
        private static void FinishArrival(CodeLevel mission, GameObject root)
        {
            // The intro finishes itself at once when its art cannot be loaded, so only an intro still running is finished here.
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            Assert.That(mission.ArrivalActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator PalaceMissionBuildsGeometryBeaconBladeAndExtraction()
        {
            var root = new GameObject("level1");
            var mission = root.AddComponent<PalaceMission>();
            yield return null;

            Assert.That(mission.Player, Is.Not.Null);
            Assert.That(mission.BeaconNeutralized, Is.False);
            Assert.That(mission.DataBladeRecovered, Is.False);
            Assert.That(mission.FragmentTotal, Is.EqualTo(3));

            var beacon = root.transform.Find("Actors/DemolitionBeacon")?.GetComponent<PalaceObjective>();
            Assert.That(beacon, Is.Not.Null);
            Assert.That(beacon!.Shielded, Is.True);
            Assert.That(beacon.ShieldCharges, Is.EqualTo(2));

            // Overload both shield charges, then destroy beacon.
            Assert.That(beacon.HitShield(), Is.False);
            Assert.That(beacon.HitShield(), Is.True);
            beacon.TakeDamage(210f);
            Assert.That(mission.BeaconNeutralized, Is.True);

            var gate = root.transform.Find("PalaceGeometry/DojoGate")?.GetComponent<PalacePlatform>();
            Assert.That(gate, Is.Not.Null);
            Assert.That(gate!.IsOpen, Is.True);

            Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator ConcreteWildfireMissionTracksRescuesSpiresAndBattery()
        {
            var root = new GameObject("level2");
            var mission = root.AddComponent<ConcreteWildfireMission>();
            yield return null;
            FinishArrival(mission, root);

            Assert.That(mission.Player, Is.Not.Null);
            Assert.That(mission.Artillery, Is.Not.Null);
            Assert.That(mission.Battery, Is.Not.Null);
            Assert.That(mission.SpiresDisabled, Is.EqualTo(0));
            Assert.That(mission.CivilianGroupsEvacuated, Is.EqualTo(0));
            Assert.That(mission.ExtractionReady, Is.False);

            // Artillery rejects safe areas outside lanes and locks inside lanes.
            Assert.That(mission.Artillery.TryWarn(new Vector2(200f, 550f)), Is.False);
            Assert.That(mission.Artillery.TryWarn(new Vector2(2800f, 400f)), Is.True);
            mission.Artillery.CancelPending();
            Assert.That(mission.Artillery.WarningRemaining, Is.EqualTo(0f));

            Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator NeonRustMissionInitializesSectorsAndSeals()
        {
            var root = new GameObject("level3");
            var mission = root.AddComponent<NeonRustMission>();
            yield return null;
            FinishArrival(mission, root);

            Assert.That(mission.Player, Is.Not.Null);
            Assert.That(mission.CommsBlackedOut, Is.False);
            Assert.That(mission.ExtractionReady, Is.False);
            Assert.That(NeonRustMission.RouteFloor(200f), Is.EqualTo(600f));
            Assert.That(NeonRustMission.RouteFloor(35000f), Is.EqualTo(-500f));

            Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator ShatteredAegisMissionInitializesFortressRouteAndVents()
        {
            var root = new GameObject("level4");
            var mission = root.AddComponent<ShatteredAegisMission>();
            yield return null;
            FinishArrival(mission, root);

            Assert.That(mission.Player, Is.Not.Null);
            Assert.That(mission.BossDefeated, Is.False);
            Assert.That(ShatteredAegisMission.RouteFloor(200f), Is.EqualTo(600f));
            Assert.That(ShatteredAegisMission.RouteFloor(15500f), Is.EqualTo(0f));

            Object.DestroyImmediate(root);
        }
    }
}
