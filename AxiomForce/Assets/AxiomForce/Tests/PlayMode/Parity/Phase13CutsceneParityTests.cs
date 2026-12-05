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
    /// <summary>Records Phase 13 <c>p13_cutscenes</c> CyberGraveIntro timeline and artwork parity.</summary>
    public sealed class Phase13CutsceneParityTests
    {
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator CutsceneFixtureRecordsEveryViewport()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var job = ParityJob.Load(Path.Combine(repo, "parity", "jobs", "p13_cutscenes.json"));
            string output = Path.Combine(repo, "parity", "runs", "p13", "unity");
            foreach (var (width, height) in new[] { (1920, 1080), (2400, 1080), (1600, 1200) })
            {
                ParityRunResult result = ParityRunner.Run(job, width, height, output);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{width}x{height}")));
                yield return null;
            }
        }
    }

    /// <summary>Unity twin of <c>parity/godot/tests/p13_cutscenes.gd</c>.</summary>
    internal sealed class Phase13CutsceneParityScene : IParityScene
    {
        private readonly List<ParityEvent> _events = new();
        private readonly CyberGraveIntro _intro;
        private readonly GodotCanvasItem _canvasItem;
        private float _seconds = 2f;

        public GameObject Root { get; }
        public Camera Camera { get; }

        public Phase13CutsceneParityScene()
        {
            Root = new GameObject("Phase13Cutscenes");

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
                CampaignArtwork.DrawEnvironment(c, "cyber_grave", _seconds, aftermath: false, drawBase: true);
                CampaignArtwork.DrawSquad(c, "res://assets/cutscenes/cyber_grave_intro/", _seconds);
                c.SetTransform(0f, 0f, 0f, 1f, 1f);
            };

            var introGo = new GameObject("CyberGraveIntro");
            introGo.transform.SetParent(Root.transform, false);
            var introNode = introGo.AddComponent<ParityNode2D>();
            introNode.TypeName = "CanvasLayer";
            introNode.ParityPath = "CyberGraveIntro";
            introNode.Extra = n =>
            {
                n.Extra["layer"] = 1;
                n.Extra["vis"] = false;
            };
            _intro = introGo.AddComponent<CyberGraveIntro>();
            _intro.EnterMissionOnFinish = false;
            _intro.EnsureBuilt();
            var internalStage = _intro.transform.Find("Stage");
            if (internalStage != null) internalStage.gameObject.SetActive(false);
            _canvasItem.QueueRedraw();
        }

        public void Tick(int tick)
        {
            if (tick == 2)
            {
                _seconds = 2f;
                _intro.Seek(2.0);
                _canvasItem.QueueRedraw();
                Mark("seek_2", $"{_intro.Elapsed.ToString("0.0", CultureInfo.InvariantCulture)}|{_intro.HasFinished.ToString().ToLowerInvariant()}");
            }
            else if (tick == 10)
            {
                _seconds = 15f;
                _intro.Seek(15.0);
                _canvasItem.QueueRedraw();
                Mark("seek_15", $"{_intro.Elapsed.ToString("0.0", CultureInfo.InvariantCulture)}|{_intro.HasFinished.ToString().ToLowerInvariant()}");
            }
            else if (tick == 14)
            {
                _intro.Finish();
                Mark("finished", $"{_intro.Elapsed.ToString("0.0", CultureInfo.InvariantCulture)}|{_intro.HasFinished.ToString().ToLowerInvariant()}");
            }
            else if (tick == 15 && _intro != null)
            {
                Object.DestroyImmediate(_intro.gameObject);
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
    }
}
