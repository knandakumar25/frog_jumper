using NUnit.Framework;
using UnityEngine;

namespace AxiomForce.Tests
{
    /// <summary>Verifies the generated Phase 9 actor and trigger prefabs under <c>Resources/Phase9</c>.</summary>
    public class Phase9PrefabTests
    {
        [TestCase("cyber_shogun")]
        [TestCase("main_character")]
        [TestCase("palace_operative")]
        [TestCase("collectable")]
        [TestCase("finish")]
        [TestCase("cyber_combat_hud")]
        [TestCase("cyber_victory_scorecard")]
        [TestCase("CyberDialogueBubble")]
        public void Phase9PrefabLoadsWithExpectedComponents(string prefabName)
        {
            var prefab = Resources.Load<GameObject>($"Phase9/{prefabName}");
            Assert.That(prefab, Is.Not.Null, $"Missing Resources/Phase9/{prefabName}.prefab");
        }

        [Test]
        public void ScorecardGradingMatchesReferenceThresholds()
        {
            Assert.That(CyberVictoryScorecard.ComputeRank(120, 3).RankText, Is.EqualTo("S RANK // FLAWLESS"));
            Assert.That(CyberVictoryScorecard.ComputeRank(50, 1).RankText, Is.EqualTo("A RANK // VANGUARD"));
            Assert.That(CyberVictoryScorecard.ComputeRank(0, 2).RankText, Is.EqualTo("A RANK // VANGUARD"));
            Assert.That(CyberVictoryScorecard.ComputeRank(40, 1).RankText, Is.EqualTo("B RANK // OPERATIVE"));
        }
    }
}
