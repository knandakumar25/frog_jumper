#nullable enable
using System;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Shared <see cref="GodotCanvasItem"/>-backed stage base for Phase 13 cutscenes.
    /// Maps Godot <c>Control.Size</c> and <c>DrawSetTransform</c> onto a screen-locked canvas item.
    /// </summary>
    public abstract class CutsceneStageBase : MonoBehaviour
    {
        public float Seconds { get; set; }
        public virtual string ArtPath { get; set; } = "";
        public virtual bool ResourcesAvailable => true;

        private GodotCanvasItem? _canvasItem;
        private Camera? _attachedCamera;
        private bool _initialized;

        protected Vector2 Size { get; private set; } = new Vector2(1920f, 1080f);

        protected virtual void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            LoadResources();
            _canvasItem = GetComponent<GodotCanvasItem>() ?? gameObject.AddComponent<GodotCanvasItem>();
            _canvasItem.Draw = OnDrawCanvas;
            var renderer = GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sortingOrder = 5000;
            SyncToCamera();
            _canvasItem.QueueRedraw();
        }

        protected virtual void LoadResources() { }

        /// <summary>
        /// Loads the stage's resources again. Stages load in <c>Awake</c> with their own default art folder, so an overlay
        /// that points the stage at a different folder afterwards (or at a missing one) calls this to apply it.
        /// </summary>
        public void Reload()
        {
            if (_initialized) LoadResources();
        }

        public void QueueRedraw()
        {
            EnsureInitialized();
            SyncToCamera();
            _canvasItem?.QueueRedraw();
        }

        private void LateUpdate()
        {
            SyncToCamera();
        }

        private void SyncToCamera()
        {
            Camera? cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                _attachedCamera = cam;
                float ortho = cam.orthographic ? cam.orthographicSize : 5.4f;
                float aspect = Screen.height > 0 ? Screen.width / (float)Screen.height : (16f / 9f);
                Size = new Vector2(200f * ortho * aspect, 200f * ortho);
                Vector3 camPos = cam.transform.position;
                transform.position = new Vector3(camPos.x, camPos.y, 0f);
            }
            else
            {
                float w = Screen.width > 0 ? Screen.width : 1920f;
                float h = Screen.height > 0 ? Screen.height : 1080f;
                Size = new Vector2(w, h);
            }
        }

        private void OnDrawCanvas(GodotCanvas canvas)
        {
            SyncToCamera();
            DrawStage(canvas);
        }

        protected abstract void DrawStage(GodotCanvas canvas);

        protected void DrawBackdrop(GodotCanvas canvas, CanvasColor color)
        {
            canvas.SetTransform(-Size.x * 0.5f, -Size.y * 0.5f, 0f, 1f, 1f);
            canvas.DrawRect(0f, 0f, Size.x, Size.y, color);
        }

        protected void DrawSetFitTransform(GodotCanvas canvas, Vector2 focus, float zoom)
        {
            float fit = Mathf.Min(Size.x / 1920f, Size.y / 1080f);
            Vector2 margin = (Size - new Vector2(1920f, 1080f) * fit) * 0.5f;
            Vector2 origin = margin + (new Vector2(960f, 540f) - focus * zoom) * fit;
            canvas.SetTransform(-Size.x * 0.5f + origin.x, -Size.y * 0.5f + origin.y, 0f, fit * zoom, fit * zoom);
        }

        protected static string? LoadTexturePath(string path)
        {
            return OptionalArt.Texture(path) != null ? path : null;
        }

        protected static CanvasColor Hex(string hex, float alpha = 1f)
        {
            if (hex.StartsWith("#", StringComparison.Ordinal)) hex = hex.Substring(1);
            byte r = Convert.ToByte(hex.Substring(0, 2), 16);
            byte g = Convert.ToByte(hex.Substring(2, 2), 16);
            byte b = Convert.ToByte(hex.Substring(4, 2), 16);
            byte a = hex.Length >= 8
                ? (byte)Mathf.RoundToInt(Convert.ToByte(hex.Substring(6, 2), 16) * alpha)
                : (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
            return new CanvasColor(r, g, b, a);
        }

        protected static float SmoothStep(float from, float to, float t) => Mathf.SmoothStep(from, to, t);
    }
}
