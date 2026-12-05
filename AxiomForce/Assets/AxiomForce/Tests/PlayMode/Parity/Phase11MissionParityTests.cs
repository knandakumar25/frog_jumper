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
    /// <summary>Records Phase 11 <c>p11_missions</c> platform, mover, objective, and ability-gate parity.</summary>
    public sealed class Phase11MissionParityTests
    {
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator MissionsFixtureRecordsEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p11_missions.json"));
            string output = Path.Combine(repo, "parity", "runs", "p11", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                ParityRunResult result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Unity twin of <c>parity/godot/tests/p11_missions.gd</c>.</summary>
    internal sealed class Phase11MissionParityScene : IParityScene, IParityPostTrace
    {
        private readonly List<ParityEvent> _events = new();
        private readonly PalacePlatform _platform;
        private readonly PalaceMovingPlatform _mover;
        private readonly GodotStaticBody2D _moverBody;
        private readonly PalaceObjective _beacon;
        private readonly AbilityGate _gate;

        public GameObject Root { get; }
        public Camera Camera { get; }

        public Phase11MissionParityScene()
        {
            GodotPhysicsWorld.Reset();
            Root = new GameObject("Phase11Missions");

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

            var platGo = new GameObject("PalacePlatform");
            platGo.transform.SetParent(Root.transform, false);
            _platform = platGo.AddComponent<PalacePlatform>();
            _platform.SetSpawnPosition(new Vector2(-200f, 120f));
            _platform.Configure(new Vector2(400f, 48f), PalaceSurface.Stone, false, Color.white);

            var moverGo = new GameObject("PalaceMovingPlatform");
            moverGo.transform.SetParent(Root.transform, false);
            _mover = moverGo.AddComponent<PalaceMovingPlatform>();
            _mover.Size = new Vector2(180f, 28f);
            _mover.Travel = new Vector2(180f, 0f);
            _mover.Period = 4.0f;
            _mover.SetSpawnPosition(new Vector2(-90f, 20f));
            _moverBody = moverGo.GetComponent<GodotStaticBody2D>();

            var beaconGo = new GameObject("DemolitionBeacon");
            beaconGo.transform.SetParent(Root.transform, false);
            _beacon = beaconGo.AddComponent<PalaceObjective>();
            _beacon.Kind = "Beacon";
            _beacon.ShieldCharges = 1;
            _beacon.SetSpawnPosition(new Vector2(140f, 120f));
            var beaconNode = beaconGo.AddComponent<ParityNode2D>();
            beaconNode.TypeName = "Area2D";
            beaconNode.ParityPath = "DemolitionBeacon/@Area2D@15";
            beaconNode.Extra = s =>
            {
                s.Pos = _beacon.Position;
                s.Visible = !_beacon.Collected;
            };

            var gateGo = new GameObject("RubbleGate");
            gateGo.transform.SetParent(Root.transform, false);
            _gate = gateGo.AddComponent<AbilityGate>();
            _gate.Size = new Vector2(100f, 140f);
            _gate.SetSpawnPosition(new Vector2(-140f, 120f));
        }

        public void Input(string action, bool pressed, float strength) { }

        public void Tick(int tick)
        {
            GodotPhysicsWorld.BeginTick();
            float dt = GodotPhysicsWorld.StepSeconds;

            if (tick == 2)
            {
                Mark("init", $"{B(_beacon.Shielded)}|{B(_beacon.Collected)}|{_beacon.CurrentHealth:F1}|{B(_gate.Cleared)}");
            }
            else if (tick == 10)
            {
                bool dropped = _beacon.HitShield();
                _beacon.TakeDamage(210f);
                bool cleared = _gate.ReceiveAbility("slam", new Vector2(-140f, 80f), 1.0f);
                Mark("cleared", $"{B(dropped)}|{B(_beacon.Collected)}|{B(cleared)}|{B(_gate.Cleared)}");
            }
            else if (tick == 20)
            {
                Mark("mover", $"{_moverBody.Position.x:F1}");
            }

            _mover.StepPhysics(dt);
            _gate.StepPhysics(dt);

            GodotPhysicsWorld.EndTick();
        }

        private static string B(bool v) => v ? "true" : "false";

        private void Mark(string step, object value)
        {
            var marker = new ParityEvent { Type = "query" };
            marker.Fields["screen"] = step;
            marker.Fields["value"] = value;
            _events.Add(marker);
        }

        public void AfterTrace(int tick) { }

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
