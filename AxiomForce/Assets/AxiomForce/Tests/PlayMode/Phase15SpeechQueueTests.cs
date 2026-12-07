#nullable enable
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of Godot's <c>test_mission_speech_queue.gd</c>: first-in first-out cue ownership, duplicate
    /// suppression, pause and cancellation, bounded reading time without audio, fall recovery silencing stale cues, every
    /// later mission's first fragment enqueuing its log, and the Voice bus with its table gain.
    /// </summary>
    public sealed class Phase15SpeechQueueTests
    {
        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            GodotPhysicsWorld.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        /// <summary>Builds mission <paramref name="number"/>, finishes its arrival and clears the intro cue it queued.</summary>
        private static IEnumerator Begin(int number, Action<CodeLevel, GameObject> body)
        {
            CampaignProgress.PrepareMission(number, "Cyber Shogun");
            var root = new GameObject("level" + number);
            Type type = typeof(CodeLevel).Assembly.GetTypes().First(t => typeof(CodeLevel).IsAssignableFrom(t) && !t.IsAbstract
                && MissionNumberOf(t) == number);
            var mission = (CodeLevel)root.AddComponent(type);
            yield return null;
            var intro = root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
            mission.Speech.Cancel();
            body(mission, root);
            Object.DestroyImmediate(root);
        }

        /// <summary>The campaign number of a mission class, from the shared catalog's class-to-level table.</summary>
        private static int MissionNumberOf(Type t) => t.Name switch
        {
            "PalaceMission" => 1, "ConcreteWildfireMission" => 2, "NeonRustMission" => 3, "ShatteredAegisMission" => 4,
            "NamesWithoutNumbersMission" => 5, "CyberGraveMission" => 6, "FoundryForgeMission" => 7, "StratosDocksMission" => 8,
            "SpireOuterHullMission" => 9, "CyberNexusMission" => 10, "ApexBastionMission" => 11, "JudgmentDayMission" => 12,
            _ => -1,
        };

        /// <summary>Three testimonies keep their trigger order; a duplicate pickup or status line cannot replace them.</summary>
        [UnityTest]
        public IEnumerator FifoDuplicateAndStatusOwnership()
        {
            yield return Begin(5, (m, r) =>
            {
                foreach (string id in new[] { "m05.fragment1", "m05.fragment2", "m05.fragment3", "m05.fragment2" }) m.PlayStoryCue(id);
                Assert.That(m.Speech.PendingCount, Is.EqualTo(3));
                m.Speech.Step(0f);
                Assert.That(m.Speech.CurrentCueId, Is.EqualTo("m05.fragment1"));
                m.ShowDialogue("Ordinary status", 1f);
                Assert.That(m.Speech.CurrentCueId, Is.EqualTo("m05.fragment1"));
                // The clip ending (the player stops) hands over to the next cue in order, not to a duplicate.
                m.Speech.GetComponent<GodotAudioStreamPlayer>().Stop();
                m.Speech.Step(0f);
                Assert.That(m.Speech.CurrentCueId, Is.EqualTo("m05.fragment2"));
            });
        }

        /// <summary>Cancel silences the player and clears both the pending list and the current cue.</summary>
        [UnityTest]
        public IEnumerator CancelClearsPendingAndCurrent()
        {
            yield return Begin(5, (m, r) =>
            {
                m.PlayStoryCue("m05.fragment1");
                m.PlayStoryCue("m05.fragment2");
                m.Speech.Step(0f);
                Assert.That(m.Speech.CurrentCueId, Is.EqualTo("m05.fragment1"));
                m.Speech.Cancel();
                Assert.That(m.Speech.PendingCount, Is.EqualTo(0));
                Assert.That(m.Speech.CurrentCueId, Is.Empty);
                Assert.That(m.Speech.Busy, Is.False);
            });
        }

        /// <summary>Missing audio uses bounded reading time: the cue stays until that time passes, then the queue advances.</summary>
        [UnityTest]
        public IEnumerator MissingAudioKeepsTheSubtitleAndProgresses()
        {
            yield return Begin(5, (m, r) =>
            {
                m.Speech.AudioDirectoryOverride = "res://missing-speech";
                m.PlayStoryCue("m05.fragment1");
                m.PlayStoryCue("m05.fragment2");
                m.Speech.Step(0f);
                Assert.That(m.Speech.CurrentCueId, Is.EqualTo("m05.fragment1"));
                m.Speech.Step(0.1f);
                Assert.That(m.Speech.CurrentCueId, Is.EqualTo("m05.fragment1"), "still within reading time");
                m.Speech.Step(60f);
                m.Speech.Step(0f);
                Assert.That(m.Speech.CurrentCueId, Is.EqualTo("m05.fragment2"));
            });
        }

        /// <summary>The Mission 4 and 5 adapters use the one shared speech lane; they never create their own speech player.</summary>
        [UnityTest]
        public IEnumerator LegacyAdaptersUseOnlyTheSharedPlayer()
        {
            foreach (int number in new[] { 4, 5 })
            {
                yield return Begin(number, (m, r) =>
                {
                    string own = number == 4 ? "AegisDialogue" : "NamesDialogue";
                    var adapter = r.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == own);
                    if (adapter != null) Assert.That(adapter.Find("Speech"), Is.Null, own + " has no second speech lane");
                    var speechPlayers = r.GetComponentsInChildren<GodotAudioStreamPlayer>(true)
                        .Count(p => p.name == "Speech" || p.name == "EnglishSpeech");
                    Assert.That(speechPlayers, Is.LessThanOrEqualTo(1), "mission " + number);
                });
            }
        }

        /// <summary>The first memory fragment of every later mission enqueues that mission's stable log cue.</summary>
        [UnityTest]
        public IEnumerator LaterCollectibleTriggersSharedEnglishSpeech()
        {
            foreach (int number in Enumerable.Range(6, 7))
            {
                yield return Begin(number, (m, r) =>
                {
                    var fragment = r.GetComponentsInChildren<PalaceObjective>(true).FirstOrDefault(o => o.Kind == "Fragment");
                    Assert.That(fragment, Is.Not.Null, "mission " + number);
                    m.Player.ResetAtCheckpoint(fragment!.Position + new Vector2(0f, -40f));
                    m.CollectFragments();
                    m.Speech.Step(0f);
                    Assert.That(m.Speech.CurrentCueId, Is.EqualTo($"m{number:00}.fragment1"), "mission " + number);
                });
            }
        }

        /// <summary>Falling into a chasm silences active and queued speech before the checkpoint restore.</summary>
        [UnityTest]
        public IEnumerator FallRecoveryCancelsActiveAndPendingSpeech()
        {
            yield return Begin(5, (m, r) =>
            {
                m.PlayStoryCue("m05.fragment1");
                m.PlayStoryCue("m05.fragment2");
                m.Speech.Step(0f);
                Assert.That(m.Speech.Busy, Is.True);
                m.Player.ResetAtCheckpoint(new Vector2(m.Player.GetComponent<GodotCharacterBody2D>().Position.x, 3000f));
                m.StepPhysics(0.016f);
                Assert.That(m.Speech.Busy, Is.False);
                Assert.That(m.Player.GetComponent<GodotCharacterBody2D>().Position.y, Is.LessThan(3000f));
            });
        }

        /// <summary>A real cue plays on the Voice bus at its base level plus the table gain (0 dB would mean a table miss).</summary>
        [UnityTest]
        public IEnumerator RealCuePlaysOnTheVoiceBusWithItsTableGain()
        {
            yield return Begin(5, (m, r) =>
            {
                m.PlayStoryCue("m05.fragment1");
                m.Speech.Step(0f);
                var player = m.Speech.GetComponent<GodotAudioStreamPlayer>();
                float gain = VoiceGain.GainDb("res://assets/audio/english/m05.fragment1.mp3");
                Assert.That(Mathf.Abs(gain), Is.GreaterThan(0.01f), "a nonzero gain distinguishes a table hit from the fallback");
                Assert.That(player.Bus, Is.EqualTo(VoiceGain.Bus));
                Assert.That(player.VolumeDb, Is.EqualTo(MissionSpeechQueue.BaseVolumeDb + gain).Within(0.01f));
                m.Speech.Cancel();
            });
        }
    }
}
