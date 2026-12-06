#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the catalog and progression checks in <c>test_level_selection_2d.gd</c>:
    /// the campaign has 12 missions with the expected scene paths, launching a mission rebuilds the squad
    /// for that point in the story, and the removed tutorial level stays removed.
    /// Not ported here: the per-button signal wiring and the button enable/disable states, which depend on
    /// the Unity front end's account gating (<c>FrontEndSelectors</c>) and are tracked in
    /// docs/PHASE15_PARITY_REPORT.md.
    /// </summary>
    public sealed class Phase15LevelSelectionTests
    {
        private GameObject? _globalHost;
        private Global? _global;

        /// <summary>Creates a throwaway <see cref="Global"/> so mission preparation has state to write to.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _globalHost = new GameObject("Global");
            _global = _globalHost.AddComponent<Global>();
            _global.Initialize(); // registers Global.Instance, which mission preparation writes to
            yield return null;
        }

        /// <summary>Destroys the throwaway state so tests do not leak into each other.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_globalHost != null) Object.Destroy(_globalHost);
            yield return null;
        }

        [Test]
        public void CampaignMapsToTwelveMissionsWithGameplayScenePaths()
        {
            var catalog = new LevelCatalogBridge();
            Assert.That(catalog.Count(), Is.EqualTo(12));
            for (int index = 1; index <= 12; index++)
                Assert.That(catalog.ScenePath(index), Is.EqualTo($"res://scenes/gameplay/level{index}.tscn"));
        }

        [Test]
        public void PreparingMissionOneSelectsTheStarterOperative()
        {
            new LevelCatalogBridge().PrepareMission(1);
            Assert.That(Global.Instance!.SelectedCharacter, Is.EqualTo("Cyber Shogun"));
        }

        [Test]
        public void PreparingLaterMissionsRaisesUnlockedLevels()
        {
            var catalog = new LevelCatalogBridge();
            catalog.PrepareMission(3);
            Assert.That(Global.Instance!.UnlockedLevels, Is.GreaterThanOrEqualTo(3));
            catalog.PrepareMission(7);
            Assert.That(Global.Instance.UnlockedLevels, Is.GreaterThanOrEqualTo(7));
        }

        [Test]
        public void TrainingLevelIsRemoved()
        {
            // There is no index-0 mission: the catalog clamps, so ScenePath(0) is mission 1's scene.
            var catalog = new LevelCatalogBridge();
            Assert.That(catalog.ScenePath(0), Is.EqualTo(catalog.ScenePath(1)));
            Assert.That(Resources.Load("scenes/gameplay/training_protocol"), Is.Null);
        }
    }
}
