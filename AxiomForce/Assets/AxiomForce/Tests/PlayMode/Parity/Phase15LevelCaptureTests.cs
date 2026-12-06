#nullable enable
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// Phase 15 whole-scene capture for the Godot <c>level1_arrival</c> job. Unlike the Phase 5 to 14 twins, this
    /// builds the real production mission (<see cref="PalaceMission"/>), lets it run on the "rest" timeline (no
    /// input), and saves a screenshot at the ticks the Godot job records (every 60th of 600) into
    /// <c>parity/runs/p15/level1/unity/frames</c>. It compares pictures only; per-node traces are not recorded. Overlay canvases (backdrop layer, HUD, dialogue) are not captured; the overlay path is experimental and off.
    /// </summary>
    public sealed class Phase15LevelCaptureTests
    {
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Level1ArrivalRecordsFramesEverySixtyTicks()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            yield return null;

            const int width = 1920, height = 1080;
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string frames = Path.Combine(repo, "parity", "runs", "p15", "level1", "unity", "frames");
            if (Directory.Exists(frames)) Directory.Delete(frames, true);
            Directory.CreateDirectory(frames);

            GodotViewport.Reset();
            GodotViewport.PixelSize = new Vector2Int(width, height);
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            Time.timeScale = 1f;
            // The mission's Camera2D rig drives whatever Unity camera the viewport is linked to; give it one.
            var camGo = new GameObject("CaptureCamera");
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var captureCamera = camGo.AddComponent<Camera>();
            captureCamera.orthographic = true;
            captureCamera.clearFlags = CameraClearFlags.SolidColor;
            captureCamera.backgroundColor = Color.black;
            captureCamera.allowHDR = false;
            camGo.AddComponent<FrontEndGlow>();   // the same glow the gameplay camera applies (Godot cyber_glow.tres)
            GodotViewport.UnityCamera = captureCamera;
            var root = new GameObject("level1");
            root.AddComponent<PalaceMission>();
            yield return null; // the mission builds its world in Start, on the next frame

            // Overlay canvases (backdrop layer, HUD, dialogue) cannot draw into a render texture. Move each onto layer 31
            // and render that layer with a second, fixed camera after the world camera.
            // Off by default: with it on, a full-screen overlay layer covers the world and the squad strip lays out wrongly,
            // so the saved frames show the world camera only (no backdrop layer, HUD or dialogue). See PHASE15_PARITY_REPORT.md.
            const bool captureOverlays = false;
            const int overlayLayer = 31;
            var uiGo = new GameObject("CaptureUiCamera");
            var uiCamera = uiGo.AddComponent<Camera>();
            uiCamera.orthographic = true;
            uiCamera.clearFlags = CameraClearFlags.Depth;
            uiCamera.cullingMask = 1 << overlayLayer;
            if (captureOverlays) captureCamera.cullingMask = ~(1 << overlayLayer);
            int moved = 0;
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!captureOverlays || !canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = 1f;
                foreach (Transform t in canvas.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = overlayLayer;
                moved++;
            }
            Debug.Log($"Phase15 level1 capture: moved {moved} overlay canvases to the UI camera");
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default) { antiAliasing = 1 };
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            int saved = 0;
            for (int tick = 0; tick <= 600; tick++)
            {
                if (tick % 60 == 0)
                {
                    yield return new WaitForEndOfFrame(); // let this frame's deferred draws (sprites, canvas meshes) be built
                    Camera cam = captureCamera;
                    var previous = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    if (captureOverlays)
                    {
                        uiCamera.targetTexture = rt;
                        uiCamera.Render();
                        uiCamera.targetTexture = null;
                    }
                    cam.targetTexture = previous;
                    var active = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = active;
                    File.WriteAllBytes(Path.Combine(frames, $"{tick:D6}.png"), tex.EncodeToPNG());
                    saved++;
                }
                yield return new WaitForFixedUpdate();
            }
            Assert.That(saved, Is.EqualTo(11));
            Object.Destroy(root);
            Object.Destroy(camGo);
            Object.Destroy(uiGo);
            Object.Destroy(rt);
            Object.Destroy(tex);
            GodotPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            yield return null;
        }
    }
}
