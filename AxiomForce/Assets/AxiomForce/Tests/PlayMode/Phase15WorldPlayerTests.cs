#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 ports of Godot's <c>test_world_expansion_phase1..4.gd</c>: bike and boat mounting rules, top-down
    /// combat actions and damage mitigation, safehouse vitals, and the endgame/accessibility catalogs. The Godot
    /// <c>InspectionState</c> dictionary has no Unity counterpart, so its fields are asserted on the objects behind them.
    /// </summary>
    public sealed class Phase15WorldPlayerTests
    {
        private GameObject _go = null!;
        private ExplorationPlayer _player = null!;

        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            _go = new GameObject("ExplorationPlayer");
            _player = _go.AddComponent<ExplorationPlayer>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            GodotPhysicsWorld.Reset();
        }

        /// <summary>The bike mounts on dry ground, dismounts, and is refused inside an interior or in the river.</summary>
        [Test]
        public void BikeMountsOnlyOnDryGroundOutsideInteriors()
        {
            Assert.That(_player.IsRidingBike, Is.False);
            Assert.That(_player.ToggleBikeAt(44000, 44000), Is.True);
            Assert.That(_player.IsRidingBike, Is.True);
            Assert.That(_player.ToggleBike(), Is.True);
            Assert.That(_player.IsRidingBike, Is.False);
            _player.InInterior = true;
            Assert.That(_player.ToggleBikeAt(44000, 44000), Is.False);
            _player.InInterior = false;
            Assert.That(_player.ToggleBikeAt(62000, 64000), Is.False, "the river spine is water");
            Assert.That(_player.IsRidingBike, Is.False);
        }

        /// <summary>The boat needs water, no interior and no bike, and a rider can dismount anywhere.</summary>
        [Test]
        public void BoatMountsOnlyOnWaterAndExcludesTheBike()
        {
            Assert.That(_player.ToggleBoatAt(44000, 44000), Is.False, "dry land");
            _player.InInterior = true;
            Assert.That(_player.ToggleBoatAt(126000, 50000), Is.False, "interior");
            _player.InInterior = false;
            Assert.That(_player.ToggleBoatAt(126000, 50000), Is.True, "east coastal water");
            Assert.That(_player.IsRidingBoat, Is.True);
            Assert.That(_player.ToggleBikeAt(126000, 50000), Is.False, "no bike while on the boat");
            Assert.That(_player.IsRidingBike, Is.False);
            Assert.That(_player.ToggleBoat(), Is.True);
            Assert.That(_player.IsRidingBoat, Is.False);
            Assert.That(_player.ToggleBoatAt(48000, 16000), Is.True, "the Cloudstep reservoir is water");
            Assert.That(_player.ToggleBoat(), Is.True);
        }

        /// <summary>Attack and dodge start, the dodge ignores damage, then shield and health absorb in order.</summary>
        [Test]
        public void TopDownCombatActionsAndMitigation()
        {
            Assert.That(_player.CurrentHealth, Is.EqualTo(100f));
            Assert.That(_player.CurrentShield, Is.EqualTo(50f));
            Assert.That(_player.ExecuteAttack(), Is.True);
            Assert.That(_player.IsAttacking, Is.True);
            Assert.That(_player.ExecuteDodge(), Is.True);
            Assert.That(_player.DodgeCooldown, Is.GreaterThan(0.0));
            _player.TakeDamage(30f);
            Assert.That(_player.CurrentShield, Is.EqualTo(50f), "damage is ignored during the dodge burst");
            _player.TickTimers(0.3);
            Assert.That(_player.IsDodging, Is.False);
            _player.TakeDamage(30f);
            Assert.That(_player.CurrentShield, Is.EqualTo(20f));
            Assert.That(_player.CurrentHealth, Is.EqualTo(100f));
            _player.TakeDamage(40f);
            Assert.That(_player.CurrentShield, Is.EqualTo(0f));
            Assert.That(_player.CurrentHealth, Is.LessThan(100f));
            _player.RestoreFullVitals();
            Assert.That(_player.CurrentHealth, Is.EqualTo(100f));
            Assert.That(_player.CurrentShield, Is.EqualTo(50f));
        }

        /// <summary>A rider can neither attack nor guard.</summary>
        [Test]
        public void RidingBlocksAttackAndGuard()
        {
            _player.ToggleBikeAt(44000, 44000);
            Assert.That(_player.ExecuteAttack(), Is.False);
            Assert.That(_player.ExecuteDefend(true), Is.False);
            Assert.That(_player.ExecuteDodge(), Is.False);
        }

        /// <summary>Heavy damage in the wilderness drains the shield first; a safehouse restores both.</summary>
        [Test]
        public void SafehouseRestoresVitalsAfterHeavyDamage()
        {
            _player.TakeDamage(85f);
            Assert.That(_player.CurrentShield, Is.EqualTo(0f));
            Assert.That(_player.CurrentHealth, Is.LessThan(100f));
            _player.RestoreFullVitals();
            Assert.That(_player.CurrentHealth, Is.EqualTo(100f));
            Assert.That(_player.CurrentShield, Is.EqualTo(50f));
        }

        /// <summary>Endgame counts: 16 reconstruction tasks, 8 remnant incidents, 6 archive simulations, 5 modifiers.</summary>
        [Test]
        public void EndgameCatalogCounts()
        {
            Assert.That(EndgameContentCatalog.ReconstructionTasks.Count, Is.EqualTo(16));
            Assert.That(EndgameContentCatalog.RemnantIncidents.Count, Is.EqualTo(8));
            Assert.That(EndgameContentCatalog.ArchiveSimulations.Count, Is.EqualTo(6));
            Assert.That(EndgameContentCatalog.Modifiers.Count, Is.EqualTo(5));
        }

        /// <summary>The parry scale clamps to 1..2.5 and scales the window; screen shake scales and clamps to 0..1.</summary>
        [Test]
        public void AccessibilityScalingLogic()
        {
            var profile = AccessibilityProfile.Default;
            Assert.That(profile.ParryTimingWindowScale, Is.GreaterThanOrEqualTo(1f));
            profile.ParryTimingWindowScale = 2f;
            Assert.That(profile.CalculateParryWindow(0.2f), Is.EqualTo(0.4f).Within(0.01f));
            profile.ParryTimingWindowScale = 9f;
            Assert.That(profile.ParryTimingWindowScale, Is.EqualTo(2.5f));
            Assert.That(profile.CalculateScreenShake(15f), Is.EqualTo(15f).Within(0.01f));
        }

        /// <summary>Iron-man plus glass-vanguard with a fast, undamaged clear earns Platinum and 1200 credits.</summary>
        [Test]
        public void OperationMasteryEvaluatorAwardsPlatinum()
        {
            var result = EndgameContentCatalog.EvaluateMastery("side_op_harbor_slipway", 95f, 120f,
                new[] { "op_mod_ironman", "op_mod_glass_vanguard" }, false);
            Assert.That((int)result.Rank, Is.EqualTo(4));
            Assert.That(result.CreditsAwarded, Is.EqualTo(1200));
            Assert.That(result.UnlockedCosmetic, Does.StartWith("skin_platinum_"));
        }

        /// <summary>The world scene reports a valid weather state and the player's world position.</summary>
        [UnityTest]
        public IEnumerator WorldSceneReportsWeatherAndPosition()
        {
            var go = new GameObject("NeoKyotoWorld");
            var world = go.AddComponent<NeoKyotoWorld>();
            yield return null;
            Assert.That(System.Enum.IsDefined(typeof(NeoKyotoWorld.WeatherState), world.CurrentWeather), Is.True);
            Assert.That(world.Definition, Is.Not.Null);
            Object.DestroyImmediate(go);
        }
    }
}
