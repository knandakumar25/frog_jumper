#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    public sealed class Phase13CutsceneTests
    {
        [UnityTest]
        public IEnumerator ActIIOpeningSeeksSubtitlesAndFinishesOnceWithoutNavigation()
        {
            var go = new GameObject("ActIIOpening");
            var opening = go.AddComponent<ActIIOpening>();
            opening.EnterMissionOnFinish = false;
            int finishedCount = 0;
            opening.Finished += () => finishedCount++;

            yield return null;

            opening.Seek(10.0);
            Assert.That(opening.Elapsed, Is.EqualTo(10.0).Within(0.01));
            Assert.That(opening.HasFinished, Is.False);

            opening.Finish();
            opening.Finish();
            Assert.That(opening.HasFinished, Is.True);
            Assert.That(finishedCount, Is.EqualTo(1));

            yield return null;
            if (go != null) Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator CyberGraveIntroSeeksCuesAndCompletesCleanly()
        {
            var go = new GameObject("CyberGraveIntro");
            var intro = go.AddComponent<CyberGraveIntro>();
            intro.EnterMissionOnFinish = false;
            int finishedCount = 0;
            intro.Finished += () => finishedCount++;

            yield return null;

            intro.Seek(5.0);
            Assert.That(intro.Elapsed, Is.EqualTo(5.0).Within(0.01));
            Assert.That(intro.HasFinished, Is.False);

            intro.Finish();
            Assert.That(intro.HasFinished, Is.True);
            Assert.That(finishedCount, Is.EqualTo(1));

            yield return null;
            if (go != null) Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator EmbeddedOverlaysBuildAndFinishOnce()
        {
            var go = new GameObject("TokyoRemembers");
            var overlay = go.AddComponent<TokyoRemembers>();
            overlay.EnterMissionOnFinish = false;
            int finished = 0;
            overlay.Finished += () => finished++;

            yield return null;

            overlay.Seek(16.0);
            Assert.That(overlay.Elapsed, Is.EqualTo(16.0).Within(0.01));
            overlay.Finish();
            Assert.That(finished, Is.EqualTo(1));

            yield return null;
            if (go != null) Object.Destroy(go);
        }
    }
}
