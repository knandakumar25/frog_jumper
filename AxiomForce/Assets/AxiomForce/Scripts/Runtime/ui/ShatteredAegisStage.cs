#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 4 arrival ("Shattered Aegis").</summary>
    public sealed class ShatteredAegisStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/shattered_aegis_intro/";
        public override bool ResourcesAvailable => _city != null && _homes != null && _homeLights != null && _squad != null && _surya != null && _voss != null &&
            Array.TrueForAll(_structure, x => x != null) && Array.TrueForAll(_lights, x => x != null);

        private string? _city, _homes, _homeLights, _squad, _surya, _voss;
        private readonly string?[] _structure = new string?[4];
        private readonly string?[] _lights = new string?[4];

        protected override void LoadResources()
        {
            _city = LoadTexturePath("res://assets/cutscenes/deployment/live/city_base.png");
            _homes = LoadTexturePath("res://assets/cutscenes/deployment/live/city_structure.png");
            _homeLights = LoadTexturePath("res://assets/cutscenes/deployment/live/city_lights.png");
            _squad = LoadTexturePath("res://assets/cutscenes/neon_rust_aftermath/poses.png");
            _voss = LoadTexturePath("res://assets/characters/rendered/heavy_atlas.png");
            _surya = LoadTexturePath(ArtPath + "surya.png");
            string[] names = { "approach", "gate", "curtain", "arena" };
            for (int i = 0; i < 4; i++)
            {
                _structure[i] = LoadTexturePath(ArtPath + names[i] + "_structure.png");
                _lights[i] = LoadTexturePath(ArtPath + names[i] + "_lights.png");
            }
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("040810"));
            if (!ResourcesAvailable) return;
            float t = Mathf.Clamp(Seconds, 0f, 120f);
            DrawSetFitTransform(canvas, new Vector2(960f, 540f), Mathf.Lerp(1.04f, 1.15f, t / 120f));

            if (_city != null) canvas.DrawTextureRect(_city, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.85f));
            if (_homes != null) canvas.DrawTextureRect(_homes, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.9f));
            if (_homeLights != null) canvas.DrawTextureRect(_homeLights, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.85f));

            int sector = Mathf.Clamp((int)(t / 30f), 0, 3);
            if (_structure[sector] != null) canvas.DrawTextureRect(_structure[sector]!, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_lights[sector] != null) canvas.DrawTextureRect(_lights[sector]!, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.88f + 0.1f * Mathf.Sin(t * 1.5f)));
            CampaignArtwork.DrawSquad(canvas, ArtPath, t);
        }
    }
}
