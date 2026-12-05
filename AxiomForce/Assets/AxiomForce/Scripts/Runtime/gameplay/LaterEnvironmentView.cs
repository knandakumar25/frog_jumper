#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Aspect-preserving decorative scenery for Missions 6-12; never creates collision.</summary>
    public sealed class LaterEnvironmentView : MonoBehaviour
    {
        public string Family = "cyber_grave";
        public float CameraX;

        private GodotCanvasItem? _canvasItem;
        private float _seconds;

        private void Awake()
        {
            _canvasItem = gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
        }

        private void Update()
        {
            _seconds += Time.deltaTime;
            _canvasItem?.QueueRedraw();
        }

        private void DrawCanvas(GodotCanvas canvas)
        {
            CampaignArtwork.DrawEnvironment(canvas, Family, _seconds);
        }
    }
}
