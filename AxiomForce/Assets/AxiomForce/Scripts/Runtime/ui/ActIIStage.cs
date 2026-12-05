#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Analytically sampled surveillance district shots for the Act II opening (<c>ActIIOpening</c>).
    /// </summary>
    public sealed class ActIIStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/act_ii_opening/";
        public override bool ResourcesAvailable =>
            _squad != null && _surya != null && _civilians != null && _civilianLights != null &&
            Array.TrueForAll(_layers, x => x != null);

        private readonly string?[] _layers = new string?[12];
        private string? _squad, _surya, _civilians, _civilianLights;
        private static readonly float[] Starts = { 0, 8, 20, 32, 44, 56, 68, 80, 92, 104, 114, 120 };

        protected override void LoadResources()
        {
            string[] scenes = { "queue", "scanner", "service", "registry" };
            string[] layers = { "base", "structure", "lights" };
            for (int scene = 0; scene < 4; scene++)
                for (int layer = 0; layer < 3; layer++)
                    _layers[scene * 3 + layer] = LoadTexturePath(ArtPath + scenes[scene] + "_" + layers[layer] + ".png");
            _civilians = LoadTexturePath(ArtPath + "civilians_structure.png");
            _civilianLights = LoadTexturePath(ArtPath + "civilians_lights.png");
            _squad = LoadTexturePath("res://assets/cutscenes/neon_rust_aftermath/poses.png");
            _surya = LoadTexturePath("res://assets/cutscenes/shattered_aegis_intro/surya.png");
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("020509"));
            float t = Mathf.Clamp(Seconds, 0f, 120f);
            int shot = 0;
            while (shot < 10 && t >= Starts[shot + 1]) shot++;
            float u = (t - Starts[shot]) / (Starts[shot + 1] - Starts[shot]);
            float smoothU = SmoothStep(0f, 1f, u);
            float fit = Mathf.Min(Size.x / 1920f, Size.y / 1080f);
            Vector2 margin = (Size - new Vector2(1920f, 1080f) * fit) * 0.5f;

            int scene = shot is 6 or 9 ? 2 : shot is 7 or 8 or 10 ? 3 : shot is 2 or 3 or 5 ? 1 : 0;

            float zoom = shot switch
            {
                0 => Mathf.Lerp(1.04f, 1.0f, smoothU),
                1 => 1.15f,
                2 => 1.25f,
                3 => 1.22f,
                4 => 1.18f,
                5 => 1.28f,
                6 => 1.24f,
                7 => 1.16f,
                8 => 1.25f,
                9 => Mathf.Lerp(1.12f, 1.02f, smoothU),
                _ => 1.0f
            };

            Vector2 focus = shot switch
            {
                1 => new Vector2(620f, 520f),
                2 => new Vector2(1000f, 540f),
                3 => new Vector2(760f, 535f),
                4 => new Vector2(720f, 520f),
                5 => new Vector2(1150f, 535f),
                6 => new Vector2(1360f, 530f),
                7 => new Vector2(960f, 520f),
                8 => new Vector2(980f, 535f),
                _ => new Vector2(960f, 540f)
            };

            DrawSetFitTransform(canvas, focus, zoom);

            for (int layer = 0; layer < 3; layer++)
            {
                CanvasColor tint = layer == 2
                    ? CanvasColor.FromFloat(1f, 1f, 1f, 0.85f + 0.15f * Mathf.Sin(t * 1.5f))
                    : CanvasColor.FromFloat(1f, 1f, 1f, 1f);
                DrawLayer(canvas, _layers[scene * 3 + layer], tint);
            }

            if (scene < 2)
            {
                Vector2 escort = shot == 3 ? new Vector2(-u * 145f, 0f) : Vector2.zero;
                DrawLayer(canvas, _civilians, CanvasColor.FromFloat(1f, 1f, 1f, 1f), escort);
                DrawLayer(canvas, _civilianLights, CanvasColor.FromFloat(1f, 1f, 1f, 1f), escort);

                for (int s = 0; s < 4; s++)
                {
                    float sx = 400f + s * 380f;
                    float sweep = Mathf.Sin(t * 0.4f + s * 1.5f) * 160f;
                    canvas.DrawColoredPolygon(new[] { sx, 120f, sx + 60f + sweep, 850f, sx - 180f + sweep, 850f },
                        CanvasColor.FromFloat(0.7f, 0.85f, 1f, 0.035f));
                }

                for (int i = 0; i < 3; i++)
                {
                    float x = 792f + i * 360f;
                    float y = 345f + ((t * 75f) % 290f);
                    canvas.DrawRect(x, y, 214f, 8f, CanvasColor.FromFloat(0.9f, 0.97f, 1f, 0.25f));
                    canvas.DrawColoredPolygon(new[] { x, 315f, x + 214f, 315f, x + 240f, 790f, x - 26f, 790f },
                        CanvasColor.FromFloat(0.85f, 0.93f, 1f, 0.045f));
                }
            }

            if (shot > 0 && shot < 10)
            {
                for (int actor = 5; actor >= 0; actor--)
                {
                    bool speaker = (shot == 1 && actor == 5) || (shot == 3 && actor == 1) || (shot == 4 && actor == 2) ||
                        (shot == 5 && actor == 3) || (shot == 6 && actor == 4) || (shot == 8 && actor == 0);

                    float x = actor switch
                    {
                        5 => 360f,
                        1 => 760f - (shot == 3 ? u * 145f : 0f),
                        2 => 560f,
                        0 => 980f,
                        3 => 1180f,
                        4 => 1380f,
                        _ => 280f + actor * 185f
                    };
                    float y = actor switch
                    {
                        5 => 525f,
                        1 => 535f,
                        2 => 515f,
                        0 => 540f,
                        3 => 535f,
                        4 => 525f,
                        _ => 545f
                    };

                    if (shot == 9) x += actor == 5 ? 0f : u * 280f;
                    int pose = shot == 9 && actor != 5 ? 2 + (int)(t * 6f + actor) % 4 : speaker ? 1 : 0;
                    float breath = Mathf.Sin(t * 2.0f + actor) * 1.8f;

                    if (speaker)
                    {
                        CanvasColor beaconColor = actor switch
                        {
                            5 => Hex("ffe29a", 0.4f + 0.3f * Mathf.Sin(t * 5.0f)),
                            1 => Hex("66d9e8", 0.4f + 0.3f * Mathf.Sin(t * 5.0f)),
                            2 => Hex("c084fc", 0.4f + 0.3f * Mathf.Sin(t * 5.0f)),
                            3 => Hex("f472b6", 0.4f + 0.3f * Mathf.Sin(t * 5.0f)),
                            4 => Hex("34d399", 0.4f + 0.3f * Mathf.Sin(t * 5.0f)),
                            0 => Hex("f87171", 0.4f + 0.3f * Mathf.Sin(t * 5.0f)),
                            _ => CanvasColor.FromFloat(0f, 1f, 1f, 0.5f)
                        };
                        canvas.DrawArc(x, y + 215f, 52f, 0f, Mathf.PI * 2f, 32, beaconColor, 2.5f);
                        canvas.DrawArc(x, y + 215f, 68f, -0.6f, 0.6f, 16,
                            CanvasColor.FromFloat(beaconColor.R, beaconColor.G, beaconColor.B, beaconColor.A * 0.7f), 1.5f);
                    }

                    if (actor == 5 && _surya != null)
                    {
                        float u0 = (speaker ? 1 : 0) * 512f / 1024f;
                        canvas.DrawTextureRectRegion(_surya, x - 120f, y + breath, 240f, 240f, u0, 0f, u0 + 0.5f, 1f,
                            CanvasColor.FromFloat(1f, 1f, 1f, 1f));
                    }
                    else if (_squad != null && actor < 5)
                    {
                        float u0 = pose * 512f / 3072f;
                        float u1 = (pose + 1) * 512f / 3072f;
                        float v0 = actor * 512f / 2560f;
                        float v1 = (actor + 1) * 512f / 2560f;
                        canvas.DrawTextureRectRegion(_squad, x - 120f, y + breath, 240f, 240f, u0, v0, u1, v1,
                            CanvasColor.FromFloat(1f, 1f, 1f, 1f));
                    }
                }
            }

            if (shot == 5)
            {
                Vector2 scanOrigin = new Vector2(1180f, 580f);
                for (int ring = 0; ring < 5; ring++)
                {
                    float radius = 30f + ring * 28f + ((t * 40f) % 28f);
                    float alpha = (1f - (radius / 180f)) * 0.45f;
                    canvas.DrawArc(scanOrigin.x, scanOrigin.y, radius, -1.8f, 1.8f, 48,
                        CanvasColor.FromFloat(0.95f, 0.45f, 0.85f, alpha), 2f);
                }
                canvas.DrawLine(scanOrigin.x, scanOrigin.y, 1000f, 420f, CanvasColor.FromFloat(0.95f, 0.45f, 0.85f, 0.5f), 1.5f);
            }

            if (shot == 6)
            {
                float[] path = { 1380f, 720f, 1520f, 720f, 1640f, 610f, 1780f, 560f };
                canvas.DrawPolyline(path, CanvasColor.FromFloat(0.3f, 0.95f, 0.65f, 0.75f), 3f);
                for (int i = 0; i < path.Length; i += 2)
                    canvas.DrawCircle(path[i], path[i + 1], 4.5f, CanvasColor.FromFloat(0.8f, 1f, 0.9f, 0.9f));
            }

            canvas.SetTransform(-Size.x * 0.5f + margin.x, -Size.y * 0.5f + margin.y, 0f, fit, fit);

            if (shot == 0)
            {
                if (t < 3.2f)
                {
                    float retreat = t * 175f;
                    canvas.DrawRect(-retreat, 0f, 510f, 1080f, Hex("141e26"));
                    canvas.DrawRect(1410f + retreat, 0f, 510f, 1080f, Hex("141e26"));
                    canvas.DrawLine(510f - retreat, 0f, 510f - retreat, 1080f, Hex("e4b777"), 6f);
                    canvas.DrawLine(1410f + retreat, 0f, 1410f + retreat, 1080f, Hex("e4b777"), 6f);
                }
                float flash = t < 2.5f ? Mathf.Sin(t / 2.5f * Mathf.PI) * 0.4f : 0f;
                if (flash > 0f) canvas.DrawRect(0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(0f, 0.94f, 1f, flash));
                canvas.DrawRect(0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(0.008f, 0.018f, 0.035f, 0.72f));

                float flareAlpha = Mathf.Clamp01((t - 1.2f) * 0.8f);
                if (flareAlpha > 0f)
                {
                    canvas.DrawLine(200f, 465f, 1720f, 465f, CanvasColor.FromFloat(0f, 0.9f, 1f, flareAlpha * 0.35f), 2f);
                    canvas.DrawLine(350f, 465f, 1570f, 465f, CanvasColor.FromFloat(1f, 0.85f, 0.45f, flareAlpha * 0.7f), 1f);
                }
                if (t >= 1.5f) Title(canvas, "ACT_II_TITLE", "ACT II", 405f, 48, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
                if (t >= 2.0f) Title(canvas, "ACT_II_SUBTITLE", "THE UNREGISTERED", 505f, 66, Hex("e4b777"));
            }

            if (shot == 10)
            {
                canvas.DrawRect(0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(0.008f, 0.018f, 0.035f, 0.88f));
                Title(canvas, "ACT_II_MISSION_TITLE", "MISSION 5: NAMES WITHOUT NUMBERS", 440f, 42, Hex("e4b777"));
                Title(canvas, "ACT_II_OBJECTIVE", "Infiltrate the district registry. Recover the original identity records.", 515f, 26, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
                canvas.DrawRect(0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(0f, 0f, 0f, Mathf.Clamp01((t - 118f) / 2f)));
            }
        }

        private static void Title(GodotCanvas canvas, string key, string fallback, float y, int size, CanvasColor color)
        {
            string text = LocaleService.Instance != null ? LocaleService.Instance.Translate(key) : fallback;
            if (string.IsNullOrWhiteSpace(text) || text == key) text = fallback;
            canvas.DrawString(GodotText.Fallback, 0f, y, text, GodotHAlign.Center, 1920f, size, color);
        }

        private static void DrawLayer(GodotCanvas canvas, string? texture, CanvasColor tint, Vector2 offset = default)
        {
            if (texture != null) canvas.DrawTextureRect(texture, offset.x, offset.y, 1920f, 1080f, tint);
        }
    }
}
