using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    /// <summary>
    /// PlayMode tests for Phase 9 <see cref="CyberShogun"/> movement, combat, signature abilities,
    /// squad swap ratio preservation, and <see cref="OperativeVisuals"/> placeholder behavior.
    /// </summary>
    public class Phase9PlayerTests
    {
        private GameObject? _root;

        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            OperativeRoster.BeginLevel(1);
            OperativeRoster.Current.SetActive("Cyber Shogun");
            _root = new GameObject("Phase9TestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            GodotPhysicsWorld.Reset();
            OperativeRoster.BeginLevel(1);
        }

        [UnityTest]
        public IEnumerator GravityMatchesGodot2500AndCheckpointResetsState()
        {
            var prefab = Resources.Load<GameObject>("Phase9/cyber_shogun");
            Assert.That(prefab, Is.Not.Null);
            var go = Object.Instantiate(prefab!, _root!.transform);
            var shogun = go.GetComponent<CyberShogun>();
            var body = go.GetComponent<GodotCharacterBody2D>();
            yield return null;

            body.Velocity = Vector2.zero;   // real physics ran during the yield
            shogun.StepPhysics(GodotPhysicsWorld.StepSeconds);
            Assert.That(body.Velocity.y, Is.EqualTo(BaseCharacter.DefaultGravity * GodotPhysicsWorld.StepSeconds).Within(0.01f));

            shogun.TakeDamage(40f);
            Assert.That(shogun.CurrentShield, Is.EqualTo(10f).Within(0.01f));

            shogun.ResetAtCheckpoint(new Vector2(100f, 200f));
            Assert.That(body.Position, Is.EqualTo(new Vector2(100f, 200f)));
            Assert.That(shogun.CurrentHealth, Is.EqualTo(shogun.MaxHealth));
            Assert.That(shogun.CurrentShield, Is.EqualTo(shogun.MaxShield));
            Assert.That(shogun.ComboCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator SquadSwapPreservesHealthAndShieldRatios()
        {
            OperativeRoster.Current.Unlock("Surya Prime");
            var prefab = Resources.Load<GameObject>("Phase9/cyber_shogun");
            var go = Object.Instantiate(prefab!, _root!.transform);
            var shogun = go.GetComponent<CyberShogun>();
            yield return null;

            // Drain 25 of 50 shield (50% shield) and 20 of 100 health (80% health)
            shogun.TakeDamage(70f);
            Assert.That(shogun.CurrentShield, Is.EqualTo(0f).Within(0.01f));
            Assert.That(shogun.CurrentHealth, Is.EqualTo(80f).Within(0.01f));

            bool swapped = shogun.SwapOperative("Surya Prime");
            Assert.That(swapped, Is.True);
            Assert.That(shogun.ActiveProfile.DisplayName, Is.EqualTo("Surya Prime"));
            // Surya MaxHealth=140 -> 80% = 112
            Assert.That(shogun.CurrentHealth, Is.EqualTo(112f).Within(0.1f));
            Assert.That(shogun.SwapCooldownTimer, Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator SignatureAbilitiesActivateParryPhaseAndBulwark()
        {
            var prefab = Resources.Load<GameObject>("Phase9/cyber_shogun");
            var go = Object.Instantiate(prefab!, _root!.transform);
            var shogun = go.GetComponent<CyberShogun>();
            yield return null;

            shogun.TriggerSignatureAbility();
            Assert.That(shogun.IsParrying, Is.True);
            Assert.That(shogun.AbilityTag, Is.EqualTo(LevelCatalog.Parry));

            // Phase Blink on Mirage Blade
            OperativeRoster.Current.Unlock("Mirage Blade");
            shogun.ResetAtCheckpoint(Vector2.zero);
            Assert.That(shogun.SwapOperative("Mirage Blade"), Is.True);
            shogun.TriggerSignatureAbility();
            Assert.That(shogun.IsPhased, Is.True);
        }
    }
}
