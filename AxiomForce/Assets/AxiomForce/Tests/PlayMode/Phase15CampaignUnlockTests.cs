#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 port of the original's <c>test_campaign_unlock_high_water</c>: runtime Level Select uses the same
    /// twelve-mission boundary as persisted progress, replaying an earlier mission never lowers it, and no
    /// thirteenth mission opens.
    /// </summary>
    public sealed class Phase15CampaignUnlockTests
    {
        /// <summary>Completing missions 9, 10 and 11 opens 10, 11 and 12; replays and the last mission leave it at 12.</summary>
        [UnityTest]
        public IEnumerator LaterMissionsUnlockWithoutReplayRegressionOrAThirteenthMission()
        {
            var root = new GameObject("Phase 15 unlock services");
            var global = root.AddComponent<Global>();
            global.Initialize();
            yield return null;
            int previous = global.UnlockedLevels;
            try
            {
                global.UnlockedLevels = 9;
                global.UnlockNextLevel(9);
                Assert.That(global.UnlockedLevels, Is.EqualTo(10));
                global.UnlockNextLevel(10);
                Assert.That(global.UnlockedLevels, Is.EqualTo(11));
                global.UnlockNextLevel(11);
                Assert.That(global.UnlockedLevels, Is.EqualTo(12));
                global.UnlockNextLevel(5);
                Assert.That(global.UnlockedLevels, Is.EqualTo(12), "replaying an earlier mission does not lower progress");
                global.UnlockNextLevel(12);
                Assert.That(global.UnlockedLevels, Is.EqualTo(12), "there is no thirteenth mission");
            }
            finally
            {
                global.UnlockedLevels = previous;
                Object.Destroy(root);
            }
        }
    }
}
