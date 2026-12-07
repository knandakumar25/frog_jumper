#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 ports of Godot's <c>test_game_manager_gdunit4.gd</c> (state machine and player data) and
    /// <c>test_operative_swap.gd</c> (squad swapping on the Level 1 platformer).
    /// </summary>
    public sealed class Phase15SquadAndStateTests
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

        /// <summary>A fresh manager starts at the main menu with no username and level 1.</summary>
        [Test]
        public void GameManagerStartsInTheMainMenuState()
        {
            var go = new GameObject("gm");
            var gm = go.AddComponent<GameManager>();
            gm.Initialize();
            Assert.That(gm.CurrentState, Is.EqualTo(GameManager.State.MainMenu));
            Assert.That(gm.PlayerUsername, Is.EqualTo(""));
            Assert.That(gm.PlayerLevel, Is.EqualTo(1));
            Object.DestroyImmediate(go);
        }

        /// <summary>Every valid state is accepted, player data survives the changes, and out-of-range states are refused.</summary>
        [Test]
        public void GameManagerAcceptsValidStatesKeepsPlayerDataAndRejectsInvalidOnes()
        {
            var go = new GameObject("gm");
            var gm = go.AddComponent<GameManager>();
            gm.Initialize();
            gm.PlayerUsername = "CyberShogun";
            gm.PlayerLevel = 9;
            foreach (var state in new[] { GameManager.State.StoryIntro, GameManager.State.Gameplay, GameManager.State.Paused, GameManager.State.GameOver })
            {
                gm.SetGameState(state);
                Assert.That(gm.CurrentState, Is.EqualTo(state));
                Assert.That(gm.PlayerUsername, Is.EqualTo("CyberShogun"));
                Assert.That(gm.PlayerLevel, Is.EqualTo(9));
            }
            var before = gm.CurrentState;
            LogAssert.Expect(LogType.Warning, "GameManager ignored unknown game state: -1");
            gm.SetGameState((GameManager.State)(-1));
            LogAssert.Expect(LogType.Warning, "GameManager ignored unknown game state: 999");
            gm.SetGameState((GameManager.State)999);
            Assert.That(gm.CurrentState, Is.EqualTo(before));
            Object.DestroyImmediate(go);
        }

        private static (GameObject root, PalaceMission mission) Level1()
        {
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            var root = new GameObject("level1");
            return (root, root.AddComponent<PalaceMission>());
        }

        /// <summary>A new campaign has only Shogun: locked operatives are refused and swap keys do nothing.</summary>
        [UnityTest]
        public IEnumerator LockedOperativesCannotBeFielded()
        {
            var (root, mission) = Level1();
            yield return null;
            var player = mission.Player!;
            Assert.That(OperativeRoster.Current.Unlocked.Count, Is.EqualTo(1));
            Assert.That(player.SwapOperative("Oceanus"), Is.False);
            Assert.That(player.CycleOperative(1), Is.False);
            Assert.That(player.ActiveProfile.DisplayName, Is.EqualTo("Cyber Shogun"));
            Object.DestroyImmediate(root);
        }

        /// <summary>Swapping to a freshly unlocked operative changes the profile and keeps the health ratio instead of healing.</summary>
        [UnityTest]
        public IEnumerator SwapKeepsHealthRatioAndAppliesTheNewProfile()
        {
            var (root, mission) = Level1();
            yield return null;
            var player = mission.Player!;
            OperativeRoster.Current.Unlock("Oceanus");
            player.TakeDamage(80f);   // 50 shield and 30 health lost
            float ratio = player.CurrentHealth / player.MaxHealth;
            Assert.That(player.SwapOperative("Oceanus"), Is.True);
            Assert.That(player.ActiveProfile.DisplayName, Is.EqualTo("Oceanus"));
            Assert.That(player.CurrentHealth / player.MaxHealth, Is.EqualTo(ratio).Within(0.02f));
            Assert.That(Global.Instance == null || Global.Instance.SelectedCharacter == "Oceanus", Is.True);
            Object.DestroyImmediate(root);
        }

        /// <summary>A second swap inside the lockout window is refused and works once it expires.</summary>
        [UnityTest]
        public IEnumerator SwapLockoutRefusesAnImmediateSecondSwap()
        {
            var (root, mission) = Level1();
            yield return null;
            var player = mission.Player!;
            OperativeRoster.Current.Unlock("Oceanus");
            Assert.That(player.SwapOperative("Oceanus"), Is.True);
            Assert.That(player.SwapOperative("Cyber Shogun"), Is.False);
            // Godot waited 70 physics frames; wait for the lockout itself so the test does not depend on the step rate.
            for (int i = 0; i < 400 && player.SwapCooldownTimer > 0f; i++) { player.StepPhysics(GodotPhysicsWorld.StepSeconds); yield return null; }
            Assert.That(player.SwapCooldownTimer, Is.EqualTo(0f), "the lockout expires");
            Assert.That(player.SwapOperative("Cyber Shogun"), Is.True);
            Object.DestroyImmediate(root);
        }

        /// <summary>Cycling wraps through unlocked operatives and the HUD strip keeps six slots.</summary>
        [UnityTest]
        public IEnumerator CyclingMovesToTheNextUnlockedOperativeAndTheStripHasSixSlots()
        {
            var (root, mission) = Level1();
            yield return null;
            var player = mission.Player!;
            OperativeRoster.Current.Unlock("Oceanus");
            OperativeRoster.Current.Unlock("Apex Titan");
            Assert.That(player.CycleOperative(1), Is.True);
            Assert.That(player.ActiveProfile.DisplayName, Is.EqualTo("Oceanus"));
            var strip = root.GetComponentInChildren<SquadStrip>(true);
            Assert.That(strip, Is.Not.Null);
            Assert.That(strip!.transform.childCount, Is.EqualTo(6));
            Object.DestroyImmediate(root);
        }
    }
}
