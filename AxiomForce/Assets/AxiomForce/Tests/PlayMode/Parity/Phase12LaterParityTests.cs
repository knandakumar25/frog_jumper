#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AxiomForce.Parity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Records Phase 12 <c>p12_later</c> CoolantVent and concrete floor parity.</summary>
    public sealed class Phase12LaterParityTests
    {
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator LaterFixtureRecordsEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p12_later.json"));
            string output = Path.Combine(repo, "parity", "runs", "p12", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                ParityRunResult result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Unity twin of <c>parity/godot/tests/p12_later.gd</c>.</summary>
    internal sealed class Phase12LaterParityScene : IParityScene, IParityPostTrace
    {
        private readonly List<ParityEvent> _events = new();
        private readonly PalacePlatform _floor;
        private readonly CoolantVent _vent;

        public GameObject Root { get; }
        public Camera Camera { get; }

        public Phase12LaterParityScene()
        {
            GodotPhysicsWorld.Reset();
            Root = new GameObject("Phase12Later");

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

            var floorGo = new GameObject("FacilityFloor");
            floorGo.transform.SetParent(Root.transform, false);
            _floor = floorGo.AddComponent<PalacePlatform>();
            _floor.SetSpawnPosition(new Vector2(-240f, 120f));
            _floor.Configure(new Vector2(480f, 48f), PalaceSurface.Concrete, false, Color.white);

            var ventGo = new GameObject("CoolantVent");
            ventGo.transform.SetParent(Root.transform, false);
            _vent = ventGo.AddComponent<CoolantVent>();
            _vent.VentHeight = 200f;
            _vent.VentWidth = 48f;
            _vent.ActiveDuration = 2f;
            _vent.InactiveDuration = 2f;
            _vent.SetSpawnPosition(new Vector2(0f, 120f));
            var ventNode = ventGo.AddComponent<ParityNode2D>();
            ventNode.TypeName = "Area2D";
            ventNode.ParityPath = "CoolantVent";
            ventNode.Extra = s => s.Pos = _vent.Position;
        }

        public void Input(string action, bool pressed, float strength) { }

        public void Tick(int tick)
        {
            GodotPhysicsWorld.BeginTick();
            float dt = GodotPhysicsWorld.StepSeconds;

            if (tick == 2)
            {
                Mark("init", $"{B(_vent.IsVenting)}|{B(_vent.IsNeutralized)}");
            }
            else if (tick == 12)
            {
                _vent.Neutralize();
                Mark("neutralized", $"{B(_vent.IsVenting)}|{B(_vent.IsNeutralized)}");
            }

            _vent.StepPhysics(dt);
            GodotPhysicsWorld.EndTick();
        }

        public void AfterTrace(int tick) { }

        private static string B(bool v) => v ? "true" : "false";

        private void Mark(string step, object value)
        {
            var marker = new ParityEvent { Type = "query" };
            marker.Fields["screen"] = step;
            marker.Fields["value"] = value;
            _events.Add(marker);
        }

        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var copy = _events.ToArray();
            _events.Clear();
            return copy;
        }

        public void Dispose()
        {
            GodotViewport.Reset();
            GodotPhysicsWorld.Reset();
        }
    }
}
