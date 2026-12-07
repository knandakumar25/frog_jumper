#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of Godot's <c>test_signature_abilities.gd</c> and the profile checks of
    /// <c>test_phase6_operative_synergy.gd</c>: each operative's signature ability clears only its own gate, and the
    /// timed defensive windows (parry, phase, bulwark) change what damage is taken.
    /// </summary>
    public sealed class Phase15SignatureAbilityTests
    {
        private GameObject _root = null!;

        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            OperativeRoster.BeginLevel(1);
            foreach (string name in new[] { "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade", "Surya Prime" })
                OperativeRoster.Current.Unlock(name);
            _root = new GameObject("Phase15SignatureRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        /// <summary>Spawns one operative at the origin wearing <paramref name="operative"/>'s profile.</summary>
        private CyberShogun Spawn(string operative, Vector2? at = null)
        {
            var prefab = Resources.Load<GameObject>("Phase9/cyber_shogun");
            Assert.That(prefab, Is.Not.Null);
            var go = Object.Instantiate(prefab!, _root.transform);
            var player = go.GetComponent<CyberShogun>();
            player.ApplyOperativeProfile(operative);
            if (at.HasValue) go.GetComponent<GodotCharacterBody2D>().Position = at.Value;
            return player;
        }

        private AbilityGate Gate(CyberShogun player, GateKind kind, Vector2 at)
        {
            var go = new GameObject("Gate_" + kind);
            go.transform.SetParent(_root.transform, false);
            var gate = go.AddComponent<AbilityGate>();
            gate.Kind = kind;
            gate.Position = at;
            gate.EnsureBuilt();
            return gate;
        }

        /// <summary>Each operative reports its own ability tag.</summary>
        [UnityTest]
        public IEnumerator EachOperativeReportsItsOwnAbilityTag()
        {
            var expected = new System.Collections.Generic.Dictionary<string, string>
            {
                ["Cyber Shogun"] = "parry", ["Oceanus"] = "douse", ["Apex Titan"] = "slam",
                ["Aura Phoenicia"] = "resonate", ["Mirage Blade"] = "phase", ["Surya Prime"] = "bulwark",
            };
            foreach (var pair in expected)
            {
                var player = Spawn(pair.Key);
                yield return null;
                Assert.That(player.AbilityTag, Is.EqualTo(pair.Value), pair.Key);
            }
        }

        /// <summary>Titan's slam breaks rubble in range, Shogun cannot, and a distant wall is untouched.</summary>
        [UnityTest]
        public IEnumerator TitanSlamBreaksRubbleButShogunCannotAndRangeMatters()
        {
            var shogun = Spawn("Cyber Shogun");
            yield return null;
            var rubble = Gate(shogun, GateKind.RubbleWall, new Vector2(120f, 40f));
            shogun.TriggerSignatureAbility();
            Assert.That(rubble.Cleared, Is.False);

            var titan = Spawn("Apex Titan");
            yield return null;
            titan.TriggerSignatureAbility();
            Assert.That(rubble.Cleared, Is.True);

            var far = Spawn("Apex Titan");
            yield return null;
            var distant = Gate(far, GateKind.RubbleWall, new Vector2(900f, 0f));
            far.TriggerSignatureAbility();
            Assert.That(distant.Cleared, Is.False, "a slam out of range does nothing");
        }

        /// <summary>Oceanus douses fire only when facing it.</summary>
        [UnityTest]
        public IEnumerator OceanusDousesFireOnlyWhenFacingIt()
        {
            var away = Spawn("Oceanus");
            yield return null;
            away.GetComponentInChildren<GodotAnimatedSprite2D>().FlipH = true;   // facing left, the fire is to the right
            var fire = Gate(away, GateKind.FireVent, new Vector2(300f, 40f));
            away.TriggerSignatureAbility();
            Assert.That(fire.Cleared, Is.False);

            var facing = Spawn("Oceanus");
            yield return null;
            facing.GetComponentInChildren<GodotAnimatedSprite2D>().FlipH = false;
            // Both fall (there is no floor here); put the second where the first now is, beside the fire.
            facing.GetComponent<GodotCharacterBody2D>().Position = away.GetComponent<GodotCharacterBody2D>().Position;
            facing.TriggerSignatureAbility();
            Assert.That(fire.Cleared, Is.True);
        }

        /// <summary>Phoenicia's pulse opens the sonic lock; no other operative's ability does.</summary>
        [UnityTest]
        public IEnumerator OnlyPhoeniciaOpensTheSonicLock()
        {
            var aura = Spawn("Aura Phoenicia");
            yield return null;
            var door = Gate(aura, GateKind.SonicLock, new Vector2(-200f, 40f));
            aura.TriggerSignatureAbility();
            Assert.That(door.Cleared, Is.True);

            foreach (string name in new[] { "Cyber Shogun", "Oceanus", "Apex Titan", "Mirage Blade", "Surya Prime" })
            {
                var player = Spawn(name);
                yield return null;
                var lockedDoor = Gate(player, GateKind.SonicLock, new Vector2(100f, 40f));
                player.TriggerSignatureAbility();
                Assert.That(lockedDoor.Cleared, Is.False, name);
            }
        }

        private static float Total(CyberShogun p) => p.CurrentHealth + p.CurrentShield;

        /// <summary>Mirage's phase ignores hazards but not ranged fire; Surya's bulwark absorbs both; with no window hazards hurt.</summary>
        [UnityTest]
        public IEnumerator DefensiveWindowsChangeWhatDamageIsTaken()
        {
            var source = new GameObject("source").AddComponent<PalaceObjective>();
            source.transform.SetParent(_root.transform, false);

            var mirage = Spawn("Mirage Blade");
            yield return null;
            mirage.TriggerSignatureAbility();
            Assert.That(mirage.IsPhased, Is.True);
            float before = Total(mirage);
            mirage.TakeDamage(40f);
            Assert.That(Total(mirage), Is.EqualTo(before), "phased: hazards pass through");
            mirage.TakeDamageFrom(40f, Vector2.zero, source);
            Assert.That(Total(mirage), Is.LessThan(before), "phased: ranged fire still hurts");

            var surya = Spawn("Surya Prime");
            yield return null;
            surya.TriggerSignatureAbility();
            Assert.That(surya.IsBulwarked, Is.True);
            before = Total(surya);
            surya.TakeDamage(60f);
            surya.TakeDamageFrom(60f, Vector2.zero, source);
            Assert.That(Total(surya), Is.EqualTo(before), "bulwark absorbs hazards and ranged fire");

            var plain = Spawn("Surya Prime");
            yield return null;
            before = Total(plain);
            plain.TakeDamage(30f);
            Assert.That(Total(plain), Is.LessThan(before), "without a window hazards hurt");
        }

        /// <summary>Shogun's parry reflects a ranged attack back at its source and takes no damage.</summary>
        [UnityTest]
        public IEnumerator ShogunParryReflectsRangedAttack()
        {
            var attacker = new GameObject("attacker").AddComponent<PalaceObjective>();
            attacker.Kind = "Beacon";
            attacker.transform.SetParent(_root.transform, false);
            var shogun = Spawn("Cyber Shogun");
            yield return null;
            int deflected = 0;
            shogun.ParryDeflected += _ => deflected++;
            shogun.TriggerSignatureAbility();
            Assert.That(shogun.IsParrying, Is.True);
            float before = Total(shogun);
            shogun.TakeDamageFrom(40f, Vector2.zero, attacker);
            Assert.That(Total(shogun), Is.EqualTo(before));
            Assert.That(deflected, Is.EqualTo(1));
            Assert.That(attacker.CurrentHealth, Is.LessThan(210f));
        }

        /// <summary>The cooldown blocks an immediate second use.</summary>
        [UnityTest]
        public IEnumerator AbilityCooldownBlocksImmediateReuse()
        {
            var titan = Spawn("Apex Titan");
            yield return null;
            int uses = 0;
            titan.AbilityUsed += _ => uses++;
            titan.TriggerSignatureAbility();
            titan.TriggerSignatureAbility();
            Assert.That(uses, Is.EqualTo(1));
            Assert.That(titan.AbilityCooldownTimer, Is.GreaterThan(0f));
        }

        /// <summary>Profile checks from Phase 6: Shogun's defaults, Surya's tank stats, Mirage's dash, Titan's armor.</summary>
        [UnityTest]
        public IEnumerator OperativeProfilesCarryTheirDocumentedStats()
        {
            var shogun = Spawn("Cyber Shogun");
            yield return null;
            Assert.That(shogun.ActiveProfile.DisplayName, Is.EqualTo("Cyber Shogun"));
            Assert.That(shogun.ActiveProfile.CivilianName, Is.EqualTo("Kaito Kurogane"));
            Assert.That(shogun.MaxHealth, Is.EqualTo(100f).Within(0.01f));
            Assert.That(shogun.MaxShield, Is.EqualTo(50f).Within(0.01f));
            Assert.That(shogun.DashCooldown, Is.EqualTo(1f).Within(0.01f));

            var surya = Spawn("Surya Prime");
            yield return null;
            Assert.That(surya.ActiveProfile.CivilianName, Is.EqualTo("Arjun Varma"));
            Assert.That(surya.MaxHealth, Is.EqualTo(140f).Within(0.01f));
            Assert.That(surya.CurrentShield, Is.EqualTo(80f).Within(0.01f));
            Assert.That(surya.DashCooldown, Is.EqualTo(1.4f).Within(0.01f));
            Assert.That(surya.ActiveProfile.DamageReduction, Is.EqualTo(0.15f).Within(0.01f));

            var mirage = Spawn("Mirage Blade");
            yield return null;
            Assert.That(mirage.MaxHealth, Is.EqualTo(80f).Within(0.01f));
            Assert.That(mirage.MaxShield, Is.EqualTo(40f).Within(0.01f));
            Assert.That(mirage.DashCooldown, Is.EqualTo(0.6f).Within(0.01f));
            Assert.That(mirage.ActiveProfile.DashSpeed, Is.EqualTo(1000f).Within(0.01f));

            var titan = Spawn("Apex Titan");
            yield return null;
            Assert.That(titan.CurrentShield, Is.EqualTo(60f).Within(0.01f));
            titan.TakeDamage(50f);   // 20% armor: 40 net, absorbed by the shield
            Assert.That(titan.CurrentShield, Is.EqualTo(20f).Within(0.01f));
            Assert.That(titan.CurrentHealth, Is.EqualTo(160f).Within(0.01f));
        }
    }
}
