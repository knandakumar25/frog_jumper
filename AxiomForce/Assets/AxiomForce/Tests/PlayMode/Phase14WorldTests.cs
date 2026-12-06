#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    public sealed class Phase14WorldTests
    {
        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        [TearDown]
        public void TearDown()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        [UnityTest]
        public IEnumerator NeoKyotoWorldInitializesChunksWeatherAndWaypoint()
        {
            var go = new GameObject("NeoKyotoWorld");
            var world = go.AddComponent<NeoKyotoWorld>();
            yield return null;

            Assert.That(world.CurrentWeather, Is.EqualTo(NeoKyotoWorld.WeatherState.Clear));
            world.AdvanceTime(25.0);
            Assert.That(world.CurrentWeather, Is.EqualTo(NeoKyotoWorld.WeatherState.Rain));

            var wp = new WorldPoint(64200, 64100);
            world.SetWaypoint(wp);
            Assert.That(world.State.Waypoint, Is.EqualTo(wp));

            if (go != null) Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator ExplorationPlayerMovesDodgesAndTracksVitals()
        {
            var go = new GameObject("ExplorationPlayer");
            var player = go.AddComponent<ExplorationPlayer>();
            player.MovementEnabled = true;
            yield return null;

            Vector2 start = player.Position;
            player.Step(0.1, new Vector2(1f, 0f), false, true, false, false, false);
            Assert.That(player.IsDodging, Is.True);
            Assert.That(player.Position.x, Is.GreaterThan(start.x));

            // Incoming damage ignored while dodging
            player.TakeDamage(50f);
            Assert.That(player.CurrentHealth, Is.EqualTo(100f));

            if (go != null) Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator IsometricAndCityOperationsInitializeAndAdvanceObjectives()
        {
            var isoGo = new GameObject("IsometricMission");
            var iso = isoGo.AddComponent<IsometricMission>();
            yield return null;
            Assert.That(iso.Player, Is.Not.Null);
            Assert.That(iso.BeaconNeutralized, Is.False);

            var beirutGo = new GameObject("BeirutOp");
            var beirut = beirutGo.AddComponent<BeirutBroadcastTowerMission>();
            var kyotoGo = new GameObject("KyotoOp");
            var kyoto = kyotoGo.AddComponent<KyotoKamoLocksMission>();
            yield return null;

            Assert.That(beirut.BeaconDestroyed, Is.False);
            Assert.That(kyoto.BeaconDestroyed, Is.False);

            if (isoGo != null) Object.Destroy(isoGo);
            if (beirutGo != null) Object.Destroy(beirutGo);
            if (kyotoGo != null) Object.Destroy(kyotoGo);
        }
    }
}
