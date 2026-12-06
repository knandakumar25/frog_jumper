#nullable enable
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Phase 15 regression: the real level scene holds only the mission object, so a mission must bring its own world
    /// camera (<see cref="GameplayCamera"/>), link it to <see cref="GodotViewport"/>, render to the glow texture, and follow
    /// the player. Before this existed, a loaded level had no camera and drew nothing.
    /// </summary>
    public sealed class Phase15GameplayCameraTests
    {
        [TearDown]
        public void TearDown()
        {
            GodotPhysicsWorld.Reset();
            GodotViewport.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        [UnityTest]
        public IEnumerator LoadedLevelHasAFollowingGlowCamera()
        {
            GodotViewport.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            yield return SceneManager.LoadSceneAsync("Assets/AxiomForce/Scenes/Gameplay/level1.unity", LoadSceneMode.Single);
            for (int i = 0; i < 30; i++) yield return null;

            Assert.That(Camera.allCamerasCount, Is.EqualTo(1), "the mission adds exactly one world camera");
            Camera cam = Camera.allCameras[0];
            Assert.That(GodotViewport.UnityCamera, Is.SameAs(cam), "the viewport drives that camera");
            Assert.That(cam.targetTexture, Is.Not.Null, "the world is rendered to the glow texture");
            Assert.That(cam.GetComponent<FrontEndGlow>(), Is.Not.Null);

            var mission = Object.FindFirstObjectByType<PalaceMission>();
            Assert.That(mission, Is.Not.Null);
            // Camera x (Unity units, 100 px each) stays within one screen of the player: it follows rather than sitting at 0.
            float playerUnitsX = mission!.Player.GlobalPosition.x / 100f;
            Assert.That(Mathf.Abs(cam.transform.position.x - playerUnitsX), Is.LessThan(12f));
            Assert.That(cam.transform.position.x, Is.GreaterThan(1f), "the camera has moved off the origin to the player");
        }

        [UnityTest]
        public IEnumerator ALinkedTestCameraIsNotReplaced()
        {
            GodotViewport.Reset();
            var camGo = new GameObject("TestCamera");
            var cam = camGo.AddComponent<Camera>();
            GodotViewport.UnityCamera = cam;
            var root = new GameObject("level1");
            root.AddComponent<PalaceMission>();
            yield return null;

            Assert.That(GodotViewport.UnityCamera, Is.SameAs(cam));
            Assert.That(root.GetComponentInChildren<GameplayCamera>(), Is.Null);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(camGo);
        }
    }
}
