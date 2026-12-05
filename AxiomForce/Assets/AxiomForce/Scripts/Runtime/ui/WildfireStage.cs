#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 2 arrival ("Concrete Wildfire").</summary>
    public sealed class WildfireStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/wildfire/";
        public override bool ResourcesAvailable => _checkpoint != null && _poses != null && _civilians != null && _siege != null && _blade != null;

        private string? _checkpoint, _poses, _civilians, _siege, _blade;
        private static readonly float[] Starts = { 0f, 10f, 20f, 30f, 40f, 50f, 57.5f, 60f };

        protected override void LoadResources()
        {
            _checkpoint = LoadTexturePath(ArtPath + "checkpoint_base.png");
            _poses = LoadTexturePath(ArtPath + "poses.png");
            _civilians = LoadTexturePath(ArtPath + "civilians_structure.png");
            _siege = LoadTexturePath(ArtPath + "siege_structure.png");
            _blade = LoadTexturePath(ArtPath + "blade_structure.png");
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("080d14"));
            if (!ResourcesAvailable) return;

            float t = Mathf.Clamp(Seconds, 0f, 60f);
            int shot = 0;
            while (shot < 6 && t >= Starts[shot + 1]) shot++;
            float u = (t - Starts[shot]) / (Starts[shot + 1] - Starts[shot]);

            float zoom = Mathf.Lerp(1.06f, 1.18f, SmoothStep(0f, 1f, u));
            Vector2 focus = shot switch
            {
                0 => new Vector2(880f, 540f),
                2 => new Vector2(1240f, 520f),
                3 => new Vector2(1060f, 500f),
                _ => new Vector2(960f, 540f)
            };
            DrawSetFitTransform(canvas, focus, zoom);

            if (_checkpoint != null) canvas.DrawTextureRect(_checkpoint, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_civilians != null) canvas.DrawTextureRect(_civilians, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_siege != null && shot >= 2) canvas.DrawTextureRect(_siege, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_blade != null && shot is 1 or 4 or 6) canvas.DrawTextureRect(_blade, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_poses != null) canvas.DrawTextureRect(_poses, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
        }
    }
}
