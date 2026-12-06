#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Records Phase 14 <c>p14_world</c> top-down chunk projection and weather parity.</summary>
    public sealed class Phase14WorldParityTests
    {
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator WorldFixtureRecordsEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p14_world.json"));
            string output = Path.Combine(repo, "parity", "runs", "p14", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                ParityRunResult result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Unity twin of <c>parity/godot/tests/p14_world.gd</c>.</summary>
    internal sealed class Phase14WorldParityScene : IParityScene
    {
        private readonly List<ParityEvent> _events = new();
        private readonly GodotCanvasItem _canvasItem;
        private double _weatherMinutes;

        public GameObject Root { get; }
        public Camera Camera { get; }

        public Phase14WorldParityScene()
        {
            Root = new GameObject("Phase14World");

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(Root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
            Camera = camGo.AddComponent<Camera>();
            Camera.orthographic = true;
            var camNode = camGo.AddComponent<ParityNode2D>();
            camNode.TypeName = "Camera2D";
            camNode.ParityPath = "Camera";
            camNode.Extra = n =>
            {
                n.Extra["cam"] = true;
                n.Extra["zoom"] = Vector2.one;
                n.Extra["center"] = n.Pos;
            };

            _canvasItem = Root.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = c =>
            {
                c.SetTransform(-960f, -540f, 0f, 1f, 1f);
                c.DrawRect(0f, 0f, 1920f, 1080f, Hex("0b1523"));
                for (int y = 0; y < 6; y++)
                {
                    for (int x = 0; x < 10; x++)
                    {
                        float px = x * 128f + 320f;
                        float py = y * 83.2f + 240f;
                        CanvasColor col = (x == 4 || y == 2) ? Hex("465867") : Hex("202d3c");
                        c.DrawRect(px, py, 128f, 83.2f, col);
                        c.DrawRectOutline(px, py, 128f, 83.2f, Hex("53717b"), 1f);
                    }
                }
                CanvasColor wCol = _weatherMinutes < 24.0 ? Hex("58dfe5") : Hex("24657c");
                c.DrawRect(320f, 180f, 1280f, 24f, wCol);
                c.SetTransform(0f, 0f, 0f, 1f, 1f);
            };
            _canvasItem.QueueRedraw();
        }

        public void Tick(int tick)
        {
            if (tick == 2)
            {
                _weatherMinutes = 12.0;
                _canvasItem.QueueRedraw();
                Mark("weather_12", $"{NeoKyotoWorld.GetWeatherForTime(_weatherMinutes)}|12.0");
            }
            else if (tick == 10)
            {
                _weatherMinutes = 30.0;
                _canvasItem.QueueRedraw();
                Mark("weather_30", $"{NeoKyotoWorld.GetWeatherForTime(_weatherMinutes)}|30.0");
            }
        }

        public void Input(string action, bool pressed, float strength) { }

        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var copy = _events.ToArray();
            _events.Clear();
            return copy;
        }

        private void Mark(string step, string value)
        {
            var e = new ParityEvent { Type = "query" };
            e.Fields["screen"] = step;
            e.Fields["value"] = value;
            _events.Add(e);
        }

        private static CanvasColor Hex(string hex)
        {
            byte r = System.Convert.ToByte(hex.Substring(0, 2), 16);
            byte g = System.Convert.ToByte(hex.Substring(2, 2), 16);
            byte b = System.Convert.ToByte(hex.Substring(4, 2), 16);
            return new CanvasColor(r, g, b, 255);
        }
    }
}
