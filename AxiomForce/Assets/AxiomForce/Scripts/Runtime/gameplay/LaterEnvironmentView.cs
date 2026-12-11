#nullable enable
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Aspect-preserving decorative scenery for Missions 6-12; never creates collision.</summary>
    public sealed class LaterEnvironmentView : MonoBehaviour
    {
        public string Family = "cyber_grave";
        public float CameraX;

        private AxCanvasItem? _canvasItem;
        private float _seconds;

        private void Awake()
        {
            _canvasItem = gameObject.AddComponent<AxCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
        }

        private void Update()
        {
            _seconds += Time.deltaTime;
            _canvasItem?.QueueRedraw();
        }

        private void DrawCanvas(AxCanvas canvas)
        {
            // The 16:9 picture covers the whole view, centred: a wider or taller window crops it instead of leaving a bar.
            var view = AxViewport.Main.VisibleSize;
            float scale = Mathf.Max(view.X / AxCanvasLayer.BaseWidth, view.Y / AxCanvasLayer.BaseHeight);
            var size = new Vector2(AxCanvasLayer.BaseWidth, AxCanvasLayer.BaseHeight) * scale;
            var area = new Rect((view.X - size.x) * .5f, (view.Y - size.y) * .5f, size.x, size.y);
            CampaignArtwork.DrawEnvironment(canvas, Family, _seconds, area: area);
        }
    }
}
