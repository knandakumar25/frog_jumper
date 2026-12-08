#nullable enable
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 ports of the original's <c>test_written_localization</c> results checks: the scorecard retranslates live,
    /// keeps brace-containing data as written, does not replay the fanfare, and upper-cases tactical text in English only.
    /// </summary>
    public sealed class Phase15LocalizedResultsTests
    {
        private GameObject _services = null!;
        private LocaleService _locale = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _services = new GameObject("Phase 15 localisation services");
            _locale = _services.AddComponent<LocaleService>();
            _locale.Initialize();
            _locale.ApplyLocale("english");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_services);
            yield return null;
        }

        private static string Text(GameObject card, string path) =>
            card.transform.Find("RootPanel/MainVBox/" + path)!.GetComponent<TMP_Text>().text;

        /// <summary>A language change redraws score and combo from the catalog; brace data is untouched; the fanfare is not replayed.</summary>
        [UnityTest]
        public IEnumerator BoundResultsRetranslateWithoutReplayingFanfareOrInterpolatingData()
        {
            var card = Object.Instantiate(Resources.Load<GameObject>("Phase9/cyber_victory_scorecard"));
            yield return null;
            var scorecard = card.GetComponent<CyberVictoryScorecard>();
            scorecard.ShowScorecard(350, 4, "User {0}");
            Assert.That(Text(card, "StatsGrid/ScoreLabel"), Is.EqualTo("FINAL SCORE: 350 PTS"));
            _locale.ApplyLocale("german");
            string german = _locale.Translate("UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_EF1F4E5A").Replace("{0}", "350");
            Assert.That(Text(card, "StatsGrid/ScoreLabel"), Is.EqualTo(german));
            Assert.That(german, Is.Not.EqualTo("FINAL SCORE: 350 PTS"));
            Assert.That(Text(card, "StatsGrid/OperativeLabel"), Does.Contain("User {0}"));
            Assert.That(Text(card, "StatsGrid/ComboLabel"), Does.Contain("4"));
            _locale.ApplyLocale("english");
            Assert.That(Text(card, "StatsGrid/ScoreLabel"), Is.EqualTo("FINAL SCORE: 350 PTS"));
            Object.Destroy(card);
        }

        /// <summary>English tactical text is upper-case; another language keeps the authored case; English returns afterwards.</summary>
        [UnityTest]
        public IEnumerator TacticalEnglishCaseDoesNotUppercaseOtherLanguages()
        {
            var card = Object.Instantiate(Resources.Load<GameObject>("Phase9/cyber_victory_scorecard"));
            yield return null;
            card.GetComponent<CyberVictoryScorecard>().ShowScorecard(350, 4, "Case Probe // Identity Probe");
            Assert.That(Text(card, "StatsGrid/OperativeLabel"), Does.Contain("CASE PROBE // IDENTITY PROBE"));
            _locale.ApplyLocale("turkish");
            Assert.That(Text(card, "StatsGrid/OperativeLabel"), Does.Contain("Case Probe // Identity Probe"));
            _locale.ApplyLocale("english");
            Assert.That(Text(card, "StatsGrid/OperativeLabel"), Does.Contain("CASE PROBE // IDENTITY PROBE"));
            Object.Destroy(card);
        }

        /// <summary>The rank headline is translated too, and returns to the English wording.</summary>
        [UnityTest]
        public IEnumerator RankHeadlineRetranslates()
        {
            var card = Object.Instantiate(Resources.Load<GameObject>("Phase9/cyber_victory_scorecard"));
            yield return null;
            card.GetComponent<CyberVictoryScorecard>().ShowScorecard(150, 4);
            Assert.That(Text(card, "RankPanel/RankLabel"), Is.EqualTo("S RANK // FLAWLESS"));
            _locale.ApplyLocale("german");
            Assert.That(Text(card, "RankPanel/RankLabel"), Is.EqualTo(_locale.Translate("UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_0718920A")));
            _locale.ApplyLocale("english");
            Assert.That(Text(card, "RankPanel/RankLabel"), Is.EqualTo("S RANK // FLAWLESS"));
            Object.Destroy(card);
        }
    }
}
