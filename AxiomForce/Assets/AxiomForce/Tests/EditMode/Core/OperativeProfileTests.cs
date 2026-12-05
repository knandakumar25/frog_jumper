using System.Linq;
using NUnit.Framework;

namespace AxiomForce.Tests.Core
{
    /// <summary>Verifies all six operative profiles, aliases, and stat invariants.</summary>
    public class OperativeProfileTests
    {
        [Test]
        public void AllSixProfilesAreRegisteredWithExpectedIds()
        {
            var ids = OperativeRegistry.AllProfiles.Select(p => p.Id).ToArray();
            Assert.That(ids, Is.EquivalentTo(new[]
            {
                "cyber_shogun", "surya_prime", "oceanus", "mirage_blade", "apex_titan", "phoenicia"
            }));
        }

        [TestCase("Cyber Shogun", "cyber_shogun", 100f, 50f)]
        [TestCase("Arjun", "surya_prime", 140f, 80f)]
        [TestCase("Kiana", "oceanus", 90f, 70f)]
        [TestCase("Zayd", "mirage_blade", 80f, 40f)]
        [TestCase("Tariq", "apex_titan", 160f, 60f)]
        [TestCase("Maya", "phoenicia", 95f, 55f)]
        [TestCase(null, "cyber_shogun", 100f, 50f)]
        public void LookupResolvesDisplayNamesAliasesAndFallback(string? query, string expectedId, float hp, float shield)
        {
            var profile = OperativeRegistry.GetProfile(query);
            Assert.That(profile.Id, Is.EqualTo(expectedId));
            Assert.That(profile.MaxHealth, Is.EqualTo(hp));
            Assert.That(profile.MaxShield, Is.EqualTo(shield));
        }
    }
}
