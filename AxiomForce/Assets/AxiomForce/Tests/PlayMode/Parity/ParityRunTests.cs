using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Records every Phase 5 test scene that has a Unity twin and checks the recordings are complete. The recordings
    /// land in <c>parity/runs/p5/unity</c>; <c>parity/tools/Compare-ParityRuns.ps1</c> then compares them with the Godot
    /// recordings (that comparison is the parity gate; this test only checks that the Unity side produced well-formed output).
    /// </summary>
    public class ParityRunTests
    {
        /// <summary>The three window sizes of docs/PARITY_HARNESS.md.</summary>
        private static readonly (int w, int h)[] Sizes = { (1920, 1080), (2400, 1080), (1600, 1200) };

        /// <summary>The <c>axiom_force_unity</c> folder (two levels above the Assets folder).</summary>
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        /// <summary>Where the Unity recordings are written, next to the Godot ones.</summary>
        public static string OutRoot => Path.Combine(RepoRoot, "parity", "runs", "p5", "unity");

        /// <summary>Records each twin at each size and checks the files the compare tools need.</summary>
        /// <remarks>Recording every twin at three sizes takes several minutes, beyond the default 180 s test timeout.</remarks>
        [UnityTest]
        [Timeout(1200000)]
        public IEnumerator EveryTwinRecordsAWellFormedRun()
        {
            string jobDir = Path.Combine(RepoRoot, "parity", "jobs");
            var jobs = Directory.GetFiles(jobDir, "p5_*.json").Select(ParityJob.Load).Where(j => ParitySceneRegistry.Has(j.Id)).OrderBy(j => j.Id, StringComparer.Ordinal).ToList();
            Assert.That(jobs, Is.Not.Empty, "no Phase 5 job with a Unity twin");

            foreach (var job in jobs)
            {
                foreach (var (w, h) in Sizes)
                {
                    var result = ParityRunner.Run(job, w, h, OutRoot);
                    string label = $"{job.Id} {w}x{h}";
                    Assert.That(result.Errors, Is.Empty, label);
                    Assert.That(result.TraceLines, Is.EqualTo(job.FramesFor($"{w}x{h}") + 1), label + " trace lines (ticks 0 to frames)");
                    Assert.That(result.Screenshots, Is.EquivalentTo(job.ScreenshotFrames($"{w}x{h}")), label + " screenshots");
                    foreach (int f in result.Screenshots)
                        Assert.That(File.Exists(Path.Combine(result.OutDir, "frames", $"{f:D6}.png")), Is.True, label + $" frame {f}");
                    Assert.That(File.ReadAllText(Path.Combine(result.OutDir, "meta.json")), Does.Contain("\"result\": \"ok\""), label);
                    yield return null;   // let Unity finish destroying the scene before the next run
                }
            }
        }

        /// <summary>Captures all three viewport shapes using the actual Phase 7 prompt and touch prefabs.</summary>
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator Phase7UiRecordsEveryViewport()
        {
            var job = ParityJob.Load(Path.Combine(RepoRoot, "parity", "jobs", "p7_ui.json"));
            string destination = Path.Combine(RepoRoot, "parity", "runs", "p7", "unity");
            foreach (var (width, height) in Sizes)
            {
                var result = ParityRunner.Run(job, width, height, destination);
                Assert.That(result.Errors, Is.Empty, $"{width}x{height}");
                Assert.That(result.Screenshots.Count, Is.EqualTo(13));
                Assert.That(File.ReadAllText(Path.Combine(result.OutDir, "events.jsonl")), Does.Contain("suppressed"));
                yield return null;
            }
        }
    }
}
