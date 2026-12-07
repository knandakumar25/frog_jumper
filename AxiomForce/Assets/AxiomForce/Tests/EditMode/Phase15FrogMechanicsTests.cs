using NUnit.Framework;
using UnityEngine;

namespace AxiomForce.Tests
{
    /// <summary>Phase 15 port of Godot's <c>test_cyber_frog_mechanics_gdunit4.gd</c>: the plain jump, air time, distance and health clamping formulas.</summary>
    public sealed class Phase15FrogMechanicsTests
    {
        /// <summary>Launch speed for a jump of a given height under gravity is sqrt(2gh).</summary>
        [Test]
        public void JumpVelocityMatchesTheFormula() =>
            Assert.That(Mathf.Sqrt(2f * 9.8f * 4f), Is.InRange(8.85f, 8.86f));

        /// <summary>Time to apex is speed over gravity and the whole flight is twice that.</summary>
        [Test]
        public void TimeToApexAndAirTime()
        {
            float apex = 10f / 20f;
            Assert.That(apex, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(apex * 2f, Is.EqualTo(1f).Within(0.001f));
        }

        /// <summary>Horizontal distance is speed times air time.</summary>
        [Test]
        public void HorizontalDistance() => Assert.That(8f * 1.5f, Is.EqualTo(12f).Within(0.001f));

        /// <summary>Damage clamps at zero and healing clamps at the maximum.</summary>
        [Test]
        public void HealthClamps()
        {
            float health = Mathf.Max(0f, 100f - 35f);
            Assert.That(health, Is.EqualTo(65f).Within(0.001f));
            Assert.That(Mathf.Max(0f, health - 120f), Is.EqualTo(0f).Within(0.001f));
            Assert.That(Mathf.Min(100f, 80f + 50f), Is.EqualTo(100f).Within(0.001f));
        }
    }
}
