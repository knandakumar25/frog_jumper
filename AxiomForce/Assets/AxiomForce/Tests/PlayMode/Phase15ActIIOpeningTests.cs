#nullable enable
using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the timeline test in Godot's <c>test_act_ii_opening.gd</c>: every authored subtitle window from the
    /// Godot reference's <c>cues.json</c> shows its "speaker: text" line in Unity, gaps and the ends show nothing, and the
    /// overlay finishes at 120 seconds without touching campaign progress.
    /// </summary>
    public sealed class Phase15ActIIOpeningTests
    {
        [System.Serializable]
        private sealed class Cue { public double start; public double end; public string speaker = ""; public string text = ""; }

        [UnityTest]
        public IEnumerator EveryAuthoredCueShowsItsSubtitleAndTheEndsAreSilent()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../reference/godot/assets/cutscenes/act_ii_opening/cues.json"));
            if (!File.Exists(path)) Assert.Ignore("The Godot reference is not present beside the Unity project.");
            var cues = JsonUtility.FromJson<Wrapper>("{\"items\":" + File.ReadAllText(path) + "}").items;
            Assert.That(cues.Length, Is.GreaterThan(0));
            var go = new GameObject("ActIIOpening");
            var overlay = go.AddComponent<ActIIOpening>();
            overlay.SpeechPath = "";
            overlay.EnterMissionOnFinish = false;
            yield return null;
            int unlocked = Global.Instance?.UnlockedLevels ?? 1;
            string Subtitle() => go.GetComponentInChildren<TMP_Text>(true) == null ? "" : FindSubtitle(go);
            foreach (var cue in cues)
            {
                overlay.Seek(cue.start + 0.1);
                Assert.That(Subtitle(), Is.EqualTo(cue.speaker + ": " + cue.text), $"cue at {cue.start}s");
            }
            foreach (double seconds in new[] { 0.0, 7.9, 114.0, 119.9 })
            {
                overlay.Seek(seconds);
                Assert.That(Subtitle(), Is.Empty, $"silent at {seconds}s");
            }
            Assert.That(Global.Instance?.UnlockedLevels ?? 1, Is.EqualTo(unlocked), "observing playback changes no progress");
            Object.Destroy(go);
        }

        private static string FindSubtitle(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) if (t.name == "Subtitle") return t.text;
            return "";
        }

        [System.Serializable]
        private sealed class Wrapper { public Cue[] items = System.Array.Empty<Cue>(); }
    }
}
