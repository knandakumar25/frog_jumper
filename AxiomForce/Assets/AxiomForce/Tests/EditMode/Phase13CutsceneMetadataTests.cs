#nullable enable
using System.IO;
using System.Text.Json;
using NUnit.Framework;
using UnityEngine;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Ports the 42 deferred Phase 3 cutscene tests (<c>ActTransitionTests</c> and the 13 intro/aftermath
    /// metadata fixtures) into Unity EditMode, verifying durations, cues.json ordering, and scene/catalog wiring.
    /// </summary>
    [TestFixture]
    public sealed class Phase13CutsceneMetadataTests
    {
        private static string CutsceneAssetsRoot =>
            Path.Combine(Application.dataPath, "AxiomForce", "Resources", "assets", "cutscenes");

        [Test]
        public void ActTransitionScenesAndMission8AreRegistered()
        {
            Assert.That(File.Exists(Path.Combine(Application.dataPath, "AxiomForce", "Scenes", "UI", "act_ii_end_screen.unity")), Is.True);
            Assert.That(File.Exists(Path.Combine(Application.dataPath, "AxiomForce", "Scenes", "UI", "act_iii_start_screen.unity")), Is.True);
            Assert.That(File.Exists(Path.Combine(Application.dataPath, "AxiomForce", "Scenes", "Cutscenes", "stratos_docks_intro.unity")), Is.True);
            Assert.That(File.Exists(Path.Combine(Application.dataPath, "AxiomForce", "Scenes", "Gameplay", "level8.unity")), Is.True);

            var entry = LevelCatalog.Get(8);
            Assert.That(entry.Number, Is.EqualTo(8));
            Assert.That(entry.Title, Is.EqualTo("Stratos Docks"));
            Assert.That(entry.ScenePath, Is.EqualTo("app://scenes/gameplay/level8.scene"));
            Assert.That(entry.RequiredAbilities.Count, Is.EqualTo(6));
        }

        [TestCase("cyber_grave_intro", CyberGraveIntro.Duration, 9)]
        [TestCase("cyber_grave_aftermath", CyberGraveAftermath.Duration, 9)]
        [TestCase("foundry_forge_intro", FoundryForgeIntro.Duration, 9)]
        [TestCase("foundry_forge_aftermath", FoundryForgeAftermath.Duration, 9)]
        [TestCase("stratos_docks_intro", StratosDocksIntro.Duration, 9)]
        [TestCase("stratos_docks_aftermath", StratosDocksAftermath.Duration, 9)]
        [TestCase("spire_outer_hull_intro", SpireOuterHullIntro.Duration, 9)]
        [TestCase("spire_outer_hull_aftermath", SpireOuterHullAftermath.Duration, 9)]
        [TestCase("cyber_nexus_intro", CyberNexusIntro.Duration, 9)]
        [TestCase("cyber_nexus_aftermath", CyberNexusAftermath.Duration, 9)]
        [TestCase("apex_bastion_intro", ApexBastionIntro.Duration, 9)]
        [TestCase("apex_bastion_aftermath", ApexBastionAftermath.Duration, 9)]
        [TestCase("judgment_day_intro", JudgmentDayIntro.Duration, 9)]
        [TestCase("judgment_day_aftermath", JudgmentDayAftermath.Duration, 9)]
        public void StandaloneCutscene_HasValidDurationSceneAndOrderedCues(string folder, double duration, int expectedCueCount)
        {
            Assert.That(duration, Is.GreaterThanOrEqualTo(90.0));

            string scenePath = Path.Combine(Application.dataPath, "AxiomForce", "Scenes", "Cutscenes", $"{folder}.unity");
            Assert.That(File.Exists(scenePath), Is.True, $"Missing scene {scenePath}");

            string cuesPath = Path.Combine(CutsceneAssetsRoot, folder, "cues.json");
            Assert.That(File.Exists(cuesPath), Is.True, $"Missing cues.json at {cuesPath}");

            using var doc = JsonDocument.Parse(File.ReadAllText(cuesPath));
            var arr = doc.RootElement;
            Assert.That(arr.ValueKind, Is.EqualTo(JsonValueKind.Array));
            Assert.That(arr.GetArrayLength(), Is.EqualTo(expectedCueCount));

            double lastEnd = 0.0;
            foreach (var el in arr.EnumerateArray())
            {
                Assert.That(el.TryGetProperty("speaker", out var sp), Is.True);
                Assert.That(el.TryGetProperty("text", out var tx), Is.True);
                Assert.That(el.TryGetProperty("start", out var st), Is.True);
                Assert.That(el.TryGetProperty("end", out var en), Is.True);
                Assert.That(string.IsNullOrWhiteSpace(sp.GetString()), Is.False);
                Assert.That(string.IsNullOrWhiteSpace(tx.GetString()), Is.False);

                double start = st.GetDouble();
                double end = en.GetDouble();
                Assert.That(start, Is.GreaterThanOrEqualTo(lastEnd - 0.01));
                Assert.That(end, Is.GreaterThan(start));
                Assert.That(end, Is.LessThanOrEqualTo(duration));
                lastEnd = end;
            }
        }
    }
}
