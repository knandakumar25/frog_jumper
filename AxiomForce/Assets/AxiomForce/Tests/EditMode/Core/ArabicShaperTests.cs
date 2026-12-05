using NUnit.Framework;

namespace AxiomForce.Tests.Core
{
    /// <summary>Verifies contextual Arabic shaping and LTR-safe run reversal for TextMeshPro.</summary>
    public class ArabicShaperTests
    {
        [Test]
        public void NonArabicTextPassesThroughUnchanged()
        {
            Assert.That(ArabicShaper.Shape("AXIOM FORCE", reverseArabicRuns: true), Is.EqualTo("AXIOM FORCE"));
            Assert.That(ArabicShaper.Shape("שלום", reverseArabicRuns: false), Is.EqualTo("שלום"));
            Assert.That(ArabicShaper.Shape("", reverseArabicRuns: true), Is.Empty);
        }

        [Test]
        public void ShapesContextualFormsAndLamAlefLigature()
        {
            // سلام = Seen(initial) + Lam-Alef(final ligature) + Meem(isolated)
            string shaped = ArabicShaper.Shape("سلام");
            Assert.That(shaped, Is.EqualTo("\uFEB3\uFEFC\uFEE1"));
        }

        [Test]
        public void ReversesOnlyArabicRunsWhenLtrModeRequested()
        {
            string shaped = ArabicShaper.Shape("Arabic (العربية)", reverseArabicRuns: true);
            Assert.That(shaped, Does.StartWith("Arabic ("));
            Assert.That(shaped, Does.EndWith(")"));
            Assert.That(shaped, Does.Not.Contain("\u0639")); // Base Ain replaced with Presentation Form-B.
        }
    }
}
