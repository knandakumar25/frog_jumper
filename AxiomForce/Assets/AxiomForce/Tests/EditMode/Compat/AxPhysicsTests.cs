using AxiomForce.Compat.Physics;
using NUnit.Framework;

namespace AxiomForce.Tests.Compat
{
    using AxCharacterBody2D = AxiomForce.Compat.Physics.AxCharacterBody2D;

    /// <summary>
    /// Tests for the Phase 5c the original physics port in Core: the SAT solver, <c>test_body_motion</c> and
    /// <c>CharacterBody2D</c> motion. Exact expected values come from the original engine golden of
    /// <c>p5_physics_bodies</c> (the parity run checks the full 300-tick trace).
    /// </summary>
    public sealed class AxPhysicsTests
    {
        private static GVector2 V(float x, float y) => new GVector2(x, y);

        private sealed class CountSink : IAxContactSink
        {
            public int Count;
            public GVector2 LastA, LastB;
            public void Contact(GVector2 a, GVector2 b) { Count++; LastA = a; LastB = b; }
        }

        /// <summary>A static rectangle body of <paramref name="size"/> centred at <paramref name="pos"/>.</summary>
        private static AxCollisionObject2D Wall(AxPhysicsSpace2D space, GVector2 pos, GVector2 size, bool oneWay = false)
        {
            var o = new AxCollisionObject2D { Mode = AxBodyMode.Static, Transform = GTransform2D.Translation(pos) };
            o.Shapes.Add(new AxShapeEntry(new AxRectangleShape2D(size)) { OneWay = oneWay, OneWayMargin = 10f });
            space.Add(o);
            return o;
        }

        private static AxCharacterBody2D Box(AxPhysicsSpace2D space, GVector2 pos, GVector2 size)
        {
            var b = new AxCharacterBody2D(space) { Position = pos };
            b.Body.Shapes.Add(new AxShapeEntry(new AxRectangleShape2D(size)));
            space.Add(b.Body);
            return b;
        }

        [Test]
        public void OverlappingRectanglesCollideWithContacts()
        {
            var a = new AxRectangleShape2D(V(20, 20));
            var sink = new CountSink();
            Assert.That(AxCollisionSolver2D.Solve(a, GTransform2D.Translation(V(0, 0)), GVector2.Zero, a, GTransform2D.Translation(V(15, 0)), GVector2.Zero, sink, null), Is.True);
            Assert.That(sink.Count, Is.EqualTo(2), "edge against edge gives two contacts");
        }

        [Test]
        public void SeparatedShapesDoNotCollideUntilTheMarginCoversTheGap()
        {
            var circle = new AxCircleShape2D(10f);
            var rect = new AxRectangleShape2D(V(20, 20));
            GTransform2D xc = GTransform2D.Translation(V(0, 0)), xr = GTransform2D.Translation(V(21, 0));   // gap of 1 px
            Assert.That(AxCollisionSolver2D.Solve(circle, xc, GVector2.Zero, rect, xr, GVector2.Zero, null, null), Is.False);
            Assert.That(AxCollisionSolver2D.Solve(circle, xc, GVector2.Zero, rect, xr, GVector2.Zero, null, null, 1.5f), Is.True);
        }

        [Test]
        public void ACastFindsAShapeInThePath()
        {
            var r = new AxRectangleShape2D(V(10, 10));
            GTransform2D from = GTransform2D.Translation(V(0, 0)), wall = GTransform2D.Translation(V(100, 0));
            Assert.That(AxCollisionSolver2D.Solve(r, from, V(200, 0), r, wall, GVector2.Zero, null, null), Is.True);
            Assert.That(AxCollisionSolver2D.Solve(r, from, V(50, 0), r, wall, GVector2.Zero, null, null), Is.False);
        }

        [Test]
        public void TestBodyMotionStopsOnTheFloorAndReportsAnUpNormal()
        {
            var space = new AxPhysicsSpace2D();
            Wall(space, V(0, 100), V(400, 20));
            var b = Box(space, V(0, 0), V(20, 20));
            bool hit = space.TestBodyMotion(b.Body, new AxMotionParameters(b.Body.Transform, V(0, 200), 0.08f), out var r);
            Assert.That(hit, Is.True);
            Assert.That(r.CollisionNormal.Y, Is.EqualTo(-1f).Within(1e-5f));
            Assert.That(r.Travel.Y, Is.InRange(79f, 80f), "the box bottom stops at the floor top (y = 90)");
            Assert.That(r.Collider, Is.Not.Null);
        }

        [Test]
        public void TheMaskDecidesWhatIsHit()
        {
            var space = new AxPhysicsSpace2D();
            Wall(space, V(0, 100), V(400, 20));
            var b = Box(space, V(0, 0), V(20, 20));
            b.Body.CollisionMask = 2;   // the wall is on layer 1
            Assert.That(space.TestBodyMotion(b.Body, new AxMotionParameters(b.Body.Transform, V(0, 200), 0.08f), out _), Is.False);
        }

        [Test]
        public void MoveAndSlideRestsOnTheFloorAtReferencesHeight()
        {
            // The Runner of p5_physics_bodies: 40 x 80 at y 340 on a floor whose top is y 380. The original's tick 0 leaves it
            // at 339.925 (lifted by the recovery step out of the 0.08 margin) and on the floor.
            var space = new AxPhysicsSpace2D();
            Wall(space, V(0, 400), V(1700, 40));
            var b = Box(space, V(-750, 340), V(40, 80));
            b.Velocity = V(250, (float)(0 + 2500.0 / 60.0));
            b.MoveAndSlide(1.0 / 60.0);
            Assert.That(b.IsOnFloor, Is.True);
            Assert.That(b.Position.X, Is.EqualTo(-745.833f).Within(0.0005f));
            Assert.That(b.Position.Y, Is.EqualTo(339.925f).Within(0.0005f));
            Assert.That(b.Velocity.Y, Is.EqualTo(0f), "gravity is reset on the floor");
        }

        [Test]
        public void AOneWayPlatformLetsABodyThroughFromBelowButNotAbove()
        {
            var space = new AxPhysicsSpace2D();
            Wall(space, V(0, 0), V(400, 20), oneWay: true);
            var up = Box(space, V(0, 60), V(20, 20));
            up.Velocity = V(0, -6000);   // 100 px this step, through the platform
            up.MoveAndSlide(1.0 / 60.0);
            Assert.That(up.Position.Y, Is.EqualTo(-40f).Within(0.001f));
            space.Remove(up.Body);

            var down = Box(space, V(0, -60), V(20, 20));
            down.Velocity = V(0, 6000);
            down.MoveAndSlide(1.0 / 60.0);
            Assert.That(down.IsOnFloor, Is.True);
            Assert.That(down.Position.Y, Is.InRange(-21f, -19.9f), "lands on the top (y = -10)");
        }

        [Test]
        public void FloatingModeTurnsEveryContactIntoAWall()
        {
            var space = new AxPhysicsSpace2D();
            Wall(space, V(0, 100), V(400, 20));
            var b = Box(space, V(0, 70), V(20, 20));
            b.MotionMode = AxMotionMode.Floating;
            b.Velocity = V(0, 600);
            b.MoveAndSlide(1.0 / 60.0);
            Assert.That(b.IsOnFloor, Is.False);
            Assert.That(b.IsOnWall, Is.True);
            Assert.That(b.WallNormal.Y, Is.EqualTo(-1f).Within(1e-5f));
        }

        [Test]
        public void SlidingAlongAWallKeepsTheParallelMotion()
        {
            var space = new AxPhysicsSpace2D();
            Wall(space, V(100, 0), V(20, 400));
            var b = Box(space, V(79, 0), V(20, 20));
            b.MotionMode = AxMotionMode.Floating;
            b.Velocity = V(600, 600);   // 10 px right (blocked) and 10 px down
            b.MoveAndSlide(1.0 / 60.0);
            Assert.That(b.Position.X, Is.LessThan(80f));
            Assert.That(b.Position.Y, Is.GreaterThan(5f), "the downward part of the motion survives the slide");
        }
    }
}
