#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of Godot's <c>test_names_without_numbers.gd</c> (Mission 5 runtime contracts): Surya cannot be fielded,
    /// recovery terminals take no damage and need proximity and finished defenders, pause blocks progress, and extraction
    /// reaches the epilogue before the results card.
    /// </summary>
    public sealed class Phase15NamesMissionTests
    {
        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        private static IEnumerator Begin(System.Action<NamesWithoutNumbersMission, GameObject> body)
        {
            CampaignProgress.PrepareMission(5, "Cyber Shogun");
            var root = new GameObject("level5");
            var m = root.AddComponent<NamesWithoutNumbersMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (m.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            body(m, root);
            Object.DestroyImmediate(root);
        }

        private static RecoveryTerminal Terminal(GameObject root, string name) =>
            root.GetComponentsInChildren<RecoveryTerminal>(true).First(t => t.name == name);

        /// <summary>Simulates designated defeats and completed operative devices up to the core recovery.</summary>
        private static void AdvanceToCore(NamesWithoutNumbersMission m)
        {
            foreach (string id in new[] { "service1", "service2" }) m.CompleteCombatEvent("encounter:" + id);
            m.CommitObjective("phase");
            foreach (string id in new[] { "hall1", "hall2", "hall3" }) m.CompleteCombatEvent("encounter:" + id);
            m.CommitObjective("signal");
            foreach (string id in new[] { "utility1", "utility2", "utility3" }) m.CompleteCombatEvent("encounter:" + id);
            m.CommitObjective("coolant");
            m.CommitObjective("maintenance");
            for (int record = 1; record <= 3; record++)
            {
                foreach (string suffix in new[] { "a", "b" }) m.CompleteCombatEvent($"encounter:archive{record}{suffix}");
                m.CommitObjective("record:" + record);
            }
        }

        /// <summary>Surya is held back for this mission and the record terminals are not damageable; the title card names Act II.</summary>
        [UnityTest]
        public IEnumerator SuryaCannotBeFieldedAndRecordsHaveNoHurtbox()
        {
            yield return Begin((m, r) =>
            {
                Assert.That(m.Player.SwapOperative("Surya Prime"), Is.False);
                foreach (var t in r.GetComponentsInChildren<RecoveryTerminal>(true))
                {
                    Assert.That(t.GetType().GetMethod("TakeDamage"), Is.Null, t.name);
                    Assert.That(t.TryInteract(), Is.False, t.name);
                }
                Assert.That(m.FragmentTotal, Is.EqualTo(3));
                var texts = r.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToArray();
                Assert.That(texts.Any(t => t.Contains("ACT II")), Is.True);
                Assert.That(texts.Any(t => t.Contains("NAMES WITHOUT NUMBERS")), Is.True);
            });
        }

        /// <summary>A terminal accepts once in range; remote and premature requests never advance recovery.</summary>
        [UnityTest]
        public IEnumerator ContextTerminalsRequireProximityAndCompletedDefenders()
        {
            yield return Begin((m, r) =>
            {
                var terminal = Terminal(r, "Terminalisolate");
                Assert.That(terminal.TryInteract(), Is.False);
                AdvanceToCore(m);
                Assert.That(terminal.TryInteract(), Is.False, "ready but remote");
                m.Player.ResetAtCheckpoint(terminal.Position + new Vector2(0f, -46f));
                Assert.That(terminal.TryInteract(), Is.True);
                Assert.That(terminal.TryInteract(), Is.False, "accepts once");
                Assert.That(m.CommitObjective("defense:2"), Is.False);
                Assert.That(m.CommitObjective("extract"), Is.False);
            });
        }

        /// <summary>Paused gameplay (time scale zero) cannot advance mission progress.</summary>
        [UnityTest]
        public IEnumerator PauseBlocksContextAndMissionProgress()
        {
            yield return Begin((m, r) =>
            {
                Time.timeScale = 0f;
                Assert.That(m.CommitObjective("phase"), Is.False);
                Assert.That(m.HasObjective("phase"), Is.False);
                Time.timeScale = 1f;
            });
        }

        /// <summary>Extraction freezes the mission once; the epilogue hands off to the results card with the captured score.</summary>
        [UnityTest]
        public IEnumerator EpiloguePrecedesResultsWithoutNewProgression()
        {
            CampaignProgress.PrepareMission(5, "Cyber Shogun");
            var root = new GameObject("level5");
            var m = root.AddComponent<NamesWithoutNumbersMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (m.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            AdvanceToCore(m);
            m.CommitObjective("isolate");
            for (int stage = 1; stage <= 3; stage++)
            {
                m.CompleteCombatEvent("encounter:core" + stage);
                m.CommitObjective("defense:" + stage);
            }
            Assert.That(m.CommitObjective("commit"), Is.True);
            Assert.That(m.CommitObjective("extract"), Is.True);
            Assert.That(m.CommitObjective("extract"), Is.False, "extraction happens once");
            yield return null;
            yield return null;
            var overlay = root.GetComponentInChildren<NamesWithoutNumbersAftermath>(true);
            var card = root.GetComponentInChildren<CyberVictoryScorecard>(true);
            if (overlay != null && !overlay.HasFinished)
            {
                Assert.That(card.transform.Find("RootPanel").gameObject.activeSelf, Is.False, "results wait for the epilogue");
                overlay.Finish();
                yield return null;
                yield return null;
            }
            Assert.That(card.transform.Find("RootPanel").gameObject.activeSelf, Is.True);
            Assert.That(card.transform.Find("RootPanel/MainVBox/ButtonsHBox/ReplayBtn").gameObject.activeSelf, Is.True);
            Assert.That(card.transform.Find("RootPanel/MainVBox/PreviewBtn").gameObject.activeSelf, Is.False);
            Object.DestroyImmediate(root);
        }
    }
}
