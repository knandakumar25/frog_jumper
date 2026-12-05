#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 1 epilogue ("Tokyo Remembers").</summary>
    public sealed class TokyoStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/tokyo/";
        public override bool ResourcesAvailable => _dojo != null && _poses != null && _blade != null;

        private string? _dojo, _poses, _blade;

        protected override void LoadResources()
        {
            _dojo = LoadTexturePath(ArtPath + "dojo_base.png");
            _poses = LoadTexturePath(ArtPath + "poses.png");
            _blade = LoadTexturePath(ArtPath + "blade_structure.png");
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("04070e"));
            if (!ResourcesAvailable) return;
            float t = Mathf.Clamp(Seconds, 0f, 40f);
            DrawSetFitTransform(canvas, new Vector2(960f, 540f), Mathf.Lerp(1.02f, 1.12f, t / 40f));

            if (_dojo != null) canvas.DrawTextureRect(_dojo, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_blade != null) canvas.DrawTextureRect(_blade, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_poses != null) canvas.DrawTextureRect(_poses, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
        }
    }
}
