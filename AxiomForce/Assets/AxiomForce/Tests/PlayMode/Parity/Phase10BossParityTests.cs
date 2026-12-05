#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AxiomForce.Parity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Records Phase 10 <c>p10_bosses</c> enemy, boss Overdrive, and hazard parity at all three viewports.</summary>
    public sealed class Phase10BossParityTests
    {
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator BossesFixtureRecordsEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p10_bosses.json"));
            string output = Path.Combine(repo, "parity", "runs", "p10", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                ParityRunResult result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Unity twin of <c>parity/godot/tests/p10_bosses.gd</c>.</summary>
    internal sealed class Phase10BossParityScene : IParityScene, IParityPostTrace
    {
        private readonly List<ParityEvent> _events = new();
        private readonly CyberDrone2D _drone;
        private readonly GodotCharacterBody2D _droneBody;
        private readonly CyberBossMech2D _boss;
        private readonly GodotCharacterBody2D _bossBody;
        private readonly CyberHazardFloor2D _floor;
        private readonly CyberLaserGrid2D _laser;

        public GameObject Root { get; }
        public Camera Camera { get; }

        public Phase10BossParityScene()
        {
            GodotPhysicsWorld.Reset();
            Root = new GameObject("Phase10Bosses");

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

            var droneGo = Object.Instantiate(Resources.Load<GameObject>("Phase10/cyber_drone_2d")!, Root.transform);
            droneGo.name = "CyberDrone2D";
            _drone = droneGo.GetComponent<CyberDrone2D>();
            _droneBody = droneGo.GetComponent<GodotCharacterBody2D>();
            _drone.SetSpawnPosition(new Vector2(-240f, 0f));
            var droneNode = droneGo.AddComponent<ParityNode2D>();
            droneNode.TypeName = "CharacterBody2D";
            droneNode.ParityPath = "CyberDrone2D";
            droneNode.Extra = s =>
            {
                s.Pos = _droneBody.Position;
                s.Extra["vel"] = _droneBody.Velocity;
                s.Extra["floor"] = _droneBody.IsOnFloor();
                s.Extra["wall"] = _droneBody.IsOnWall();
                s.Extra["hp"] = _drone.CurrentHealth;
            };
            var droneSprite = droneGo.transform.Find("Sprite2D").GetComponent<GodotAnimatedSprite2D>();
            var droneSpriteNode = droneSprite.gameObject.AddComponent<ParityNode2D>();
            droneSpriteNode.TypeName = "AnimatedSprite2D";
            droneSpriteNode.ParityPath = "CyberDrone2D/Sprite2D";
            droneSpriteNode.Extra = s =>
            {
                s.Pos = _droneBody.Position;
                s.Scale = Vector2.one * 0.3f;
                s.Extra["anim"] = droneSprite.Animation;
                s.Extra["fr"] = droneSprite.Frame;
                s.Extra["playing"] = droneSprite.IsPlaying;
            };

            var bossGo = Object.Instantiate(Resources.Load<GameObject>("Phase10/cyber_boss_mech_2d")!, Root.transform);
            bossGo.name = "CyberBossMech2D";
            _boss = bossGo.GetComponent<CyberBossMech2D>();
            _bossBody = bossGo.GetComponent<GodotCharacterBody2D>();
            _boss.SetSpawnPosition(new Vector2(200f, -40f));
            var bossNode = bossGo.AddComponent<ParityNode2D>();
            bossNode.TypeName = "CharacterBody2D";
            bossNode.ParityPath = "CyberBossMech2D";
            bossNode.Extra = s =>
            {
                s.Pos = _bossBody.Position;
                s.Extra["vel"] = _bossBody.Velocity;
                s.Extra["floor"] = _bossBody.IsOnFloor();
                s.Extra["wall"] = _bossBody.IsOnWall();
                s.Extra["hp"] = _boss.CurrentHealth;
            };
            var bossSprite = bossGo.transform.Find("Sprite2D").GetComponent<GodotAnimatedSprite2D>();
            var bossSpriteNode = bossSprite.gameObject.AddComponent<ParityNode2D>();
            bossSpriteNode.TypeName = "AnimatedSprite2D";
            bossSpriteNode.ParityPath = "CyberBossMech2D/Sprite2D";
            bossSpriteNode.Extra = s =>
            {
                s.Pos = _bossBody.Position;
                s.Scale = Vector2.one * 0.65f;
                s.Extra["anim"] = bossSprite.Animation;
                s.Extra["fr"] = bossSprite.Frame;
                s.Extra["playing"] = bossSprite.IsPlaying;
            };

            var floorGo = Object.Instantiate(Resources.Load<GameObject>("Phase10/cyber_hazard_floor_2d")!, Root.transform);
            floorGo.name = "CyberHazardFloor2D";
            floorGo.transform.localPosition = GodotSpace.ToUnity(new Vector2(-100f, 180f));
            _floor = floorGo.GetComponent<CyberHazardFloor2D>();
            var floorArea = floorGo.transform.Find("HazardArea").gameObject.AddComponent<ParityNode2D>();
            floorArea.TypeName = "Area2D";
            floorArea.ParityPath = "CyberHazardFloor2D/HazardArea";
            floorArea.Extra = s => s.Pos = new Vector2(-100f, 180f);

            var laserGo = Object.Instantiate(Resources.Load<GameObject>("Phase10/cyber_laser_grid_2d")!, Root.transform);
            laserGo.name = "CyberLaserGrid2D";
            laserGo.transform.localPosition = GodotSpace.ToUnity(new Vector2(0f, -160f));
            _laser = laserGo.GetComponent<CyberLaserGrid2D>();
            var laserArea = laserGo.transform.Find("HazardArea").gameObject.AddComponent<ParityNode2D>();
            laserArea.TypeName = "Area2D";
            laserArea.ParityPath = "CyberLaserGrid2D/HazardArea";
            laserArea.Extra = s => s.Pos = new Vector2(0f, -160f);
        }

        public void Tick(int tick)
        {
            GodotPhysicsWorld.BeginTick();
            switch (tick)
            {
                case 2:
                    Mark("init", string.Format(CultureInfo.InvariantCulture, "{0}|{1:0.0}|{2:0.0}|{3}|{4}",
                        _boss.CurrentPhase, _boss.CurrentHealth, _drone.CurrentHealth,
                        _floor.IsSurging ? "true" : "false", _laser.IsLaserActive ? "true" : "false"));
                    break;
                case 10:
                    _boss.TakeDamage(150f);
                    _drone.TakeDamage(20f);
                    Mark("overdrive", string.Format(CultureInfo.InvariantCulture, "{0}|{1:0.0}|{2:0.0}",
                        _boss.CurrentPhase, _boss.CurrentHealth, _drone.CurrentHealth));
                    break;
                case 20:
                    Mark("patrol", string.Format(CultureInfo.InvariantCulture, "{0:0.0}|{1:0.0}",
                        _bossBody.Position.x, _droneBody.Position.x));
                    break;
            }
            float dt = GodotPhysicsWorld.StepSeconds;
            _drone.StepPhysics(dt);
            _boss.StepPhysics(dt);
            _floor.Step(dt);
            _laser.Step(dt);
            GodotPhysicsWorld.EndTick();
        }

        private void Mark(string step, object value)
        {
            var marker = new ParityEvent { Type = "query" };
            marker.Fields["screen"] = step;
            marker.Fields["value"] = value;
            _events.Add(marker);
        }

        public void Input(string action, bool pressed, float strength) { }
        public void AfterTrace(int tick) { }

        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var snapshot = _events.ToArray();
            _events.Clear();
            return snapshot;
        }
    }
}
