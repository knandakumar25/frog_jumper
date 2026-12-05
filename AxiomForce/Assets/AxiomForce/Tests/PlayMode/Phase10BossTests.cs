using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    /// <summary>PlayMode tests for Phase 10 enemies, Vanguard-X Overdrive phase shift, hazards, and later bosses.</summary>
    public class Phase10BossTests
    {
        private GameObject? _root;

        [SetUp]
        public void SetUp()
        {
            GodotPhysicsWorld.Reset();
            _root = new GameObject("Phase10TestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            GodotPhysicsWorld.Reset();
        }

        [UnityTest]
        public IEnumerator CyberBossMechTransitionsToOverdriveAtHalfHealth()
        {
            var prefab = Resources.Load<GameObject>("Phase10/cyber_boss_mech_2d");
            Assert.That(prefab, Is.Not.Null);
            var go = Object.Instantiate(prefab!, _root!.transform);
            var boss = go.GetComponent<CyberBossMech2D>();
            yield return null;

            Assert.That(boss.CurrentPhase, Is.EqualTo(1));
            boss.TakeDamage(150f); // 300 -> 150 (50% HP triggers Overdrive)
            Assert.That(boss.CurrentPhase, Is.EqualTo(2));
            Assert.That(boss.CurrentHealth, Is.EqualTo(150f));

            boss.TakeDamage(150f);
            Assert.That(boss.IsDying, Is.True);
        }

        [UnityTest]
        public IEnumerator HazardsCycleActiveAndInactiveOnSchedule()
        {
            var floorPrefab = Resources.Load<GameObject>("Phase10/cyber_hazard_floor_2d");
            var laserPrefab = Resources.Load<GameObject>("Phase10/cyber_laser_grid_2d");
            var floor = Object.Instantiate(floorPrefab!, _root!.transform).GetComponent<CyberHazardFloor2D>();
            var laser = Object.Instantiate(laserPrefab!, _root!.transform).GetComponent<CyberLaserGrid2D>();
            yield return null;

            Assert.That(floor.IsSurging, Is.True);
            floor.Step(3.1f);
            Assert.That(floor.IsSurging, Is.False);
            floor.Step(2.1f);
            Assert.That(floor.IsSurging, Is.True);

            Assert.That(laser.IsLaserActive, Is.True);
            laser.Step(2.6f);
            Assert.That(laser.IsLaserActive, Is.False);
        }

        [UnityTest]
        public IEnumerator LaterBossClampsAtPhaseFloorWhenDefendersBlock()
        {
            var go = new GameObject("AeroBoss");
            go.transform.SetParent(_root!.transform, false);
            var boss = go.AddComponent<AeroCenturionBoss2D>();
            boss.PhaseAcceptance = _ => false;
            yield return null;

            boss.TakeDamage(500f);
            // Clamped at 70% of 480 = 336 while PhaseBlocked is true
            Assert.That(boss.CurrentHealth, Is.EqualTo(336f).Within(0.01f));
            Assert.That(boss.CurrentPhase, Is.EqualTo(1));
            Assert.That(boss.PhaseBlocked, Is.True);

            boss.PhaseAcceptance = _ => true;
            boss.TakeDamage(0f);
            Assert.That(boss.CurrentPhase, Is.EqualTo(2));
            Assert.That(boss.PhaseBlocked, Is.False);
        }
    }
}
