using System.Globalization;
using AxiomForce.GodotCompat.Particles;
using AxiomForce.GodotCompat.Physics;
using NUnit.Framework;

namespace AxiomForce.Tests.GodotCompat
{
    /// <summary>
    /// Tests for the Phase 5d CPUParticles2D port in Core: Godot's PCG generator, curve sampling, the half-precision
    /// colour rule, emission timing (explosiveness, one-shot, pre-process, the enter-tree draw step) and the measured
    /// rectangle draw order. Expected values come from Godot 4.7.2 (printed by a GDScript run or measured from the
    /// <c>p5_particles</c> probe); the parity job checks whole scenes pixel for pixel.
    /// </summary>
    public sealed class GodotParticlesTests
    {
        private const double Frame = 1.0 / 60.0;

        /// <summary>A node stand-in: a fixed global transform, always visible, a 1/60 s idle step.</summary>
        private sealed class Host : IGodotParticleHost
        {
            public GTransform2D Xform = GTransform2D.Identity;
            public GTransform2D GlobalTransform => Xform;
            public bool IsVisibleInTree => true;
            public double ProcessDeltaTime => Frame;
        }

        /// <summary>An emitter in the tree with a fixed seed and no motion unless a test adds it.</summary>
        private static GodotCpuParticleEmitter Still(Host host, int amount, uint seed = 1157)
        {
            var e = new GodotCpuParticleEmitter(host) { Amount = amount, UseFixedSeed = true, Seed = seed, Gravity = GVector2.Zero };
            e.EnterTree();
            return e;
        }

        private static int ActiveCount(GodotCpuParticleEmitter e)
        {
            int n = 0;
            foreach (var p in e.Particles) if (p.Active) n++;
            return n;
        }

        [Test]
        public void ThePcgGeneratorMatchesGodotsRandomNumberGenerator()
        {
            // Printed by Godot 4.7.2: RandomNumberGenerator with seed 101, six randf() then randi() after reseeding.
            var r = new GodotRandomPcg();
            r.Seed(101);
            string[] expected = { "0.012247916", "0.583243132", "0.391725898", "0.002456860", "0.322409183", "0.467846334" };
            foreach (string s in expected)
                Assert.That(((double)r.Randf()).ToString("F9", CultureInfo.InvariantCulture), Is.EqualTo(s));
            r.Seed(101);
            Assert.That(r.Rand(), Is.EqualTo(59339390u));
        }

        [Test]
        public void ACurveIsSampledAsGodotsBezierSegments()
        {
            var c = new GodotCurve().Add(0f, 1f).Add(1f, 0f);   // the hazard floor's scale curve
            Assert.That(c.Sample(0f), Is.EqualTo(1f));
            Assert.That(c.Sample(1f), Is.EqualTo(0f));
            Assert.That(c.Sample(0.5f), Is.EqualTo(0.5f));
            Assert.That(c.Sample(0.25f), Is.EqualTo(0.84375f), "flat tangents: (1-t)^2 (1 + 2t)");
            Assert.That(c.Sample(-1f), Is.EqualTo(1f), "before the first point");
        }

        [Test]
        public void ColoursAreRoundedToHalfPrecision()
        {
            // Measured in Godot: colour 0.1 draws as 25 (not 26) and alpha 0.9 as 229 (not 230).
            Assert.That(GodotCpuParticleEmitter.HalfPrecision(0.1f), Is.EqualTo(0.0999755859375f));
            Assert.That(GodotCpuParticleEmitter.HalfPrecision(0.9f), Is.EqualTo(0.89990234375f));
            Assert.That(GodotCpuParticleEmitter.HalfPrecision(0.9999f), Is.EqualTo(1f));
            Assert.That(GodotCpuParticleEmitter.HalfPrecision(0f), Is.EqualTo(0f));
        }

        [Test]
        public void RectangleEmissionDrawsYBeforeX()
        {
            // Measured: with seed 1158 Godot put the particle at (-268.9, 41.6) inside 400 x 200 extents.
            var e = Still(new Host(), 1, 1158);
            e.EmissionShape = GodotEmissionShape.Rectangle;
            e.EmissionRectExtents = new GVector2(400f, 200f);
            e.UpdateInternal();
            GVector2 o = e.Particles[0].Transform.Origin;
            Assert.That(o.X, Is.EqualTo(-268.943f).Within(0.001f));
            Assert.That(o.Y, Is.EqualTo(41.624f).Within(0.001f));
        }

        [Test]
        public void ZeroExplosivenessSpreadsBirthsOverTheLifetime()
        {
            var e = Still(new Host(), 10);
            e.Lifetime = 1.0;
            e.UpdateInternal();
            Assert.That(ActiveCount(e), Is.EqualTo(1), "particle i is born at i / amount of the lifetime");
            for (int i = 0; i < 30; i++) e.UpdateInternal();
            Assert.That(ActiveCount(e), Is.EqualTo(6), "31 frames (0.517 s): births at 0, 0.1, ... 0.5");
        }

        [Test]
        public void AOneShotBurstStopsAndReportsFinished()
        {
            var e = Still(new Host(), 8);
            e.Lifetime = 0.1;
            e.OneShot = true;
            e.ExplosivenessRatio = 1f;
            int finished = 0;
            e.Finished += () => finished++;
            e.UpdateInternal();
            Assert.That(ActiveCount(e), Is.EqualTo(8), "explosiveness 1: all at once");
            for (int i = 0; i < 20 && e.Active; i++) e.UpdateInternal();
            Assert.That(e.Emitting, Is.False);
            Assert.That(e.Active, Is.False);
            Assert.That(finished, Is.EqualTo(1));
            Assert.That(ActiveCount(e), Is.EqualTo(0));
        }

        [Test]
        public void PreProcessRunsBeforeTheFirstFrame()
        {
            var e = Still(new Host(), 30);
            e.Lifetime = 2.0;
            e.PreProcessTime = 1.0;
            e.UpdateInternal();
            Assert.That(e.Time, Is.EqualTo(1.0 + Frame).Within(0.001), "1 s in 1/30 s steps, then the frame");
            Assert.That(ActiveCount(e), Is.EqualTo(16), "births every 2/30 s up to 1.017 s");
        }

        [Test]
        public void EnteringTheTreeGivesOneExtraDrawStep()
        {
            var e = Still(new Host(), 4);
            e.FlushQueuedRedraw();
            Assert.That(e.Time, Is.EqualTo(Frame).Within(1e-9), "the queued redraw steps a new emitter at time zero");
            e.FlushQueuedRedraw();
            Assert.That(e.Time, Is.EqualTo(Frame).Within(1e-9), "only once");
            e.UpdateInternal();
            Assert.That(e.Time, Is.EqualTo(2 * Frame).Within(1e-9));
        }

        [Test]
        public void NodeScaleMovesParticlesButDoesNotResizeThem()
        {
            var host = new Host { Xform = new GTransform2D(new GVector2(2.5f, 0f), new GVector2(0f, 2.5f), GVector2.Zero) };
            var e = Still(host, 1);
            e.SetParamMin(GodotParticleParam.Scale, 3f);
            e.SetParamMax(GodotParticleParam.Scale, 3f);
            e.SetParamMin(GodotParticleParam.InitialLinearVelocity, 60f);
            e.SetParamMax(GodotParticleParam.InitialLinearVelocity, 60f);
            e.Spread = 0f;
            e.UpdateInternal();
            var p = e.Particles[0];
            Assert.That(p.Transform.Col0.X, Is.EqualTo(3f), "size comes from scale_amount only");
            Assert.That(p.Velocity.X, Is.EqualTo(150f).Within(0.001f), "the node scale multiplies the initial velocity");
        }
    }
}
