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
    /// <summary>Records Phase 9 <c>p9_player</c> movement, combat, swap, and checkpoint parity at all three viewports.</summary>
    public sealed class Phase9PlayerParityTests
    {
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator PlayerFixtureRecordsEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p9_player.json"));
            string output = Path.Combine(repo, "parity", "runs", "p9", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                ParityRunResult result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Unity twin of <c>parity/godot/tests/p9_player.gd</c>.</summary>
    internal sealed class Phase9PlayerParityScene : IParityScene, IParityPostTrace
    {
        private readonly List<ParityEvent> _events = new();
        private readonly CyberShogun _shogun;
        private readonly GodotCharacterBody2D _body;
        private readonly GodotAnimatedSprite2D _sprite;

        public GameObject Root { get; }
        public Camera Camera { get; }

        public Phase9PlayerParityScene()
        {
            GodotPhysicsWorld.Reset();
            OperativeRoster.BeginLevel(1);

            Root = new GameObject("Phase9Player");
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

            var floor = new GameObject("Floor");
            floor.transform.SetParent(Root.transform, false);
            var floorBody = floor.AddComponent<GodotStaticBody2D>();
            floorBody.Position = new Vector2(0f, 400f);
            var floorColGo = new GameObject("CollisionShape2D");
            floorColGo.transform.SetParent(floor.transform, false);
            var floorCol = floorColGo.AddComponent<GodotCollisionShape2D>();
            floorCol.Kind = GodotShapeKind.Rectangle;
            floorCol.Size = new Vector2(1600f, 40f);
            floorBody.RebuildShapes();

            var prefab = Resources.Load<GameObject>("Phase9/cyber_shogun");
            var playerGo = Object.Instantiate(prefab!, Root.transform);
            playerGo.name = "CyberShogun";
            _shogun = playerGo.GetComponent<CyberShogun>();
            _shogun.ExternalRespawn = true;
            _body = playerGo.GetComponent<GodotCharacterBody2D>();
            _body.Position = new Vector2(0f, 200f);

            var node = playerGo.AddComponent<ParityNode2D>();
            node.TypeName = "CharacterBody2D";
            node.ParityPath = "CyberShogun";
            node.Extra = s =>
            {
                s.Pos = _body.Position;
                s.Extra["vel"] = _body.Velocity;
                s.Extra["floor"] = _body.IsOnFloor();
                s.Extra["wall"] = _body.IsOnWall();
                s.Extra["hp"] = _shogun.CurrentHealth;
            };

            _sprite = playerGo.transform.Find("Sprite2D").GetComponent<GodotAnimatedSprite2D>();
            _sprite.Animation = "jumping";
            var spriteNode = _sprite.gameObject.AddComponent<ParityNode2D>();
            spriteNode.TypeName = "AnimatedSprite2D";
            spriteNode.ParityPath = "CyberShogun/Sprite2D";
            spriteNode.Extra = s =>
            {
                s.Pos = _body.Position;
                s.Scale = Vector2.one * 0.74f;
                s.Extra["anim"] = _sprite.Animation;
                s.Extra["fr"] = _sprite.Frame;
                s.Extra["playing"] = _sprite.IsPlaying;
            };

            var attackArea = playerGo.transform.Find("AttackArea").GetComponent<GodotArea2D>();
            var attackNode = attackArea.gameObject.AddComponent<ParityNode2D>();
            attackNode.TypeName = "Area2D";
            attackNode.ParityPath = "CyberShogun/AttackArea";
            attackNode.Extra = s =>
            {
                s.Pos = _body.Position + attackArea.Position * _body.Scale;
                s.Scale = _body.Scale;
            };
        }

        public void Tick(int tick)
        {
            GodotPhysicsWorld.BeginTick();
            switch (tick)
            {
                case 2:
                    Mark("spawn", string.Format(CultureInfo.InvariantCulture, "{0}|{1:0.0}|{2:0.0}",
                        _shogun.OperativeName, _shogun.CurrentHealth, _shogun.CurrentShield));
                    break;
                case 5:
                    _shogun.PerformPrimaryAttack();
                    Mark("primary", _shogun.ActiveAction);
                    break;
                case 12:
                    _shogun.TakeDamage(40f);
                    Mark("damage", string.Format(CultureInfo.InvariantCulture, "{0:0.0}|{1:0.0}",
                        _shogun.CurrentHealth, _shogun.CurrentShield));
                    break;
                case 20:
                    _shogun.ResetAtCheckpoint(new Vector2(100f, 200f));
                    Mark("reset", string.Format(CultureInfo.InvariantCulture, "{0:0.0}|{1:0.0}|{2}",
                        _body.Position.x, _body.Position.y, _shogun.ComboCount));
                    break;
            }
        }

        private void Mark(string step, object value)
        {
            var marker = new ParityEvent { Type = "query" };
            marker.Fields["screen"] = step;
            marker.Fields["value"] = value;
            _events.Add(marker);
        }

        public void Input(string action, bool pressed, float strength) { }
        public void AfterTrace(int tick)
        {
            _shogun.StepPhysics(GodotPhysicsWorld.StepSeconds);
            _sprite.Player.Process(GodotPhysicsWorld.StepSeconds);
            GodotPhysicsWorld.EndTick();
        }
        public IReadOnlyList<ParityEvent> DrainEvents()
        {
            var snapshot = _events.ToArray();
            _events.Clear();
            return snapshot;
        }
    }
}
