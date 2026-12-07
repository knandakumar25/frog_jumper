#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Real play: no test calls a step method. A running mission must move the player when the move key is held, which
    /// proves that something other than tests drives the actors' physics.
    /// </summary>
    public sealed class Phase15LiveSimulationTests
    {
        private GameObject _services = null!;
        private Keyboard _keyboard = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;
            GodotPhysicsWorld.Reset();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _services = new GameObject("Phase 15 live services");
            var locale = _services.AddComponent<LocaleService>();
            var game = _services.AddComponent<GameManager>();
            var prompts = _services.AddComponent<InputPromptService>();
            var global = _services.AddComponent<Global>();
            var session = _services.AddComponent<SessionManager>();
            locale.Initialize();
            game.Initialize();
            global.Initialize();
            session.Initialize();
            prompts.Initialize();
            prompts.Connect(global, session, locale);
            global.Connect(session);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_services);
            yield return null;
            if (_keyboard.added) InputSystem.RemoveDevice(_keyboard);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        /// <summary>Holding D for one second moves the operative to the right in Mission 1.</summary>
        [UnityTest]
        public IEnumerator HoldingRightMovesTheOperative()
        {
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            var root = new GameObject("level1");
            var mission = root.AddComponent<PalaceMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            for (int i = 0; i < 30; i++) yield return new WaitForFixedUpdate();
            var body = mission.Player.GetComponent<GodotCharacterBody2D>();
            float before = body.Position.x;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.D));
            for (int i = 0; i < 60; i++) yield return new WaitForFixedUpdate();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            float after = body.Position.x;
            Object.DestroyImmediate(root);
            Assert.That(after, Is.GreaterThan(before + 100f), $"x went from {before} to {after}");
        }

        /// <summary>A hazard floor damages an operative standing on it, with no test stepping the physics world.</summary>
        [UnityTest]
        public IEnumerator AHazardFloorHurtsDuringPlay()
        {
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            var root = new GameObject("level1");
            var mission = root.AddComponent<PalaceMission>();
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            for (int i = 0; i < 30; i++) yield return new WaitForFixedUpdate();
            var hazardObject = new GameObject("LiveHazard");
            hazardObject.transform.SetParent(root.transform, false);
            var body = mission.Player.GetComponent<GodotCharacterBody2D>();
            // The floor spans 200 px to the right of its origin and the operative's feet are 46 px below the body.
            hazardObject.transform.position = AxiomForce.Parity.GodotSpace.ToUnity(body.Position + new Vector2(-100f, 40f));
            hazardObject.AddComponent<CyberHazardFloor2D>().AlwaysActive = true;
            float before = mission.Player.CurrentHealth + mission.Player.CurrentShield;
            for (int i = 0; i < 90; i++) yield return new WaitForFixedUpdate();
            float after = mission.Player.CurrentHealth + mission.Player.CurrentShield;
            Object.DestroyImmediate(root);
            Assert.That(after, Is.LessThan(before));
        }

        /// <summary>Two seconds after arrival, an untouched operative stands unhurt near the start of every mission.</summary>
        [UnityTest]
        public IEnumerator EveryMissionStartIsSafeAndSolid()
        {
            var types = new[]
            {
                typeof(PalaceMission), typeof(ConcreteWildfireMission), typeof(NeonRustMission), typeof(ShatteredAegisMission),
                typeof(NamesWithoutNumbersMission), typeof(CyberGraveMission), typeof(FoundryForgeMission), typeof(StratosDocksMission),
                typeof(SpireOuterHullMission), typeof(CyberNexusMission), typeof(ApexBastionMission), typeof(JudgmentDayMission)
            };
            var problems = new System.Collections.Generic.List<string>();
            for (int number = 1; number <= types.Length; number++)
            {
                GodotPhysicsWorld.Reset();
                CampaignProgress.PrepareMission(number, "Cyber Shogun");
                var root = new GameObject("level" + number);
                var mission = (CodeLevel)root.AddComponent(types[number - 1]);
                yield return null;
                var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
                if (mission.ArrivalActive && intro != null) intro.Finish();
                var body = mission.Player.GetComponent<GodotCharacterBody2D>();
                Vector2 start = body.Position;
                float health = mission.Player.CurrentHealth, shield = mission.Player.CurrentShield;
                for (int i = 0; i < 120; i++) yield return new WaitForFixedUpdate();
                Vector2 end = body.Position;
                if (Vector2.Distance(start, end) > 120f || !body.IsOnFloor() ||
                    mission.Player.CurrentHealth < health || mission.Player.CurrentShield < shield)
                    problems.Add($"m{number}: {start} -> {end} floor={body.IsOnFloor()} hp={mission.Player.CurrentHealth}/{health} shield={mission.Player.CurrentShield}/{shield}");
                Object.DestroyImmediate(root);
                yield return null;
            }
            Assert.That(problems, Is.Empty, string.Join("; ", problems));
        }

        /// <summary>A timed laser switches off and back on by itself, and takes a length set after creation.</summary>
        [UnityTest]
        public IEnumerator ATimedLaserCyclesDuringPlay()
        {
            var go = new GameObject("LiveLaser");
            var laser = go.AddComponent<CyberLaserGrid2D>();
            laser.ActiveDuration = 0.2f;
            laser.InactiveDuration = 0.2f;
            laser.BeamLength = 900f;
            bool wentOff = false, cameBack = false;
            for (float t = 0f; t < 2f && !cameBack; t += Time.deltaTime)
            {
                yield return null;
                if (!laser.IsLaserActive) wentOff = true;
                else if (wentOff) cameBack = true;
            }
            var beam = go.GetComponentInChildren<GodotCollisionShape2D>(true);
            float length = beam.B.magnitude;
            Object.DestroyImmediate(go);
            Assert.That(wentOff, Is.True, "never switched off");
            Assert.That(cameBack, Is.True, "never switched back on");
            Assert.That(length, Is.EqualTo(900f).Within(0.5f));
        }

        /// <summary>Holding D walks the operative across the open world with nothing stepped by the test.</summary>
        [UnityTest]
        public IEnumerator HoldingRightWalksTheOpenWorld()
        {
            var go = new GameObject("NeoKyotoWorld");
            var world = go.AddComponent<NeoKyotoWorld>();
            for (int i = 0; i < 10; i++) yield return null;
            var before = world.PositionMetres;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.D));
            for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            var after = world.PositionMetres;
            Object.DestroyImmediate(go);
            double dx = after.X - before.X, dy = after.Y - before.Y;
            Assert.That(dx * dx + dy * dy, Is.GreaterThan(1.0), $"moved {dx}, {dy} metres");
        }
    }
}
