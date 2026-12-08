#nullable enable
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the original's <c>test_deployment_cutscene</c>: the forty-second film's subtitle cues are ordered with
    /// half-open boundaries, the shots are readable at the sampled times, and skipping (once or repeatedly) leaves exactly one
    /// transition. The cue table is private to the front-end class, so it is read by reflection.
    /// </summary>
    public sealed class Phase15DeploymentTests
    {
        private static (float Start, float End, string Text)[] Cues()
        {
            var field = typeof(FrontEndDeployment).GetField("Cues", BindingFlags.NonPublic | BindingFlags.Static)!;
            return ((float, float, string)[])field.GetValue(null)!;
        }

        /// <summary>Cues are ordered, end inside forty seconds, are shown at their start and gone at their end.</summary>
        [Test]
        public void SubtitlesFitInsideTheFortySecondFilm()
        {
            float previousEnd = 0f;
            foreach (var cue in Cues())
            {
                Assert.That(cue.Start, Is.GreaterThanOrEqualTo(previousEnd));
                Assert.That(cue.End, Is.GreaterThan(cue.Start));
                Assert.That(cue.End, Is.LessThanOrEqualTo(40f));
                Assert.That(FrontEndDeployment.SubtitleAt(cue.Start), Is.Not.Empty);
                Assert.That(FrontEndDeployment.SubtitleAt(cue.End), Is.Empty);
                previousEnd = cue.End;
            }
        }

        /// <summary>Skipping, even twice in a row, performs one transition to the briefing and never crashes.</summary>
        [UnityTest]
        public IEnumerator RepeatedSkipTransitionsOnce()
        {
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            host.Deploy(new DeploymentRequest(LevelCatalog.ScenePath(1)));
            Assert.That(host.CurrentScreenId, Is.EqualTo("deployment_cutscene"));
            var skip = host.GetComponentInChildren<FrontEndScreen>().Node("UI/Skip").GetComponent<Button>();
            skip.onClick.Invoke();
            skip.onClick.Invoke();
            Assert.That(host.CurrentScreenId, Is.EqualTo("story_intro"));
            Object.Destroy(host.gameObject);
            yield return null;
        }

        /// <summary>The film seeks across every shot without error, from the opening frame to the transmission.</summary>
        [UnityTest]
        public IEnumerator SeekingAcrossTheShotsDoesNotFail()
        {
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            host.Deploy(new DeploymentRequest(LevelCatalog.ScenePath(1)));
            var film = host.GetComponentInChildren<FrontEndDeployment>();
            Assert.That(film, Is.Not.Null);
            foreach (float time in new[] { 5f, 15f, 22f, 25.4f, 27.1f, 28.7f, 35f, 39.9f })
            {
                film!.Seek(time);
                yield return null;
            }
            Object.Destroy(host.gameObject);
            yield return null;
        }
    }
}
