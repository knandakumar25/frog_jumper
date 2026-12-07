#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// The attack key must operate the Mission 5 recovery consoles and the Mission 6 captive pods. Both objects existed in
    /// Unity but nothing called them, so neither mission could be finished. Godot's pod test in
    /// <c>test_later_combat_repair.gd</c> covers the same shipped binding.
    /// </summary>
    public sealed class Phase15InteractionInputTests
    {
        private GameObject _services = null!;
        private Keyboard _keyboard = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;
            GodotPhysicsWorld.Reset();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _services = new GameObject("Phase 15 interaction services");
            var locale = _services.AddComponent<LocaleService>();
            var game = _services.AddComponent<GameManager>();
            var prompts = _services.AddComponent<InputPromptService>();
            var global = _services.AddComponent<Global>();
            var session = _services.AddComponent<SessionManager>();
            locale.Initialize();
            game.Initialize();
            global.Initialize();
            session.Initialize();
            prompts.Initialize();
            prompts.Connect(global, session, locale);
            global.Connect(session);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_services);
            yield return null;
            if (_keyboard.added) InputSystem.RemoveDevice(_keyboard);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        private IEnumerator PressAttack()
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.F));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        /// <summary>Attack beside a ready Mission 5 console records its objective.</summary>
        [UnityTest]
        public IEnumerator AttackOperatesAMissionFiveConsole()
        {
            CampaignProgress.PrepareMission(5, "Cyber Shogun");
            var root = new GameObject("level5");
            var m = root.AddComponent<NamesWithoutNumbersMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (m.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            foreach (string id in new[] { "service1", "service2" }) m.CompleteCombatEvent("encounter:" + id);
            m.CommitObjective("phase");
            foreach (string id in new[] { "hall1", "hall2", "hall3" }) m.CompleteCombatEvent("encounter:" + id);
            m.CommitObjective("signal");
            foreach (string id in new[] { "utility1", "utility2", "utility3" }) m.CompleteCombatEvent("encounter:" + id);
            m.CommitObjective("coolant");
            m.CommitObjective("maintenance");
            foreach (string id in new[] { "archive1a", "archive1b" }) m.CompleteCombatEvent("encounter:" + id);
            var console = root.GetComponentsInChildren<RecoveryTerminal>(true).First(t => t.Objective == "record:1");
            m.Player.ResetAtCheckpoint(console.Position + new Vector2(0f, -46f));
            Assert.That(m.HasObjective("record:1"), Is.False);
            yield return PressAttack();
            Assert.That(m.HasObjective("record:1"), Is.True);
            Object.DestroyImmediate(root);
        }

        /// <summary>Attack beside a ready Mission 6 pod frees the captive once.</summary>
        [UnityTest]
        public IEnumerator AttackOpensAMissionSixPod()
        {
            CampaignProgress.PrepareMission(6, "Cyber Shogun");
            var root = new GameObject("level6");
            var m = root.AddComponent<CyberGraveMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (m.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            foreach (string id in new[] { "sump1", "sump2" }) m.CompleteCombatEvent("encounter:" + id);
            m.CommitObjective("sump_breach");
            m.CompleteCombatEvent("encounter:incubate1");
            var pod = root.GetComponentsInChildren<GenePod>(true).First(p => p.Objective == "pod:1");
            m.Player.ResetAtCheckpoint(pod.Position + new Vector2(0f, -46f));
            Assert.That(m.Progress.Has("pod:1"), Is.False);
            yield return PressAttack();
            Assert.That(m.Progress.Has("pod:1"), Is.True);
            Object.DestroyImmediate(root);
        }
    }
}
