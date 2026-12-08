#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the touch checks in the original's <c>test_touch_controls</c> that <see cref="Phase7InputTests"/> does
    /// not already cover: the platformer stick never presses jump, the squad button hides and shows, the joystick presses
    /// and releases its direction with strength, and every button of every layout stays inside the screen without
    /// overlapping another. (Two fingers, pause, focus loss, layout change and teardown release are in Phase7InputTests.)
    /// </summary>
    public sealed class Phase15TouchControlsTests
    {
        private GameObject _root = null!;
        private InputPromptService _prompts = null!;
        private static readonly TouchScreenMetrics Metrics =
            new(new(1920, 1080), new Rect(0, 0, 1920, 1080), 0, ScreenOrientation.LandscapeLeft);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _root = new GameObject("Phase 15 touch services");
            var locale = _root.AddComponent<LocaleService>();
            var game = _root.AddComponent<GameManager>();
            _prompts = _root.AddComponent<InputPromptService>();
            var global = _root.AddComponent<Global>();
            var session = _root.AddComponent<SessionManager>();
            locale.Initialize();
            game.Initialize();
            global.Initialize();
            session.Initialize();
            _prompts.Initialize();
            _prompts.Connect(global, session, locale);
            global.Connect(session);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        private TouchControls Controls(TouchLayout layout)
        {
            var touch = TouchControls.Create(layout, _root.transform);
            touch.SetMetrics(Metrics);
            touch.SetWanted(true);
            return touch;
        }

        [UnityTest]
        public IEnumerator JoystickSetsDirectionStrengthAndReleaseClearsIt()
        {
            var touch = Controls(TouchLayout.World);
            var actions = _prompts.Actions;
            Vector2 centre = touch.Geometry.Joystick.center;
            touch.TouchBegan(1, centre);
            touch.TouchMoved(1, centre + new Vector2(-.8f, 0f) * touch.Geometry.Radius);
            Assert.That(actions.Strength("world_left"), Is.EqualTo(.8f).Within(.01f));
            Assert.That(actions.Strength("world_right"), Is.Zero);
            touch.TouchEnded(1);
            Assert.That(actions.Strength("world_left"), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlatformerStickUpNeverJumps()
        {
            var touch = Controls(TouchLayout.Platformer);
            Vector2 centre = touch.Geometry.Joystick.center;
            touch.TouchBegan(1, centre);
            touch.TouchMoved(1, centre + new Vector2(0f, 1f) * touch.Geometry.Radius);
            touch.TouchMoved(1, centre + new Vector2(0f, -1f) * touch.Geometry.Radius);
            Assert.That(_prompts.Actions.IsHeld("jump"), Is.False);
            touch.TouchEnded(1);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HidingAHeldButtonsLayoutReleasesItsActions()
        {
            var touch = Controls(TouchLayout.Isometric);
            var actions = _prompts.Actions;
            touch.TouchBegan(1, touch.Geometry.Buttons["iso_dash"].center);
            Assert.That(actions.IsHeld("iso_dash"), Is.True);
            touch.SetSuppressed(true);
            Assert.That(touch.Shown, Is.False);
            Assert.That(actions.IsHeld("iso_dash"), Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SquadButtonHidesAndShows()
        {
            var touch = Controls(TouchLayout.Platformer);
            Assert.That(touch.Geometry.Buttons.ContainsKey("squad_next"), Is.True);
            touch.SetButtonVisible("squad_next", false);
            Assert.That(touch.Geometry.Buttons.ContainsKey("squad_next"), Is.False);
            touch.SetButtonVisible("squad_next", true);
            Assert.That(touch.Geometry.Buttons.ContainsKey("squad_next"), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ButtonsStayInsideTheViewportWithoutOverlapping()
        {
            foreach (TouchLayout layout in new[] { TouchLayout.Platformer, TouchLayout.Isometric, TouchLayout.World })
            {
                var touch = Controls(layout);
                var rects = new System.Collections.Generic.List<(string, Rect)>();
                foreach (var (action, rect) in touch.Geometry.Buttons) rects.Add((action, rect));
                foreach (var (action, rect) in rects)
                {
                    Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(0f), action);
                    Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(0f), action);
                    Assert.That(rect.xMax, Is.LessThanOrEqualTo(1920f), action);
                    Assert.That(rect.yMax, Is.LessThanOrEqualTo(1080f), action);
                }
                for (int i = 0; i < rects.Count; i++)
                    for (int j = i + 1; j < rects.Count; j++)
                    {
                        // Buttons and their hit areas are circles: centres must be at least the two radii apart (as in the original).
                        float apart = Vector2.Distance(rects[i].Item2.center, rects[j].Item2.center);
                        Assert.That(apart, Is.GreaterThanOrEqualTo((rects[i].Item2.width + rects[j].Item2.width) * .5f), $"{rects[i].Item1} overlaps {rects[j].Item1}");
                    }
                Object.Destroy(touch.gameObject);
                yield return null;
            }
        }
    }
}
