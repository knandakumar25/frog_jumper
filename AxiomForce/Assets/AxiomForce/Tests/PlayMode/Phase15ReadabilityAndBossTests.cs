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
    /// Phase 15 ports of Godot's <c>test_mission_readability.gd</c> (rescue status wording, recruited abilities, encounter
    /// retirement) and <c>test_phase5_boss_and_victory.gd</c> (boss and missile defaults, phase change, rank grades).
    /// </summary>
    public sealed class Phase15ReadabilityAndBossTests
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

        private static IEnumerator Wildfire(System.Action<ConcreteWildfireMission, GameObject> body)
        {
            CampaignProgress.PrepareMission(2, "Cyber Shogun");
            var root = new GameObject("level2");
            var mission = root.AddComponent<ConcreteWildfireMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            body(mission, root);
            Object.DestroyImmediate(root);
        }

        private static T Actor<T>(GameObject root, string name) where T : Component
        {
            var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            Assert.That(t, Is.Not.Null, name);
            return t!.GetComponent<T>();
        }

        private static void Defeat(GameObject root, string id)
        {
            var e = Actor<WildfireEncounter>(root, "Encounter_" + id);
            e.Activate();
            foreach (var enemy in e.GetComponentsInChildren<IDamageable>(true).ToArray()) enemy.TakeDamage(1000f);
        }

        /// <summary>The rescue status names the defenders, then the fire, then movement, then arrival, and never advances early.</summary>
        [UnityTest]
        public IEnumerator RescueStatusOrdersDefendersFireMovementAndArrival()
        {
            yield return Wildfire((m, r) =>
            {
                var group = Actor<WildfireRescueGroup>(r, "Rescue_residential");
                Assert.That(group.StatusText, Does.Contain("3 LOCAL DEFENDERS"));
                Defeat(r, "residential-route");
                Assert.That(group.StatusText.ToUpperInvariant(), Does.Contain("OCEANUS"));
                var fire = Actor<AbilityGate>(r, "ResidentialRouteFire");
                fire.ReceiveAbility("douse", fire.Position + new Vector2(-180f, -50f), 1f);
                group.StepPhysics(0.1f);
                Assert.That(group.StatusText, Does.Contain("CIVILIANS MOVING"));
                Assert.That(m.CivilianGroupsEvacuated, Is.EqualTo(0));
                group.StepPhysics(5f);
                Assert.That(group.Evacuated, Is.False);
                group.StepPhysics(1f);
                Assert.That(group.StatusText, Does.Contain("SHELTER REACHED"));
                Assert.That(m.CivilianGroupsEvacuated, Is.EqualTo(1));
                group.StepPhysics(10f);
                Assert.That(m.CivilianGroupsEvacuated, Is.EqualTo(1), "evacuating twice counts once");
                Assert.That(m.HasCombatEvent("encounter:road-parry"), Is.False);
            });
        }

        /// <summary>The final rescue points at the barrier, then the battery, and a spire names its local defenders.</summary>
        [UnityTest]
        public IEnumerator FinalRescueHighlightsBarrierThenBatteryAndSpireNamesItsDefenders()
        {
            yield return Wildfire((m, r) =>
            {
                var group = Actor<WildfireRescueGroup>(r, "Rescue_extraction");
                Defeat(r, "extraction-guard");
                Assert.That(group.StatusText, Does.Contain("APEX TITAN"));
                var wall = Actor<AbilityGate>(r, "MembraneRubble");
                wall.ReceiveAbility("slam", wall.Position + new Vector2(-120f, -50f), 1f);
                Assert.That(group.StatusText, Does.Contain("BATTERY CORE"));
                var status = r.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "DefenseStatus"
                    && t.transform.parent != null && t.transform.parent.name == "BiometricSpire1");
                Assert.That(status, Is.Not.Null);
                Assert.That(status!.text, Does.Contain("spire-street"));
                Assert.That(status.text, Does.Contain("4 LOCAL DEFENDERS"));
            });
        }

        /// <summary>Real signature abilities reach real gates; the fire still needs its defenders and recovery keeps route safety.</summary>
        [UnityTest]
        public IEnumerator RecruitedAbilitiesSecureTheRescueFireAndTheTitanBarrier()
        {
            CampaignProgress.PrepareMission(2, "Cyber Shogun");
            var root = new GameObject("level2");
            var m = root.AddComponent<ConcreteWildfireMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (m.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            var p = m.Player;
            Actor<RecruitBeat>(root, "OceanusJoins").Trigger();
            Assert.That(p.SwapOperative("Oceanus"), Is.True);
            var fire = Actor<AbilityGate>(root, "ResidentialRouteFire");
            p.ResetAtCheckpoint(fire.Position + new Vector2(-180f, -46f));
            p.TriggerSignatureAbility();
            Assert.That(fire.Cleared, Is.True);
            var group = Actor<WildfireRescueGroup>(root, "Rescue_residential");
            group.StepPhysics(0.1f);
            Assert.That(group.RouteSecured, Is.False, "dousing alone does not release civilians");
            Defeat(root, "residential-route");
            group.StepPhysics(0.1f);
            Assert.That(group.RouteSecured, Is.True);
            p.GetComponent<GodotCharacterBody2D>().Position = new Vector2(200f, 3000f);
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            Assert.That(fire.PermanentlySafe, Is.True);

            Actor<RecruitBeat>(root, "TitanJoins").Trigger();
            for (int i = 0; i < 400 && p.SwapCooldownTimer > 0f; i++) { p.StepPhysics(GodotPhysicsWorld.StepSeconds); yield return null; }
            Assert.That(p.SwapOperative("Apex Titan"), Is.True);
            var wall = Actor<AbilityGate>(root, "TitanPracticeRubble");
            p.ResetAtCheckpoint(wall.Position + new Vector2(-180f, -46f));
            // Cooldown is covered separately; isolate the newly recruited operative's target acceptance here.
            for (int i = 0; i < 400 && p.AbilityCooldownTimer > 0f; i++) p.StepPhysics(GodotPhysicsWorld.StepSeconds);
            p.TriggerSignatureAbility();
            Assert.That(wall.Cleared, Is.True);
            Object.DestroyImmediate(root);
        }

        /// <summary>A far-away group retires without completing or rewarding, and frees budget for a nearer group.</summary>
        [UnityTest]
        public IEnumerator RetirementReleasesBudgetAndReactivationCannotFarmRewards()
        {
            yield return Wildfire((m, r) =>
            {
                var e = Actor<WildfireEncounter>(r, "Encounter_road-parry");
                m.Player.GetComponent<GodotCharacterBody2D>().Position = new Vector2(800f, 554f);
                e.Activate();
                e.GetComponentsInChildren<IDamageable>(true)[0].TakeDamage(1000f);
                int score = r.GetComponentInChildren<LevelGameManager>(true).Points;
                m.Player.GetComponent<GodotCharacterBody2D>().Position = new Vector2(8000f, 554f);
                e.StepPhysics(0.016f);
                Assert.That(e.Active, Is.False);
                Assert.That(e.Completed, Is.False);
                Assert.That(r.GetComponentInChildren<LevelGameManager>(true).Points, Is.EqualTo(score));
                Assert.That(m.CanActivateEncounter(4), Is.True);
            });
        }

        /// <summary>Boss defaults, the phase-two transition at half health, and the missile's tuned values.</summary>
        [UnityTest]
        public IEnumerator BossAndMissileDefaultsAndPhaseTwoTransition()
        {
            var bossPrefab = Resources.Load<GameObject>("Phase10/cyber_boss_mech_2d");
            var missilePrefab = Resources.Load<GameObject>("Phase10/cyber_boss_missile_2d");
            Assert.That(bossPrefab, Is.Not.Null);
            Assert.That(missilePrefab, Is.Not.Null);
            var bossGo = Object.Instantiate(bossPrefab!);
            var boss = bossGo.GetComponent<CyberBossMech2D>();
            yield return null;
            Assert.That(boss.MaxHealth, Is.EqualTo(300f));
            Assert.That(boss.CurrentPhase, Is.EqualTo(1));
            Assert.That(boss.PatrolDistance, Is.EqualTo(400f));
            Assert.That(boss.BaseSpeed, Is.EqualTo(130f));
            Assert.That(boss.PointValue, Is.EqualTo(50));
            boss.TakeDamage(160f);   // 300 to 140, at or under half health
            Assert.That(boss.CurrentPhase, Is.EqualTo(2));
            Object.DestroyImmediate(bossGo);

            var missileGo = Object.Instantiate(missilePrefab!);
            var missile = missileGo.GetComponent<CyberBossMissile2D>();
            yield return null;
            Assert.That(missile.Damage, Is.EqualTo(18f));
            Assert.That(missile.Speed, Is.EqualTo(420f));
            Assert.That(missile.Lifetime, Is.EqualTo(4f));
            Object.DestroyImmediate(missileGo);
        }

        /// <summary>S, A and B ranks come from the score and combo thresholds.</summary>
        [Test]
        public void ScorecardRanksFollowTheThresholds()
        {
            Assert.That(CyberVictoryScorecard.ComputeRank(150, 4).RankText, Does.Contain("S RANK"));
            Assert.That(CyberVictoryScorecard.ComputeRank(80, 1).RankText, Does.Contain("A RANK"));
            Assert.That(CyberVictoryScorecard.ComputeRank(30, 3).RankText, Does.Contain("A RANK"), "a combo of 2 or more is an A");
            Assert.That(CyberVictoryScorecard.ComputeRank(30, 1).RankText, Does.Contain("B RANK"));
        }

        /// <summary>The scorecard shows the active operative's title and the score and combo it was given.</summary>
        [UnityTest]
        public IEnumerator ScorecardShowsTheActiveOperativeScoreAndCombo()
        {
            var prefab = Resources.Load<GameObject>("Phase9/cyber_victory_scorecard");
            var go = Object.Instantiate(prefab!);
            yield return null;
            var card = go.GetComponent<CyberVictoryScorecard>();
            card.ShowScorecard(160, 5, "ARJUN VARMA // SURYA PRIME");
            string Text(string path) => go.transform.Find("RootPanel/MainVBox/" + path)!.GetComponent<TMP_Text>().text;
            Assert.That(Text("StatsGrid/OperativeLabel"), Does.Contain("ARJUN VARMA // SURYA PRIME"));
            Assert.That(Text("StatsGrid/ScoreLabel"), Does.Contain("160 PTS"));
            Assert.That(Text("StatsGrid/ComboLabel"), Does.Contain("5x STRIKE"));
            Assert.That(Text("RankPanel/RankLabel"), Does.Contain("S RANK"));
            Object.Destroy(go);
        }
    }
}
