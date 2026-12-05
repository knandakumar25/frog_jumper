#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 5 aftermath ("Names Without Numbers Aftermath").</summary>
    public sealed class NamesWithoutNumbersAftermathStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/names_without_numbers/";
        public override bool ResourcesAvailable => _district != null && _lights != null;

        private string? _district, _lights;

        protected override void LoadResources()
        {
            _district = LoadTexturePath(ArtPath + "district_structure.png");
            _lights = LoadTexturePath(ArtPath + "district_lights.png");
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("040810"));
            if (!ResourcesAvailable) return;

            float t = Mathf.Clamp(Seconds, 0f, 90f);
            DrawSetFitTransform(canvas, new Vector2(960f, 540f), Mathf.Lerp(1.04f, 1.10f, t / 90f));

            if (_district != null) canvas.DrawTextureRect(_district, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_lights != null) canvas.DrawTextureRect(_lights, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.88f + 0.1f * Mathf.Sin(t * 1.4f)));

            CampaignArtwork.DrawSquad(canvas, ArtPath, t);
            CampaignArtwork.DrawCivilian(canvas, new Vector2(360f, 780f), 148f, 0);
            CampaignArtwork.DrawCivilian(canvas, new Vector2(440f, 785f), 146f, 1);
            CampaignArtwork.DrawCivilian(canvas, new Vector2(520f, 780f), 150f, 2);
        }
    }
}
