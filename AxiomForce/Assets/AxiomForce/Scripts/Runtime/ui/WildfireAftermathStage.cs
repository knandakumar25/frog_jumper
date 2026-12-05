#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 2 aftermath ("Wildfire Aftermath").</summary>
    public sealed class WildfireAftermathStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/wildfire_aftermath/";
        public override bool ResourcesAvailable => _reunion != null && _poses != null && _terminal != null && _city != null && _checkpoint != null && _battery != null;

        private string? _reunion, _poses, _terminal, _city, _checkpoint, _battery;

        protected override void LoadResources()
        {
            _reunion = LoadTexturePath(ArtPath + "reunion_base.png");
            _poses = LoadTexturePath(ArtPath + "poses.png");
            _terminal = LoadTexturePath(ArtPath + "terminal_structure.png");
            _city = LoadTexturePath("res://assets/cutscenes/deployment/live/city_base.png");
            _checkpoint = LoadTexturePath("res://assets/cutscenes/wildfire/checkpoint_base.png");
            _battery = LoadTexturePath("res://assets/cutscenes/wildfire/siege_structure.png");
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("070c14"));
            if (!ResourcesAvailable) return;
            float t = Mathf.Clamp(Seconds, 0f, 75f);
            float zoom = Mathf.Lerp(1.04f, 1.12f, t / 75f);
            DrawSetFitTransform(canvas, new Vector2(960f, 540f), zoom);

            if (_city != null) canvas.DrawTextureRect(_city, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.85f));
            if (_checkpoint != null) canvas.DrawTextureRect(_checkpoint, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.9f));
            if (_reunion != null) canvas.DrawTextureRect(_reunion, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_terminal != null) canvas.DrawTextureRect(_terminal, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_poses != null) canvas.DrawTextureRect(_poses, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_battery != null && t < 17f) canvas.DrawTextureRect(_battery, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(0.6f, 0.6f, 0.65f, 0.5f));
        }
    }
}
