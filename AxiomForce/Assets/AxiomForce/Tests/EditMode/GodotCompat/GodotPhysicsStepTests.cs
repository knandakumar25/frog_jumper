using System.Collections.Generic;
using AxiomForce.GodotCompat.Physics;
using NUnit.Framework;

namespace AxiomForce.Tests.GodotCompat
{
    /// <summary>
    /// Tests for Phase 5c slice 2 of the Godot physics port in Core: the space step (kinematic transforms applied at
    /// the step), Area2D signals and their timing (found at the step, emitted at the next flush), monitoring switched
    /// off and on, ray and shape queries, and the float rounding rule. The parity job <c>p5_physics_areas</c> checks the
    /// same behaviour against Godot 4.7.2 over 300 ticks.
    /// </summary>
    public sealed class GodotPhysicsStepTests
    {
        private static GVector2 V(float x, float y) => new GVector2(x, y);

        /// <summary>A static rectangle body of full <paramref name="size"/> centred at <paramref name="pos"/>.</summary>
        private static GodotCollisionObject2D Wall(GodotPhysicsSpace2D space, GVector2 pos, GVector2 size)
        {
            var o = new GodotCollisionObject2D { Mode = GodotBodyMode.Static, Transform = GTransform2D.Translation(pos) };
            o.Shapes.Add(new GodotShapeEntry(new GodotRectangleShape2D(size)));
            space.Add(o);
            return o;
        }

        /// <summary>A monitoring area with one shape at <paramref name="pos"/>.</summary>
        private static GodotAreaObject2D Area(GodotPhysicsSpace2D space, GVector2 pos, GodotShape2D shape)
        {
            var a = new GodotAreaObject2D { Transform = GTransform2D.Translation(pos) };
            a.Shapes.Add(new GodotShapeEntry(shape));
            space.Add(a);
            return a;
        }

        /// <summary>One Godot physics tick with nothing moved by script: flush, then step.</summary>
        private static void Tick(GodotPhysicsSpace2D space)
        {
            space.FlushQueries();
            space.FlushTransforms();
            space.Step(1f / 60f);
        }

        [Test]
        public void AKinematicTransformReachesTheServerOnlyAtTheStep()
        {
            var space = new GodotPhysicsSpace2D();
            var k = new GodotCollisionObject2D { Mode = GodotBodyMode.Kinematic, Transform = GTransform2D.Translation(V(0, 0)) };
            k.Shapes.Add(new GodotShapeEntry(new GodotRectangleShape2D(V(10, 10))));
            space.Add(k);
            k.SetTransform(GTransform2D.Translation(V(50, 0)));
            Assert.That(k.Transform.Origin.X, Is.EqualTo(0f), "still at the old place until the step");
            space.Step(1f / 60f);
            Assert.That(k.Transform.Origin.X, Is.EqualTo(50f));
            Assert.That(k.LinearVelocity.X, Is.EqualTo(3000f).Within(0.01f), "velocity = motion / step, as Godot's integrate_forces");
        }

        [Test]
        public void BodySignalsAreFoundAtTheStepAndEmittedAtTheNextFlush()
        {
            var space = new GodotPhysicsSpace2D();
            var area = Area(space, V(0, 0), new GodotRectangleShape2D(V(100, 100)));
            var body = Wall(space, V(200, 0), V(10, 10));
            var log = new List<string>();
            area.BodyEntered += o => log.Add("in");
            area.BodyExited += o => log.Add("out");

            Tick(space);
            body.SetTransform(GTransform2D.Translation(V(0, 0)));
            space.Step(1f / 60f);
            Assert.That(log, Is.Empty, "nothing is emitted during the step");
            space.FlushQueries();
            Assert.That(log, Is.EqualTo(new[] { "in" }));
            Assert.That(area.GetOverlappingBodies(), Does.Contain(body));

            body.SetTransform(GTransform2D.Translation(V(200, 0)));
            Tick(space);
            space.FlushQueries();
            Assert.That(log, Is.EqualTo(new[] { "in", "out" }));
            Assert.That(area.HasOverlappingBodies(), Is.False);
        }

        [Test]
        public void TurningMonitoringOffEmitsTheExitsAtOnceAndOnFindsThemAgain()
        {
            var space = new GodotPhysicsSpace2D();
            var area = Area(space, V(0, 0), new GodotRectangleShape2D(V(100, 100)));
            Wall(space, V(0, 0), V(10, 10));
            var log = new List<string>();
            area.BodyEntered += o => log.Add("in");
            area.BodyExited += o => log.Add("out");
            Tick(space);
            space.FlushQueries();
            Assert.That(log, Is.EqualTo(new[] { "in" }));

            area.Monitoring = false;
            Assert.That(log, Is.EqualTo(new[] { "in", "out" }), "exits are emitted immediately, as Godot's _clear_monitoring");
            Tick(space);
            space.FlushQueries();
            Assert.That(log.Count, Is.EqualTo(2), "no signals while monitoring is off");

            area.Monitoring = true;
            Tick(space);
            space.FlushQueries();
            Assert.That(log, Is.EqualTo(new[] { "in", "out", "in" }));
        }

        [Test]
        public void AreasThatOnlyTouchStillOverlap()
        {
            // Godot's broadphase boxes are loose and its SAT treats touching as overlapping: a circle whose edge lies
            // exactly on a rectangle's edge enters it (p5_physics_areas: the Probe enters the Zone on that tick).
            var space = new GodotPhysicsSpace2D();
            var zone = Area(space, V(-150, 150), new GodotRectangleShape2D(V(200, 200)));
            var probe = Area(space, V(-280, 150), new GodotCircleShape2D(30f));
            int entered = 0;
            zone.AreaEntered += o => entered++;
            Tick(space);
            space.FlushQueries();
            Assert.That(entered, Is.EqualTo(1));
            Assert.That(zone.GetOverlappingAreas(), Does.Contain(probe));
        }

        [Test]
        public void ARayReturnsTheNearestHitWithItsNormal()
        {
            var space = new GodotPhysicsSpace2D();
            var far = Wall(space, V(0, 200), V(100, 20));
            var near = Wall(space, V(0, 100), V(100, 20));
            Assert.That(space.IntersectRay(V(0, 0), V(0, 300), uint.MaxValue, out var hit), Is.True);
            Assert.That(hit.Collider, Is.SameAs(near), "nearest along the ray, not the first registered");
            Assert.That(hit.Position.Y, Is.EqualTo(90f));
            Assert.That(hit.Normal.Y, Is.EqualTo(-1f));
            Assert.That(space.IntersectRay(V(0, 0), V(0, 300), uint.MaxValue, out hit, exclude: new[] { near }), Is.True);
            Assert.That(hit.Collider, Is.SameAs(far));
        }

        [Test]
        public void ARayStartingInsideAShapeSkipsItUnlessHitFromInsideIsSet()
        {
            var space = new GodotPhysicsSpace2D();
            var floor = Wall(space, V(0, 100), V(100, 20));
            Assert.That(space.IntersectRay(V(0, 100), V(0, 200), uint.MaxValue, out _), Is.False);
            Assert.That(space.IntersectRay(V(0, 100), V(0, 200), uint.MaxValue, out var hit, hitFromInside: true), Is.True);
            Assert.That(hit.Collider, Is.SameAs(floor));
            Assert.That(hit.Position.Y, Is.EqualTo(100f), "the hit is the ray's start");
            Assert.That(hit.Normal.X == 0f && hit.Normal.Y == 0f, Is.True, "with a zero normal");
        }

        [Test]
        public void AShapeQueryFindsAreasOnlyWhenAsked()
        {
            var space = new GodotPhysicsSpace2D();
            var wall = Wall(space, V(0, 0), V(20, 20));
            var area = Area(space, V(40, 0), new GodotCircleShape2D(10f));
            var probe = new GodotCircleShape2D(50f);
            var bodiesOnly = space.IntersectShape(probe, GTransform2D.Translation(V(10, 0)), uint.MaxValue);
            Assert.That(bodiesOnly.ConvertAll(r => r.obj), Is.EqualTo(new[] { wall }));
            var both = space.IntersectShape(probe, GTransform2D.Translation(V(10, 0)), uint.MaxValue, collideWithAreas: true);
            Assert.That(both.ConvertAll(r => r.obj), Is.EquivalentTo(new GodotCollisionObject2D[] { wall, area }));
            Assert.That(space.IntersectShape(probe, GTransform2D.Translation(V(10, 0)), uint.MaxValue, collideWithAreas: true, maxResults: 1).Count, Is.EqualTo(1));
        }

        [Test]
        public void DotRoundsEachProductToFloatAsGodotDoes()
        {
            // 4097 * 4097 = 16785409 is not a float; rounding each product (16785408) and then the sum gives 16785408,
            // while keeping the products in double (as Unity's Mono JIT may) gives 16785410.
            Assert.That(V(4097f, 1f).Dot(V(4097f, 1f)), Is.EqualTo(16785408f));
        }
    }
}
