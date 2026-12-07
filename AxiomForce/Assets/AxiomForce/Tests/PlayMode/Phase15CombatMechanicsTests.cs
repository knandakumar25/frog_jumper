#nullable enable
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of Godot's <c>test_cyber_combat_hud_and_mechanics.gd</c>: player damage and shield absorption,
    /// healing, the combo counter, airborne attack/dash/secondary actions, and a combat HUD plus live enemies in missions 1 to 4.
    /// </summary>
    public sealed class Phase15CombatMechanicsTests
    {
        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        private static IEnumerator Begin(int number, System.Type type, System.Action<CodeLevel, GameObject> body)
        {
            CampaignProgress.PrepareMission(number, "Cyber Shogun");
            var root = new GameObject("level" + number);
            var mission = (CodeLevel)root.AddComponent(type);
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            body(mission, root);
            Object.DestroyImmediate(root);
        }

        private static void ClearInvulnerability(CyberShogun player) =>
            typeof(CyberShogun).GetField("_invulnerabilityTimer", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(player, 0f);

        /// <summary>Shield absorbs first (50 to 20), the overflow reaches health, and healing restores both.</summary>
        [UnityTest]
        public IEnumerator DamageShieldAndHealing()
        {
            yield return Begin(1, typeof(PalaceMission), (m, r) =>
            {
                var p = m.Player;
                Assert.That(p.CurrentHealth, Is.EqualTo(100f));
                Assert.That(p.CurrentShield, Is.EqualTo(50f));
                p.TakeDamage(30f, Vector2.zero);
                Assert.That(p.CurrentShield, Is.EqualTo(20f));
                Assert.That(p.CurrentHealth, Is.EqualTo(100f));
                ClearInvulnerability(p);
                p.TakeDamage(30f, Vector2.zero);
                Assert.That(p.CurrentShield, Is.EqualTo(0f));
                Assert.That(p.CurrentHealth, Is.EqualTo(90f));
                p.Heal(10f, 30f);
                Assert.That(p.CurrentHealth, Is.EqualTo(100f));
                Assert.That(p.CurrentShield, Is.EqualTo(30f));
            });
        }

        /// <summary>Each registered hit raises the combo count by one.</summary>
        [UnityTest]
        public IEnumerator ComboCountsHits()
        {
            yield return Begin(1, typeof(PalaceMission), (m, r) =>
            {
                int start = m.Player.ComboCount;
                m.Player.RegisterHit();
                m.Player.RegisterHit();
                m.Player.RegisterHit();
                Assert.That(m.Player.ComboCount, Is.EqualTo(start + 3));
            });
        }

        /// <summary>Primary, dash and secondary actions start while airborne, and the first two settle back to idle.</summary>
        [UnityTest]
        public IEnumerator AirborneAttacksAndDashesRun()
        {
            yield return Begin(1, typeof(PalaceMission), (m, r) =>
            {
                var p = m.Player;
                p.ResetAtCheckpoint(new Vector2(p.GetComponent<GodotCharacterBody2D>().Position.x, -400f));
                Assert.That(p.GetComponent<GodotCharacterBody2D>().IsOnFloor(), Is.False);
                p.PerformPrimaryAttack();
                Assert.That(p.ActiveAction, Is.EqualTo("primary"));
                p.StepPhysics(0.4f);
                Assert.That(p.ActiveAction, Is.EqualTo("idle"));
                p.PerformBladeDash();
                Assert.That(p.ActiveAction, Is.EqualTo("dash"));
                p.StepPhysics(0.4f);
                Assert.That(p.ActiveAction, Is.EqualTo("idle"));
                p.PerformSecondaryAttack();
                Assert.That(p.ActiveAction, Is.EqualTo("secondary"));
            });
        }

        /// <summary>Missions 1 to 4 each have a combat HUD and, once a group is activated, at least two live enemies.</summary>
        [UnityTest]
        public IEnumerator EveryEarlyMissionHasAHudAndEnemies()
        {
            var rows = new (int N, System.Type T, string Encounter)[]
            {
                (1, typeof(PalaceMission), ""),
                (2, typeof(ConcreteWildfireMission), "Encounter_road-parry"),
                (3, typeof(NeonRustMission), "Encounter_s1-1"),
                (4, typeof(ShatteredAegisMission), "Encounter_s1_1"),
            };
            foreach (var row in rows)
            {
                yield return Begin(row.N, row.T, (m, r) =>
                {
                    if (row.Encounter.Length > 0)
                    {
                        var encounter = r.transform.Find("Actors/" + row.Encounter);
                        Assert.That(encounter, Is.Not.Null, "mission " + row.N);
                        Assert.That(encounter!.childCount, Is.EqualTo(0), "dormant until activated");
                        encounter.GetComponent<WildfireEncounter>().Activate();
                    }
                    Assert.That(r.GetComponentInChildren<CyberCombatHud>(true), Is.Not.Null, "mission " + row.N);
                    Assert.That(r.GetComponentsInChildren<IDamageable>(true).Length, Is.GreaterThanOrEqualTo(2), "mission " + row.N);
                });
                GodotPhysicsWorld.Reset();
                yield return null;
            }
        }
    }
}
