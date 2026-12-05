#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 3 arrival ("Neon Rust and Data Dust").</summary>
    public sealed class NeonRustStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/neon_rust_intro/";
        public override bool ResourcesAvailable => _depot != null && _underpass != null && _cargo != null && _walkway != null && _poses != null && _walking != null && _city != null;

        private string? _depot, _underpass, _cargo, _walkway, _poses, _walking, _city;

        protected override void LoadResources()
        {
            _city = LoadTexturePath("res://assets/cutscenes/deployment/live/city_base.png");
            _depot = LoadTexturePath(ArtPath + "depot_structure.png");
            _underpass = LoadTexturePath(ArtPath + "underpass_structure.png");
            _cargo = LoadTexturePath(ArtPath + "cargo_structure.png");
            _walkway = LoadTexturePath(ArtPath + "walkway_structure.png");
            _poses = LoadTexturePath(ArtPath + "poses.png");
            _walking = LoadTexturePath(ArtPath + "walking.png");
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("060a10"));
            if (!ResourcesAvailable) return;
            float t = Mathf.Clamp(Seconds, 0f, 75f);
            DrawSetFitTransform(canvas, new Vector2(960f, 540f), Mathf.Lerp(1.03f, 1.15f, t / 75f));

            if (_city != null) canvas.DrawTextureRect(_city, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.85f));
            if (_depot != null) canvas.DrawTextureRect(_depot, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_underpass != null) canvas.DrawTextureRect(_underpass, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_cargo != null) canvas.DrawTextureRect(_cargo, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_walkway != null) canvas.DrawTextureRect(_walkway, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_poses != null) canvas.DrawTextureRect(_poses, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
        }
    }
}
