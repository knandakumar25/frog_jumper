#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 3 aftermath ("Neon Rust Aftermath").</summary>
    public sealed class NeonRustAftermathStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/neon_rust_aftermath/";
        public override bool ResourcesAvailable => _city != null && _depot != null && _lights != null && _cargo != null && _cargoLights != null && _poses != null && _fortress != null && _fortressLights != null;

        private string? _city, _depot, _lights, _cargo, _cargoLights, _poses, _fortress, _fortressLights;

        protected override void LoadResources()
        {
            _city = LoadTexturePath("res://assets/cutscenes/deployment/live/city_base.png");
            _depot = LoadTexturePath("res://assets/cutscenes/neon_rust_intro/depot_structure.png");
            _lights = LoadTexturePath("res://assets/cutscenes/neon_rust_intro/depot_lights.png");
            _cargo = LoadTexturePath("res://assets/cutscenes/neon_rust_intro/cargo_structure.png");
            _cargoLights = LoadTexturePath("res://assets/cutscenes/neon_rust_intro/cargo_lights.png");
            _poses = LoadTexturePath(ArtPath + "poses.png");
            _fortress = LoadTexturePath(ArtPath + "fortress_structure.png");
            _fortressLights = LoadTexturePath(ArtPath + "fortress_lights.png");
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("050910"));
            if (!ResourcesAvailable) return;
            float t = Mathf.Clamp(Seconds, 0f, 90f);
            DrawSetFitTransform(canvas, new Vector2(960f, 540f), Mathf.Lerp(1.04f, 1.14f, t / 90f));

            if (_city != null) canvas.DrawTextureRect(_city, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.85f));
            if (_depot != null) canvas.DrawTextureRect(_depot, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_lights != null) canvas.DrawTextureRect(_lights, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.85f + 0.12f * Mathf.Sin(t * 1.5f)));
            if (_cargo != null) canvas.DrawTextureRect(_cargo, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_cargoLights != null) canvas.DrawTextureRect(_cargoLights, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.85f));
            if (t >= 64f && _fortress != null) canvas.DrawTextureRect(_fortress, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (t >= 64f && _fortressLights != null) canvas.DrawTextureRect(_fortressLights, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.9f));
            CampaignArtwork.DrawSquad(canvas, ArtPath, t);
        }
    }
}
