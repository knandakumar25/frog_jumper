#nullable enable
using System;
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the templated script test cutscene suites (intro and aftermath overlays). The table is generated from
    /// The original tests: overlay class, the longest natural-clock value the original test advanced, and each
    /// (seek time, speaker or text fragment) subtitle sample it asserted. Each overlay must (a) show the sampled subtitle
    /// text after <see cref="CutsceneOverlayBase.Seek"/>, and (b) finish exactly once however many times
    /// <see cref="CutsceneOverlayBase.Finish"/> is called, without entering a mission. The per-scene art, audio-stop and
    /// missing-art fallback checks of the original files are not ported here.
    /// </summary>
    public sealed class Phase15CutsceneSuiteTests
    {
        private static readonly object[][] Overlays =
        {
            new object[] { "ApexBastionAftermath", 90.0, new (double, string)[] { (0.1, "AXIOM-7"), (11.0, "TITAN"), (21.0, "OCEANUS"), (31.0, "SURYA"), (41.0, "AURA"), (51.0, "MIRAGE"), (61.0, "AXIOM-7"), (71.0, "SURYA"), (81.0, "KAITO") } },
            new object[] { "ConcreteWildfireIntro", 0.1, new (double, string)[] {  } },
            new object[] { "CyberGraveAftermath", 90.0, new (double, string)[] { (0.1, "AXIOM-7"), (9.0, "OCEANUS"), (19.0, "AURA"), (29.0, "TITAN"), (39.0, "MIRAGE"), (49.0, "SURYA"), (59.0, "SURYA"), (69.0, "KAITO"), (79.0, "KAITO") } },
            new object[] { "CyberGraveIntro", 120.0, new (double, string)[] { (2.0, "AXIOM-7"), (16.0, "KAITO"), (29.0, "AURA"), (42.0, "OCEANUS"), (55.0, "TITAN"), (70.0, "MIRAGE"), (84.0, "SURYA"), (95.0, "OCEANUS"), (104.0, "KAITO") } },
            new object[] { "CyberNexusAftermath", 90.0, new (double, string)[] { (0.1, "AXIOM-7"), (11.0, "MIRAGE"), (21.0, "TITAN"), (31.0, "OCEANUS"), (41.0, "SURYA"), (51.0, "AURA"), (61.0, "MIRAGE"), (71.0, "AXIOM-7"), (81.0, "KAITO") } },
            new object[] { "FoundryForgeAftermath", 90.0, new (double, string)[] { (0.1, "AXIOM-7"), (9.0, "TITAN"), (19.0, "OCEANUS"), (29.0, "AURA"), (39.0, "MIRAGE"), (49.0, "SURYA"), (59.0, "KAITO"), (69.0, "KAITO"), (79.0, "KAITO") } },
            new object[] { "FoundryForgeIntro", 90.0, new (double, string)[] { (0.1, "AXIOM-7"), (9.0, "KAITO"), (19.0, "TITAN"), (29.0, "OCEANUS"), (39.0, "AURA"), (49.0, "MIRAGE"), (59.0, "SURYA"), (69.0, "TITAN"), (79.0, "KAITO") } },
            new object[] { "JudgmentDayAftermath", 90.0, new (double, string)[] { (0.1, "AXIOM-7"), (11.0, "MIRAGE"), (21.0, "TITAN"), (31.0, "OCEANUS"), (41.0, "SURYA"), (51.0, "AURA"), (61.0, "AXIOM-7"), (71.0, "KAITO"), (81.0, "KAITO") } },
            new object[] { "NamesWithoutNumbersAftermath", 90.0, new (double, string)[] { (0.1, "CIVILIAN AMARA"), (13.0, "CIVILIANS"), (23.0, "MIRAGE"), (32.0, "AURA"), (41.0, "OCEANUS"), (50.0, "TITAN"), (59.0, "SURYA"), (69.0, "KAITO") } },
            new object[] { "NeonRustAftermath", 10.0, new (double, string)[] {  } },
            new object[] { "NeonRustIntro", 10.8, new (double, string)[] {  } },
            new object[] { "ShatteredAegisIntro", 10.8, new (double, string)[] {  } },
            new object[] { "SpireOuterHullAftermath", 90.0, new (double, string)[] { (0.1, "AXIOM-7"), (11.0, "TITAN"), (21.0, "OCEANUS"), (31.0, "SURYA"), (41.0, "AURA"), (51.0, "MIRAGE"), (61.0, "AXIOM-7"), (71.0, "MIRAGE"), (81.0, "KAITO") } },
            new object[] { "StratosDocksAftermath", 90.0, new (double, string)[] { (0.1, "AXIOM-7"), (11.0, "MIRAGE"), (21.0, "TITAN"), (31.0, "OCEANUS"), (41.0, "AURA"), (51.0, "SURYA"), (61.0, "AXIOM-7"), (71.0, "MIRAGE"), (81.0, "KAITO") } },
            new object[] { "TokyoRemembers", 0.1, new (double, string)[] {  } },
            new object[] { "WildfireAftermath", 0.1, new (double, string)[] {  } },
        };

        private static CutsceneOverlayBase Build(string className, out GameObject go)
        {
            Type? type = typeof(CutsceneOverlayBase).Assembly.GetType("AxiomForce." + className);
            Assert.That(type, Is.Not.Null, className + " exists in the Unity project");
            go = new GameObject(className);
            var overlay = (CutsceneOverlayBase)go.AddComponent(type!);
            overlay.SpeechPath = "";
            overlay.EnterMissionOnFinish = false;
            return overlay;
        }

        private static string Subtitle(GameObject go)
        {
            foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true))
                if (t.name == "Subtitle") return t.text;
            return "";
        }

        [UnityTest]
        public IEnumerator EveryOverlayFinishesExactlyOnceWithoutEnteringAMission()
        {
            foreach (object[] row in Overlays)
            {
                var overlay = Build((string)row[0], out GameObject go);
                int finished = 0;
                overlay.Finished += () => finished++;
                yield return null;
                overlay.Finish();
                overlay.Finish();
                Assert.That(overlay.HasFinished, Is.True, row[0].ToString());
                yield return null;
                Assert.That(finished, Is.EqualTo(1), row[0] + " emits Finished once");
                if (go != null) Object.Destroy(go);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator EveryOverlayShowsItsAuthoredSubtitlesWithoutSpeech()
        {
            foreach (object[] row in Overlays)
            {
                var samples = ((double, string)[])row[2];
                if (samples.Length == 0) continue;
                var overlay = Build((string)row[0], out GameObject go);
                yield return null;
                foreach (var (time, text) in samples)
                {
                    overlay.Seek(time);
                    Assert.That(Subtitle(go), Does.Contain(text), $"{row[0]} at {time}s");
                }
                Assert.That(overlay.HasFinished, Is.False, row[0] + " does not finish by seeking");
                if (go != null) Object.Destroy(go);
                yield return null;
            }
        }

        /// <summary>
        /// The original's "skip and natural finish stop owned audio": once an overlay finishes, its Atmosphere and Speech players
        /// are not playing, and a destroyed overlay never raises Finished a second time.
        /// </summary>
        [UnityTest]
        public IEnumerator FinishingStopsTheOwnedAudio()
        {
            foreach (object[] row in Overlays)
            {
                var overlay = Build((string)row[0], out GameObject go);
                yield return null;
                // An overlay whose art is missing finishes and removes itself during the first frame; nothing is left to check.
                if (go == null) continue;
                // Collected first: an overlay with nothing to enter removes its own object when it finishes.
                var players = go.GetComponentsInChildren<AxAudioStreamPlayer>(true);
                overlay.Finish();
                foreach (var player in players)
                    if (player != null) Assert.That(player.Playing, Is.False, $"{row[0]} {player.name} stopped after Finish");
                int finished = 0;
                overlay.Finished += () => finished++;
                if (go != null) Object.Destroy(go);
                yield return null;
                Assert.That(finished, Is.EqualTo(0), row[0] + " does not finish again when removed");
            }
        }

        /// <summary>
        /// The original's "independent removal stops audio and completes once": tearing an overlay down while it is still
        /// running leaves no live objects and raises Finished at most once.
        /// </summary>
        [UnityTest]
        public IEnumerator RemovingARunningOverlayCompletesAtMostOnce()
        {
            foreach (object[] row in Overlays)
            {
                var overlay = Build((string)row[0], out GameObject go);
                int finished = 0;
                overlay.Finished += () => finished++;
                yield return null;
                if (go == null) continue;   // finished and removed itself already (missing art)
                overlay.Seek(1.0);
                Object.Destroy(go);
                yield return null;
                yield return null;
                Assert.That(go == null, Is.True, row[0] + " is removed");
                Assert.That(finished, Is.LessThanOrEqualTo(1), row[0] + " completes at most once");
            }
        }

        /// <summary>
        /// The original's "missing art uses a safe fallback": with no usable artwork directory the overlay delivers completion
        /// exactly once within a few frames instead of playing an unusable stage.
        /// </summary>
        [UnityTest]
        public IEnumerator MissingArtFinishesOnceWithinAFewFrames()
        {
            var failures = new System.Collections.Generic.List<string>();
            foreach (object[] row in Overlays)
            {
                Type? type = typeof(CutsceneOverlayBase).Assembly.GetType("AxiomForce." + row[0]);
                var go = new GameObject((string)row[0]);
                var overlay = (CutsceneOverlayBase)go.AddComponent(type!);
                overlay.SpeechPath = "";
                overlay.ArtPath = "app://missing-art-dir/";
                overlay.EnterMissionOnFinish = false;
                int finished = 0;
                overlay.Finished += () => finished++;
                for (int i = 0; i < 6; i++) yield return null;
                if (finished != 1) failures.Add(row[0] + " finished " + finished + " times, HasFinished=" + overlay.HasFinished + ", art=" + overlay.ArtPath + ", stageArt=" + (overlay.GetComponentInChildren<CutsceneStageBase>(true)?.ArtPath ?? "none"));
                if (go != null) Object.Destroy(go);
                yield return null;
            }
            Assert.That(failures, Is.Empty, string.Join("; ", failures));
        }
    }
}
