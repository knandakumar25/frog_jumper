using AxiomForce.GodotCompat;
using AxiomForce.GodotCompat.Physics;
using NUnit.Framework;

namespace AxiomForce.Tests.GodotCompat
{
    /// <summary>
    /// Tests for the Phase 5 camera rig's Core port (<see cref="GodotCamera2DState"/>, <see cref="GodotCameraViewport2D"/>):
    /// the first snap, hard limits (one side and split), position smoothing per step, the extra smoothing step that
    /// Godot's immediate setters take, non-uniform zoom in the canvas transform, and handing the viewport between
    /// cameras. The first test uses a value from the Godot 4.7.2 <c>p5_camera</c> golden; the parity job checks every
    /// tick and frame of the whole scene.
    /// </summary>
    public sealed class GodotCameraTests
    {
        private const float Tol = 0.0001f;

        /// <summary>A camera that follows a settable position, entered into <paramref name="vp"/> after <paramref name="setup"/>.</summary>
        private sealed class Rig
        {
            public GVector2 Pos;
            public readonly GodotCamera2DState Cam;
            public Rig(GVector2 pos) { Pos = pos; Cam = new GodotCamera2DState(() => Pos); }
        }

        private static GodotCameraViewport2D Viewport(float w = 1920f, float h = 1080f) =>
            new GodotCameraViewport2D { VisibleSize = new GVector2(w, h) };

        private static void AssertCenter(GodotCamera2DState cam, float x, float y, float tol = Tol)
        {
            Assert.That(cam.ScreenCenterPosition.X, Is.EqualTo(x).Within(tol), "center x");
            Assert.That(cam.ScreenCenterPosition.Y, Is.EqualTo(y).Within(tol), "center y");
        }

        [Test]
        public void CodeLevelCameraMatchesTheGodotGoldenOnItsFirstTick()
        {
            // p5_camera at 1920x1080, tick 0: left limit and bottom limit apply, then the -80 offset.
            var vp = Viewport();
            var r = new Rig(new GVector2(300f, 760f));
            var c = r.Cam;
            c.LimitLeft = 0; c.LimitRight = 3200; c.LimitTop = -200; c.LimitBottom = 1300;
            c.PositionSmoothingEnabled = true;
            c.PositionSmoothingSpeed = 7f;
            c.Offset = new GVector2(0f, -80f);
            c.Zoom = new GVector2(0.95f, 0.95f);
            c.EnterTree(vp);
            c.MakeCurrent();
            Assert.That(c.IsCurrent, Is.True);
            AssertCenter(c, 1010.526f, 651.579f, 0.0005f);   // the recorder rounds to 0.001
        }

        [Test]
        public void HardLimitsPushOneSideOrSplitTheDifference()
        {
            var vp = Viewport();
            var r = new Rig(new GVector2(500f, 500f));
            r.Cam.LimitLeft = 0; r.Cam.LimitTop = 0; r.Cam.LimitRight = 1000; r.Cam.LimitBottom = 2000;
            r.Cam.EnterTree(vp);
            // 1920 px of view over 1000 px of limits: centred on the limits. Vertically the top limit pushes it down.
            AssertCenter(r.Cam, 500f, 540f);
        }

        [Test]
        public void SmoothingMovesASpeedTimesDeltaFractionPerStep()
        {
            var vp = Viewport();
            var r = new Rig(GVector2.Zero);
            r.Cam.PositionSmoothingEnabled = true;
            r.Cam.PositionSmoothingSpeed = 6f;
            r.Cam.EnterTree(vp);
            AssertCenter(r.Cam, 0f, 0f);
            r.Pos = new GVector2(60f, 0f);
            r.Cam.Process();
            AssertCenter(r.Cam, 6f, 0f);        // 0.1 of the 60 px gap
            r.Cam.Process();
            AssertCenter(r.Cam, 11.4f, 0f);     // then 0.1 of the remaining 54 px
        }

        [Test]
        public void AnImmediateSetterTakesAnExtraStepButKeepsTheSmoothedPosition()
        {
            var vp = Viewport();
            var r = new Rig(GVector2.Zero);
            r.Cam.PositionSmoothingEnabled = true;
            r.Cam.PositionSmoothingSpeed = 6f;
            r.Cam.EnterTree(vp);
            r.Pos = new GVector2(60f, 0f);
            r.Cam.Offset = new GVector2(0f, -10f);   // Godot's FIXME: smoothing runs inside the update
            AssertCenter(r.Cam, 6f, -10f);
            Assert.That(r.Cam.SmoothedPosition.X, Is.EqualTo(0f), "the setter restores the smoothed position");
            r.Cam.Process();
            AssertCenter(r.Cam, 6f, -10f);
        }

        [Test]
        public void NonUniformZoomScalesEachAxisOfTheCanvasTransform()
        {
            var vp = Viewport();
            var r = new Rig(GVector2.Zero);
            r.Cam.Zoom = new GVector2(2f, 1f);
            r.Cam.EnterTree(vp);
            GVector2 origin = vp.CanvasTransform.Xform(GVector2.Zero);
            GVector2 right = vp.CanvasTransform.Xform(new GVector2(100f, 50f));
            Assert.That(origin.X, Is.EqualTo(960f).Within(Tol));
            Assert.That(origin.Y, Is.EqualTo(540f).Within(Tol));
            Assert.That(right.X, Is.EqualTo(1160f).Within(Tol), "x zoomed 2x");
            Assert.That(right.Y, Is.EqualTo(590f).Within(Tol), "y not zoomed");
        }

        [Test]
        public void CamerasHandTheViewportOverAndANonCurrentCameraDoesNotMove()
        {
            var vp = Viewport();
            var a = new Rig(new GVector2(100f, 100f));
            var b = new Rig(new GVector2(900f, 900f));
            a.Cam.EnterTree(vp);
            b.Cam.EnterTree(vp);
            Assert.That(vp.Current, Is.SameAs(a.Cam), "the first enabled camera takes an empty viewport");
            Assert.That(b.Cam.IsCurrent, Is.False);

            b.Cam.MakeCurrent();
            Assert.That(vp.Current, Is.SameAs(b.Cam));
            AssertCenter(b.Cam, 900f, 900f);

            a.Pos = new GVector2(500f, 500f);
            a.Cam.Process();
            AssertCenter(a.Cam, 100f, 100f);   // not current: no update

            b.Cam.ExitTree();
            Assert.That(vp.Current, Is.SameAs(a.Cam), "the next enabled camera takes over");
            a.Cam.ExitTree();
            Assert.That(vp.Current, Is.Null);
            Assert.That(vp.CanvasTransform.Origin, Is.EqualTo(GVector2.Zero), "no camera: identity canvas transform");
        }
    }
}
