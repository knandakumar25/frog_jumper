#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 regression: a code-built mission places its player before the first physics tick, while the platforms'
    /// queued transforms have not reached the physics space. The player must still start where the mission says
    /// (level 1: x = 200, standing on the ground), not be pushed out of platforms stacked at the origin.
    /// </summary>
    public sealed class Phase15PlayerSpawnTests
    {
        [TearDown]
        public void TearDown()
        {
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        [UnityTest]
        public IEnumerator LevelOnePlayerStartsOnTheGroundAtTheMissionStartX()
        {
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            var root = new GameObject("level1");
            var mission = root.AddComponent<PalaceMission>();
            yield return null;

            Vector2 p = mission.Player.GlobalPosition;
            Assert.That(p.x, Is.EqualTo(200f).Within(1f), "the player keeps the mission's start x");
            Assert.That(p.y, Is.EqualTo(554f).Within(20f), "the player rests on the ground near the start y");
            Assert.That(mission.Player.GetComponent<GodotCharacterBody2D>().IsOnFloor(), Is.True);
            Object.DestroyImmediate(root);
        }
    }
}
