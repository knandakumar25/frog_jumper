#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 ports of Godot's <c>test_world_phase1_play.gd</c>, <c>test_kyoto_city.gd</c>, <c>test_all_cities.gd</c> and
    /// <c>test_world_exploration.gd</c>: the open-world quest slice is played through the real scene, in unsaved preview
    /// mode (no campaign selected), by sending the same action presses real input produces.
    /// </summary>
    public sealed class Phase15WorldQuestTests
    {
        private GameObject _services = null!;
        private Global _global = null!;
        private NeoKyotoWorld _world = null!;
        private GameObject _worldRoot = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
            _services = new GameObject("Phase 15 world services");
            var locale = _services.AddComponent<LocaleService>();
            var game = _services.AddComponent<GameManager>();
            var prompts = _services.AddComponent<InputPromptService>();
            _global = _services.AddComponent<Global>();
            var session = _services.AddComponent<SessionManager>();
            locale.Initialize(); game.Initialize(); _global.Initialize(); session.Initialize();
            prompts.Initialize();
            prompts.Connect(_global, session, locale);
            _global.Connect(session);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_worldRoot != null) Object.DestroyImmediate(_worldRoot);
            Object.Destroy(_services);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            yield return null;
        }

        /// <summary>Opens the world with no campaign selected, so no player save can be touched.</summary>
        private IEnumerator Open(int progress = 12)
        {
            _global.UnlockedLevels = progress;
            _worldRoot = new GameObject("NeoKyotoWorld");
            _world = _worldRoot.AddComponent<NeoKyotoWorld>();
            yield return null;
        }

        private IEnumerator Place(double x, double y)
        {
            _world.PreviewPlace(x, y);
            yield return null;
        }

        private Button? ButtonNamed(string name) =>
            _world.Conversation.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name && b.gameObject.activeInHierarchy);

        private IEnumerator ReadConversation()
        {
            for (int step = 0; step < 12; step++)
            {
                var next = ButtonNamed("ConversationContinue");
                if (next == null || !_world.ConversationOpen) yield break;
                next.onClick.Invoke();
                yield return null;
            }
        }

        private IEnumerator Interact()
        {
            _world.Press("world_interact");
            yield return null;
        }

        /// <summary>Talking to the target resident by day advances the first quest step.</summary>
        [UnityTest]
        public IEnumerator ResidentStepCompletesByDay()
        {
            yield return Open();
            yield return Place(43820, 44210);
            yield return Interact();
            Assert.That(_world.ConversationOpen, Is.True);
            yield return ReadConversation();
            Assert.That(_world.ObjectiveIndex("quest_ok_01"), Is.EqualTo(1));
        }

        /// <summary>The same objective follows the resident's schedule to the evening location.</summary>
        [UnityTest]
        public IEnumerator ResidentIsFoundAtEveningPosition()
        {
            yield return Open();
            _world.PreviewSetWorldMinutes(30);
            yield return Place(44025, 44018);
            yield return Interact();
            yield return ReadConversation();
            Assert.That(_world.ObjectiveIndex("quest_ok_01"), Is.EqualTo(1));
        }

        /// <summary>Cancelling keeps the objective, and the panel closes.</summary>
        [UnityTest]
        public IEnumerator LeavingAConversationChangesNothing()
        {
            yield return Open();
            yield return Place(43820, 44210);
            yield return Interact();
            ButtonNamed("ConversationCancel")!.onClick.Invoke();
            yield return null;
            Assert.That(_world.ConversationOpen, Is.False);
            Assert.That(_world.ObjectiveIndex("quest_ok_01"), Is.EqualTo(0));
        }

        /// <summary>With no open quest, a resident at a door still offers the building, which heals.</summary>
        [UnityTest]
        public IEnumerator ResidentAndSafehouseAreBothReachable()
        {
            yield return Open(1);
            _world.PreviewSetWorldMinutes(30);
            yield return Place(44025, 44018);
            yield return Interact();
            Assert.That(_world.ConversationOpen, Is.True);
            ButtonNamed("ConversationExtra")!.onClick.Invoke();
            yield return null;
            Assert.That(_world.ConversationOpen, Is.False);
            Assert.That(_world.InspectionState()["last_toast"].ToString(), Does.Contain("Lantern Hearth"));
        }

        /// <summary>The real choice buttons set the outcome; the quest finishes on the last step.</summary>
        [UnityTest]
        public IEnumerator BranchChoiceIsPickedByButtonAndCompletesTheQuest()
        {
            yield return Open();
            _world.PreviewCompleteQuest("quest_ok_01");
            _world.PreviewCompleteQuest("quest_ok_02");
            yield return Place(44150, 44350);
            yield return Interact();
            yield return ReadConversation();
            Assert.That(_world.ObjectiveIndex("quest_ok_03"), Is.EqualTo(1));
            yield return Interact();
            ButtonNamed("ConversationContinue")!.onClick.Invoke();
            yield return null;
            Assert.That(ButtonNamed("Choice_choice_wall_defenses"), Is.Not.Null);
            ButtonNamed("Choice_choice_artisan_guild")!.onClick.Invoke();
            yield return null;
            Assert.That(_world.ObjectiveIndex("quest_ok_03"), Is.EqualTo(2));
            yield return Interact();
            yield return ReadConversation();
            Assert.That(_world.IsQuestComplete("quest_ok_03"), Is.True);
        }

        /// <summary>Each operative attacks with its own damage value through the real action.</summary>
        [UnityTest]
        public IEnumerator AllSixOperativesCanDestroyADrone()
        {
            yield return Open();
            yield return Place(43600, 44000);
            for (int operative = 0; operative < 6; operative++)
            {
                var state = _world.InspectionState();
                Assert.That(_world.PreviewSpawnHostile((double)state["x"], (double)state["y"] + 2.0), Is.True);
                yield return null;
                for (int swing = 0; swing < 8 && (int)_world.InspectionState()["live_hostiles"] > 0; swing++)
                {
                    _world.Press("world_attack");
                    yield return new WaitForSeconds(0.5f);
                }
                Assert.That((int)_world.InspectionState()["live_hostiles"], Is.EqualTo(0), "operative " + operative);
                _world.Press("world_swap");
            }
        }

        /// <summary>Walking into the objective area starts a wave; clearing it advances the quest.</summary>
        [UnityTest]
        public IEnumerator CombatObjectiveCountsRealKills()
        {
            yield return Open();
            yield return Place(43820, 44210);
            yield return Interact();
            yield return ReadConversation();
            yield return Place(43860, 44240);
            yield return Interact();
            yield return ReadConversation();
            Assert.That(_world.ObjectiveIndex("quest_ok_01"), Is.EqualTo(2));
            yield return Place(44200, 43950);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That((int)_world.InspectionState()["live_hostiles"], Is.EqualTo(3));
            // Defeat the wave with real attacks, turning toward the nearest drone with a movement step first.
            var encounters = _worldRoot.GetComponentInChildren<WorldEncounterController>();
            for (int swing = 0; swing < 400 && encounters.LiveCount > 0; swing++)
            {
                var p = _world.PositionMetres;
                var nearest = encounters.GetComponentsInChildren<WorldHostile>().OrderBy(h =>
                    (h.XMetres - p.X) * (h.XMetres - p.X) + (h.YMetres - p.Y) * (h.YMetres - p.Y)).First();
                double dx = nearest.XMetres - p.X, dy = nearest.YMetres - p.Y;
                Vector2 dir = System.Math.Abs(dx) > System.Math.Abs(dy) ? new Vector2(dx > 0 ? 1 : -1, 0) : new Vector2(0, dy > 0 ? 1 : -1);
                _world.Player.Step(0.001, dir, false, false, false, false, false);
                _world.Press("world_attack");
                yield return new WaitForSeconds(0.1f);
            }
            Assert.That(_world.IsQuestComplete("quest_ok_01"), Is.True);
        }

        /// <summary>Lethal damage returns to safe arrival without losing quest steps.</summary>
        [UnityTest]
        public IEnumerator DefeatReturnsToSafeArrivalAndKeepsProgress()
        {
            yield return Open();
            yield return Place(43820, 44210);
            yield return Interact();
            yield return ReadConversation();
            yield return Place(44200, 43950);
            _world.Player.TakeDamage(99999f);
            yield return null;
            var state = _world.InspectionState();
            double dx = (double)state["x"] - 44200, dy = (double)state["y"] - 43950;
            Assert.That(System.Math.Sqrt(dx * dx + dy * dy), Is.GreaterThan(50.0));
            Assert.That((int)state["live_hostiles"], Is.EqualTo(0));
            Assert.That((float)state["health"], Is.GreaterThan(0f));
            Assert.That(_world.ObjectiveIndex("quest_ok_01"), Is.EqualTo(1));
        }

        /// <summary>An engaged drone sets Pursuit; leaving the area clears it.</summary>
        [UnityTest]
        public IEnumerator PursuitStartsWithAnEngagedDroneAndEndsOnEscape()
        {
            yield return Open();
            yield return Place(43600, 44000);
            var state = _world.InspectionState();
            _world.PreviewSpawnHostile((double)state["x"] + 3.0, (double)state["y"]);
            yield return null;
            yield return null;
            Assert.That(_world.InspectionState()["alert_state"].ToString(), Is.EqualTo("Pursuit"));
            yield return Place(43400, 44000);
            yield return null;
            Assert.That(_world.InspectionState()["alert_state"].ToString(), Is.EqualTo("None"));
        }

        /// <summary>The shared budget caps live drones at eight.</summary>
        [UnityTest]
        public IEnumerator NinthHostileIsRefusedByTheBudget()
        {
            yield return Open();
            for (int index = 0; index < 8; index++) Assert.That(_world.PreviewSpawnHostile(43000 + index, 43000), Is.True);
            Assert.That(_world.PreviewSpawnHostile(43010, 43000), Is.False);
        }

        /// <summary>Nine chunks stream around the player and the player faces the direction it moved.</summary>
        [UnityTest]
        public IEnumerator WorldStreamsNineChunksAndFacesTheMovementDirection()
        {
            yield return Open();
            Assert.That(_world.ResidentChunks, Is.EqualTo(9));
            foreach (var (dir, facing) in new[] { (Vector2.right, 6), (Vector2.left, 2), (new Vector2(0f, -1f), 4), (new Vector2(0f, 1f), 0) })
            {
                _world.Player.Step(0.016, dir, false, false, false, false, false);
                Assert.That(_world.Player.Facing, Is.EqualTo(facing), dir.ToString());
            }
        }

        /// <summary>The Skyport flies to Kyoto and back: the arrival point, nine chunks and the return trip.</summary>
        [UnityTest]
        public IEnumerator SkyportFliesToKyotoAndBack()
        {
            yield return Open(3);
            yield return Place(44000, 44060);
            yield return Interact();
            Assert.That(_world.ConversationOpen, Is.True);
            ButtonNamed("ConversationContinue")!.onClick.Invoke();
            yield return null;
            var choice = ButtonNamed("Choice_kyoto");
            Assert.That(choice, Is.Not.Null);
            choice!.onClick.Invoke();
            yield return null;
            var state = _world.InspectionState();
            Assert.That(state["city"], Is.EqualTo("kyoto"));
            Assert.That((double)state["x"], Is.EqualTo(20000.0).Within(1.0));
            Assert.That((double)state["y"], Is.EqualTo(20060.0).Within(1.0));
            Assert.That((int)state["resident"], Is.EqualTo(9));
            Assert.That(_world.PreviewTravel("los-angeles"), Is.True);
            yield return null;
            Assert.That(_world.InspectionState()["city"], Is.EqualTo("los-angeles"));
        }

        /// <summary>A Kyoto quest step survives a round trip between cities.</summary>
        [UnityTest]
        public IEnumerator KyotoQuestAdvancesAndProgressSurvivesARoundTrip()
        {
            yield return Open(3);
            _world.PreviewTravel("kyoto");
            yield return null;
            yield return Place(20140, 20110);
            yield return Interact();
            yield return ReadConversation();
            Assert.That(_world.ObjectiveIndex("kq_gion_01"), Is.EqualTo(1));
            _world.PreviewTravel("los-angeles");
            yield return null;
            Assert.That(_world.ObjectiveIndex("kq_gion_01"), Is.EqualTo(0));
            _world.PreviewTravel("kyoto");
            yield return null;
            Assert.That(_world.ObjectiveIndex("kq_gion_01"), Is.EqualTo(1));
        }

        /// <summary>Every city loads and streams nine chunks around its arrival point.</summary>
        [UnityTest]
        public IEnumerator EveryCityLoadsAndStreams()
        {
            yield return Open(5);
            foreach (string city in new[] { "kyoto", "mumbai", "honolulu", "dubai", "luanda", "beirut" })
            {
                Assert.That(_world.PreviewTravel(city), Is.True, city);
                yield return null;
                var state = _world.InspectionState();
                Assert.That(state["city"], Is.EqualTo(city));
                Assert.That((int)state["resident"], Is.EqualTo(9), city);
                Assert.That(_world.Player.MovementEnabled, Is.True, city);
            }
        }
    }
}
