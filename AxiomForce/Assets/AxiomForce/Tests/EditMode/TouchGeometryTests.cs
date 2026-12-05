using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AxiomForce.Tests
{
    /// <summary>Exercises deterministic touch placement under desktop and injected mobile display conditions.</summary>
    public sealed class TouchGeometryTests
    {
        /// <summary>The three project viewports, each exercised with every gameplay layout.</summary>
        [TestCase(1920, 1080, 1920, 1080)]
        [TestCase(2400, 1080, 2400, 1080)]
        [TestCase(1600, 1200, 1920, 1440)]
        public void ExpandedViewportRespectsTheSafeArea(int width, int height, int viewWidth, int viewHeight)
        {
            var metrics = new TouchScreenMetrics(new(width, height), new Rect(40, 24, width - 70, height - 60),
                144, ScreenOrientation.LandscapeLeft);
            Assert.That(metrics.View.x, Is.EqualTo(viewWidth).Within(.001));
            Assert.That(metrics.View.y, Is.EqualTo(viewHeight).Within(.001));
            foreach (var layout in new[] { TouchLayout.Platformer, TouchLayout.Isometric, TouchLayout.World })
            {
                var geometry = TouchGeometry.Calculate(layout, metrics, Array.Empty<string>());
                Assert.That(geometry.Safe.xMin, Is.EqualTo(40 / metrics.Scale + 16).Within(.001));
                Assert.That(geometry.Safe.yMin, Is.EqualTo(36 / metrics.Scale + 16).Within(.001));
                Assert.That(geometry.Joystick.xMin, Is.EqualTo(geometry.Safe.xMin));
                var circles = geometry.Buttons.Values.ToArray();
                Assert.That(circles, Has.Length.EqualTo(layout.Buttons.Count));
                for (int i = 0; i < circles.Length; i++)
                {
                    var button = circles[i];
                    Assert.That(geometry.Safe.Contains(button.min) && geometry.Safe.Contains(button.max), Is.True);
                    for (int j = 0; j < i; j++)
                        Assert.That(Vector2.Distance(button.center, circles[j].center), Is.GreaterThanOrEqualTo((button.width + circles[j].width) / 2));
                }
            }
        }

        /// <summary>Checks portrait scaling, bottom-left safe-area conversion, DPI floors and invalid safe-area fallback.</summary>
        [Test]
        public void HighDensityPortraitAndInvalidMeasurement()
        {
            var landscape = new TouchScreenMetrics(new(2400, 1080), new Rect(80, 32, 2270, 1000), 650, ScreenOrientation.LandscapeRight);
            var layout = TouchGeometry.Calculate(TouchLayout.Isometric, landscape, Array.Empty<string>());
            Assert.That(layout.Buttons["iso_primary_attack"].width, Is.EqualTo(183.6f).Within(.001));
            Assert.That(layout.Buttons["iso_pause"].width, Is.EqualTo(183.6f).Within(.001));
            var portrait = new TouchScreenMetrics(new(1080, 2400), new Rect(18, 40, 1044, 2300), 460, ScreenOrientation.Portrait);
            var vertical = TouchGeometry.Calculate(TouchLayout.Platformer, portrait, Array.Empty<string>());
            Assert.That(vertical.Safe.yMin, Is.EqualTo(60 / portrait.Scale + 16).Within(.001));
            Assert.That(vertical.Buttons["jump"].width, Is.EqualTo(10 * 460 / 25.4 / portrait.Scale).Within(.001));
            var invalid = TouchGeometry.Calculate(TouchLayout.World, portrait with { Dpi = 0, SafeArea = new Rect(0, 0, 10, 10) },
                new[] { "world_swap" });
            Assert.That(invalid.Safe.min, Is.EqualTo(new Vector2(16, 16)));
            Assert.That(invalid.Buttons["world_attack"].width, Is.EqualTo(132));
            Assert.That(invalid.Buttons.ContainsKey("world_swap"), Is.False);
        }
    }
}
