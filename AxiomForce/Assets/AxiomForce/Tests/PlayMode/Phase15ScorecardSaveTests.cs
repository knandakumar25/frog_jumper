#nullable enable
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the original's <c>test_campaign_results_save</c>: the results screen awaits the campaign save and
    /// enables forward actions only after it is confirmed (or when there is no campaign to save).
    /// </summary>
    public sealed class Phase15ScorecardSaveTests
    {
        private static CyberVictoryScorecard Spawn(out GameObject go)
        {
            var prefab = Resources.Load<GameObject>("Phase9/cyber_victory_scorecard");
            Assert.That(prefab, Is.Not.Null);
            go = Object.Instantiate(prefab);
            return go.GetComponent<CyberVictoryScorecard>();
        }

        private static T Find<T>(GameObject go, string path) where T : Component
        {
            var node = go.transform.Find("RootPanel/MainVBox/" + path);
            Assert.That(node, Is.Not.Null, path);
            return node!.GetComponent<T>();
        }

        /// <summary>An invalid mission fails before any store access: retry shows, forward buttons stay disabled, Main Menu works.</summary>
        [UnityTest]
        public IEnumerator InvalidSettlementKeepsRetryAndMenuUsableWithoutAdvancing()
        {
            var card = Spawn(out var go);
            yield return null;
            card.ShowMissionScorecard(60, 2, "KAITO", 7);
            card.ConfigureCompletion(13, 60, "00000000-0000-0000-0000-000000000001", 1);
            Assert.That(Find<TMP_Text>(go, "SaveStatus").text, Does.Contain("SAVING"));
            Assert.That(Find<Button>(go, "ContinueBtn").interactable, Is.False);
            for (int i = 0; i < 8; i++) yield return null;
            Assert.That(Find<TMP_Text>(go, "SaveStatus").text, Does.Contain("SAVE NOT CONFIRMED"));
            Assert.That(Find<Button>(go, "RetrySave").gameObject.activeSelf, Is.True);
            foreach (string path in new[] { "ContinueBtn", "ButtonsHBox/ReplayBtn", "ButtonsHBox/LevelSelectBtn" })
                Assert.That(Find<Button>(go, path).interactable, Is.False, path);
            Assert.That(Find<Button>(go, "ButtonsHBox/MainMenuBtn").interactable, Is.True);
            Find<Button>(go, "RetrySave").onClick.Invoke();
            for (int i = 0; i < 8; i++) yield return null;
            Assert.That(Find<Button>(go, "RetrySave").gameObject.activeSelf, Is.True);
            Assert.That(Find<Button>(go, "ContinueBtn").interactable, Is.False);
            Object.Destroy(go);
            yield return null;
        }

        /// <summary>Direct play with no active campaign saves nothing, says so, and lets the player continue.</summary>
        [UnityTest]
        public IEnumerator DirectPlayWithoutACampaignConfirmsStatusAndEnablesContinue()
        {
            var card = Spawn(out var go);
            yield return null;
            card.ShowMissionScorecard(60, 2, "KAITO", 7);
            card.ConfigureCompletion(6, 60, "00000000-0000-0000-0000-000000000002", -1);
            for (int i = 0; i < 8; i++) yield return null;
            Assert.That(Find<TMP_Text>(go, "SaveStatus").text, Does.Contain("NO ACTIVE CAMPAIGN"));
            Assert.That(Find<Button>(go, "ContinueBtn").interactable, Is.True);
            Assert.That(Find<Button>(go, "RetrySave").gameObject.activeSelf, Is.False);
            Object.Destroy(go);
            yield return null;
        }
    }
}
