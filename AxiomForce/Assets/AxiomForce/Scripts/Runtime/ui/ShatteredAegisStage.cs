#nullable enable
using System;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Seekable 2D stage for the Mission 4 arrival ("Shattered Aegis"). A line-for-line port of Godot's
    /// <c>ShatteredAegisStage._Draw</c>: twelve shots over 120 seconds with pans and zooms, sweeping searchlight cones, the
    /// five-operative squad, Surya's shield, rounds stopping on the shield, three presentation-only tactical inserts, and
    /// the closing "LEVEL 4" card. Everything is sampled from <see cref="CutsceneStageBase.Seconds"/>, so seeking is exact.
    /// </summary>
    public sealed class ShatteredAegisStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "res://assets/cutscenes/shattered_aegis_intro/";

        /// <summary>All essential scenery and character sheets must load; otherwise the overlay falls back to gameplay.</summary>
        public override bool ResourcesAvailable => _city != null && _homes != null && _homeLights != null && _squad != null && _surya != null && _voss != null &&
            Array.TrueForAll(_structure, x => x != null) && Array.TrueForAll(_lights, x => x != null);

        private string? _city, _homes, _homeLights, _squad, _surya, _voss;
        // Godot has three sectors: the approach, the shield road and the command arena.
        private readonly string?[] _structure = new string?[3];
        private readonly string?[] _lights = new string?[3];
        private static readonly float[] Starts = { 0, 10, 20, 29, 39, 49, 59, 69, 79, 89, 99, 109, 117, 120 };
        private static readonly CanvasColor Gold = new CanvasColor(0xff, 0xe2, 0x9a, 255), Cyan = new CanvasColor(0x77, 0xe5, 0xeb, 255);

        protected override void LoadResources()
        {
            _city = LoadTexturePath("res://assets/cutscenes/deployment/live/city_base.png");
            _homes = LoadTexturePath("res://assets/cutscenes/deployment/live/city_structure.png");
            _homeLights = LoadTexturePath("res://assets/cutscenes/deployment/live/city_lights.png");
            _squad = LoadTexturePath("res://assets/cutscenes/neon_rust_aftermath/poses.png");
            _voss = LoadTexturePath("res://assets/characters/rendered/heavy_atlas.png");
            _surya = LoadTexturePath(ArtPath + "surya.png");
            string[] names = { "approach", "shield_road", "command" };
            for (int i = 0; i < names.Length; i++)
            {
                _structure[i] = LoadTexturePath(ArtPath + names[i] + "_structure.png");
                _lights[i] = LoadTexturePath(ArtPath + names[i] + "_lights.png");
            }
        }

        private static CanvasColor C(float r, float g, float b, float a = 1f) => CanvasColor.FromFloat(r, g, b, a);

        /// <summary>Draws one region of a sheet (pixels in the sheet) into a destination rectangle.</summary>
        private static void Region(GodotCanvas canvas, string? tex, float dx, float dy, float dw, float dh, float sx, float sy, float sw, float sh)
        {
            if (tex == null) return;
            var t = OptionalArt.Texture(tex);
            if (t == null) return;
            canvas.DrawTextureRectRegion(tex, dx, dy, dw, dh, sx / t.width, sy / t.height, (sx + sw) / t.width, (sy + sh) / t.height, C(1, 1, 1));
        }

        private static void Layer(GodotCanvas canvas, string? tex, CanvasColor tint)
        {
            if (tex != null) canvas.DrawTextureRect(tex, 0f, 0f, 1920f, 1080f, tint);
        }

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("030812"));
            if (!ResourcesAvailable) return;
            float t = Mathf.Clamp(Seconds, 0f, 120f);
            int shot = 0;
            while (shot < 12 && t >= Starts[shot + 1]) shot++;
            float u = (t - Starts[shot]) / (Starts[shot + 1] - Starts[shot]);
            float fit = Mathf.Min(Size.x / 1920f, Size.y / 1080f);
            Vector2 margin = (Size - new Vector2(1920f, 1080f) * fit) / 2f;
            // Godot draws in screen pixels from the top left; the canvas origin here is the middle of the stage.
            void Transform(Vector2 origin, float scale) => canvas.SetTransform(-Size.x * 0.5f + origin.x, -Size.y * 0.5f + origin.y, 0f, scale, scale);

            Transform(margin, fit);
            Layer(canvas, _city, C(.42f, .56f, .69f));
            float zoom = shot switch { 0 => Mathf.Lerp(1.08f, 1f, u), 1 => 1.3f, 2 => 1.12f, 3 => 1.15f, 4 => 1.2f, 5 or 8 => 1.32f, 6 => 1.2f, 7 => 1.1f, _ => 1f };
            Vector2 focus = shot switch
            {
                1 => new Vector2(1030, 550), 2 => new Vector2(900, Mathf.Lerp(620, 380, u)), 3 => new Vector2(650, 460),
                4 => new Vector2(1090, 550), 5 or 8 => new Vector2(1440, 530), 6 => new Vector2(540, 550),
                7 => new Vector2(960, 500), _ => new Vector2(960, 540)
            };
            Vector2 origin = margin + (new Vector2(960f, 540f) - focus * zoom) * fit;
            Transform(origin, fit * zoom);
            int scene = shot == 7 ? 2 : shot is 5 or 8 or 9 ? 1 : 0;
            if (shot == 3)
            {
                // A view past the lower parapet shows anonymous residential lights, with no markers on civilians.
                if (_city != null) canvas.DrawTextureRect(_city, 0f, -160f, 1920f, 1080f, C(.65f, .75f, .8f));
                if (_homes != null) canvas.DrawTextureRect(_homes, 0f, -160f, 1920f, 1080f, C(.55f, .65f, .75f));
                if (_homeLights != null) canvas.DrawTextureRect(_homeLights, 0f, -160f, 1920f, 1080f, C(.8f, .7f, .6f));
                if (_structure[scene] != null) canvas.DrawTextureRect(_structure[scene]!, 0f, 400f, 1920f, 1080f, C(1, 1, 1));
                if (_lights[scene] != null) canvas.DrawTextureRect(_lights[scene]!, 0f, 400f, 1920f, 1080f, C(1, 1, 1));
                canvas.DrawRect(0f, 800f, 1920f, 280f, Hex("17232e"));
                canvas.DrawLine(0f, 800f, 1920f, 800f, Cyan, 3f);
            }
            else
            {
                Layer(canvas, _structure[scene], C(1, 1, 1));
                Layer(canvas, _lights[scene], C(1, 1, 1, .88f + .1f * Mathf.Sin(t * 1.2f)));
            }
            if (shot == 7)
            {
                // A sprite presentation of the armoured identity, never a live boss node.
                Region(canvas, _voss, 640f, 245f, 640f, 640f, 0f, 0f, 256f, 256f);
                for (int i = 0; i < 5; i++) canvas.DrawArc(960f, 450f, 190 + i * 20, 0f, Mathf.PI * 2f, 64, C(1f, .35f, .2f, .06f), 2f);
            }
            else
            {
                // Search cones have no collision or damage.
                for (int i = 0; i < 6; i++)
                {
                    float x = 180 + i * 310;
                    float sweep = Mathf.Sin(t * .23f + i * 1.8f) * 200f;
                    float top = shot == 3 ? 630f : 230f, bottom = shot == 3 ? 320f : 680f;
                    canvas.DrawColoredPolygon(new[] { x, top, x - 290 + sweep, bottom, x - 100 + sweep, bottom }, C(.7f, .8f, 1f, .07f));
                }
                if (shot >= 4)
                {
                    float pulse = (shot == 4 ? .15f : .6f) + .1f * Mathf.Sin(t * 2f);
                    if (shot >= 5 && _surya != null) Region(canvas, _surya, 1400f, 505f, 260f, 260f, (shot == 5 || shot == 8 ? 1 : 0) * 512f, 0f, 512f, 512f);
                    for (int ring = 0; ring < 4; ring++)
                        canvas.DrawArc(1530f, 735f, 132 + ring * 12, Mathf.PI, Mathf.PI * 2f, 64, C(1f, .73f, .22f, pulse / (ring + 2)), 3f);
                    if (shot is 5 or 8)
                    {
                        for (int vent = 0; vent < 2; vent++)
                            for (int wisp = 0; wisp < 5; wisp++)
                            {
                                float rise = PosMod(t * 70f + wisp * 32f, 160f);
                                float x = 1100 + vent * 200 + wisp * 12;
                                canvas.DrawLine(x, 760 - rise, x + Mathf.Sin(t + wisp) * 12f, 730 - rise, C(1f, .48f, .16f, (1 - rise / 160f) * .25f), 6f);
                            }
                        float flight = PosMod(t * 1.2f, 1f);
                        Vector2 tip = Vector2.Lerp(new Vector2(1780, 290), new Vector2(1620, 600), flight);
                        canvas.DrawLine(tip.x, tip.y, tip.x + 16f, tip.y - 25f, C(1f, .45f, .18f), 4f);
                        canvas.DrawCircle(1620f, 600f, 8 + flight * 12f, C(1f, .8f, .4f, (1 - flight) * .3f));
                    }
                }
                if (shot is not 5 and not 8 and not 9)
                {
                    for (int actor = 4; actor >= 0; actor--)
                    {
                        float x = 280 + actor * 205;
                        if (shot == 1 && actor == 4) x += u * 120f;
                        if (shot == 11) x += u * 70f;
                        int pose = shot is 0 or 11 ? 2 + (int)(t * 6f + actor) % 4 : 0;
                        if (shot == 4 && actor == 3 || shot == 6 && actor == 0 || shot == 10 && actor == 4) pose = 1;
                        float bob = Mathf.Sin(t * (pose >= 2 ? 7f : 1.4f) + actor) * (pose >= 2 ? 2f : .7f);
                        Region(canvas, _squad, x - 120f, 550f + bob, 240f, 240f, pose * 512f, actor * 512f, 512f, 512f);
                    }
                }
                if (shot is 1 or 10)
                    canvas.DrawPolyline(new float[] { 220, 796, 880, 796, 1250, 785, 1400, 760 }, C(.3f, 1f, .7f, .7f), 3f);
                if (shot == 4)
                    for (int ring = 0; ring < 4; ring++)
                        canvas.DrawArc(1090f, 610f, 30 + PosMod(t * 25f + ring * 30f, 130f), -1.2f, 1.2f, 32, C(.95f, .5f, .8f, .35f), 2f);
                if (shot == 9) TacticalInserts(canvas, u);
            }
            Transform(margin, fit);
            canvas.DrawRect(0f, 0f, 1920f, 88f, C(0, 0, 0, .88f));
            canvas.DrawString(GodotText.Fallback, 55f, 57f, WildfireText.Get("UI_SHATTEREDAEGISSTAGE__DRAW_2EA9D1F4", "THE WALL THAT FACES INWARD // BORDER DEFENSE FORTRESS"), GodotHAlign.Left, -1, 24, Gold);
            if (shot == 12)
            {
                canvas.DrawRect(0f, 88f, 1920f, 992f, C(.008f, .015f, .03f, Mathf.Clamp01(u * 2f)));
                canvas.DrawString(GodotText.Fallback, 430f, 450f, WildfireText.Get("UI_SHATTEREDAEGISSTAGE__DRAW_1BCF424C", "LEVEL 4: SHATTERED AEGIS"), GodotHAlign.Left, -1, 48, Gold);
                canvas.DrawString(GodotText.Fallback, 650f, 515f, WildfireText.Get("UI_SHATTEREDAEGISSTAGE__DRAW_B878D0A4", "BORDER FORTRESS // APPROACH"), GodotHAlign.Left, -1, 26, C(1, 1, 1));
            }
            canvas.SetTransform(-Size.x * 0.5f, -Size.y * 0.5f, 0f, 1f, 1f);
        }

        /// <summary>Cycles three presentation-only tactical views: vents, inner curtain and remote arena.</summary>
        private void TacticalInserts(GodotCanvas canvas, float u)
        {
            int view = Mathf.Min(2, (int)(u * 3f));
            canvas.DrawRect(180f, 230f, 1560f, 440f, C(.008f, .02f, .035f, .94f));
            string[] labels = { "01 // SUPERHEATED VENTS", "02 // INNER LASER CURTAIN", "03 // COMMAND ARENA" };
            canvas.DrawString(GodotText.Fallback, 240f, 300f, labels[view], GodotHAlign.Left, -1, 30, Cyan);
            if (view == 0)
            {
                for (int i = 0; i < 9; i++)
                    canvas.DrawLine(510 + i * 90, 600f, 510 + i * 90, 420f + Mathf.Sin(Seconds * 2f + i) * 30f, C(1f, .4f, .12f, .7f), 18f);
            }
            else if (view == 1)
            {
                for (int i = 0; i < 8; i++) canvas.DrawLine(600 + i * 100, 370f, 600 + i * 100, 610f, C(1f, .18f, .25f, .7f), 5f);
            }
            else
            {
                canvas.DrawRect(650f, 400f, 620f, 200f, C(.18f, .23f, .29f));
                canvas.DrawLine(650f, 600f, 1270f, 600f, Gold, 4f);
                canvas.DrawString(GodotText.Fallback, 790f, 510f, WildfireText.Get("UI_SHATTEREDAEGISSTAGE_TACTICALINSERTS_00E30ECC", "BEYOND THE CURTAIN"), GodotHAlign.Left, -1, 22, Gold);
            }
        }

        /// <summary>Godot's <c>posmod</c> for floats: the result is always in [0, <paramref name="m"/>).</summary>
        private static float PosMod(float x, float m) => ((x % m) + m) % m;
    }
}
