using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Loads the Boot scene in Play Mode and checks its camera shows exactly 1080 Godot px of height
    /// on a black background, as the parity contract requires.
    /// </summary>
    public class BootSceneTests
    {
        /// <summary>The Boot camera is orthographic, size 5.4 (10.8 units = 1080 px tall), clearing to black.</summary>
        [UnityTest]
        public IEnumerator BootCameraShows1080PixelsOnBlack()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null, "Boot scene has no MainCamera");
            Assert.That(camera.orthographic, Is.True);
            Assert.That(camera.orthographicSize, Is.EqualTo(5.4f).Within(1e-5f));
            Assert.That(camera.clearFlags, Is.EqualTo(CameraClearFlags.SolidColor));
            Assert.That(camera.backgroundColor, Is.EqualTo(Color.black));
        }
    }
}
