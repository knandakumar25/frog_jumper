using System;
using System.Collections.Generic;
using AxiomForce;
using AxiomForce.Compat;
using AxiomForce.Parity;
using UnityEngine;

/// <summary>
/// Shared drawing of the later-campaign environment plates and the illustrated operative sheets, into a
/// <see cref="AxCanvas"/> (the original's <c>CanvasItem._Draw</c>). Environment layers are decorative; gameplay hurtboxes
/// and platforms stay authoritative. Port of <c>frog_jumper/scripts/ui/CampaignArtwork.cs</c>; the rules that need no
/// engine (cues, focus, plate sizes) are in <see cref="CampaignArtworkRules"/>. UNITY PORT (Phase 5).
/// </summary>
/// <remarks>
/// <para>The original's float colours become 8-bit <see cref="CanvasColor"/> values rounded to the nearest step, as in the
/// other drawing ports. Text uses the project font (<see cref="AxText.Fallback"/>, the original's <c>ThemeDB.FallbackFont</c>).</para>
/// <para>Missing art draws nothing: absent files are gaps on purpose, never stand-ins.</para>
/// </remarks>
public static class CampaignArtwork
{
    private static readonly Dictionary<string, Vector2> Sizes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, List<CampaignArtworkRules.Cue>> Cues = new(StringComparer.Ordinal);
    private static readonly CanvasColor White = new(255, 255, 255);

    /// <summary>Resource root for one of the reviewed environment families.</summary>
    public static string FamilyPath(string family) => CampaignArtworkRules.FamilyPath(family);

    /// <summary>Whether the essential art for a family and the cutscene's cues exist; missing speech is handled elsewhere.</summary>
    public static bool Available(string family, string artPath) =>
        AssetPaths.Exists(CampaignArtworkRules.CuesPath(artPath)) &&
        AssetPaths.Exists(FamilyPath(family) + "environment_structure.png") &&
        AssetPaths.Exists(FamilyPath(family) + "aftermath_structure.png");

    /// <summary>The path when that texture exists, remembering its pixel size; null when absent.</summary>
    private static string? Texture(string path, out Vector2 size)
    {
        if (Sizes.TryGetValue(path, out size)) return path;
        var tex = OptionalArt.Texture(path);
        if (tex == null) return null;
        size = new Vector2(tex.width, tex.height);
        Sizes[path] = size;
        return path;
    }

    /// <summary>Draws the base, architecture and emissive plates over 1920 x 1080 in the canvas's current transform; the lights pulse.</summary>
    public static void DrawEnvironment(AxCanvas canvas, string family, float seconds, bool aftermath = false, bool drawBase = true, Rect? area = null)
    {
        // Cutscene stages draw at the base 1920 x 1080; a mission passes the rectangle that covers its view.
        var target = area ?? new Rect(0f, 0f, 1920f, 1080f);
        string prefix = aftermath ? "aftermath" : "environment";
        foreach (string layer in new[] { "base", "structure", "lights" })
        {
            if (layer == "base" && !drawBase) continue;
            var texture = Texture(FamilyPath(family) + prefix + "_" + layer + ".png", out _);
            if (texture == null) continue;
            float alpha = layer == "lights" ? .86f + MathF.Sin(seconds * 1.4f) * .12f : 1;
            canvas.DrawTextureRect(texture, target.x, target.y, target.width, target.height, CanvasColor.FromFloat(1f, 1f, 1f, alpha));
        }
    }

    /// <summary>The cutscene's cues, read once per path (empty when the file is missing).</summary>
    private static List<CampaignArtworkRules.Cue> CuesFor(string artPath)
    {
        string path = CampaignArtworkRules.CuesPath(artPath);
        if (Cues.TryGetValue(path, out var cues)) return cues;
        string? json = AssetPaths.Exists(path) ? AssetPaths.LoadText(path) : null;
        cues = json == null ? new List<CampaignArtworkRules.Cue>() : CampaignArtworkRules.ParseCues(json);
        Cues[path] = cues;
        return cues;
    }

    /// <summary>Moves a dialogue shot's focus toward the current speaker (see <see cref="CampaignArtworkRules.Focus"/>); game pixels.</summary>
    public static Vector2 Focus(string artPath, float seconds, Vector2 authored)
    {
        var (x, y) = CampaignArtworkRules.Focus(CuesFor(artPath), seconds, authored.x, authored.y);
        return new Vector2(x, y);
    }

    /// <summary>Draws the six-operative squad with a gentle bob, a ring under each and the speaker's ring and name highlighted.</summary>
    public static void DrawSquad(AxCanvas canvas, string artPath, float seconds)
    {
        var cue = CampaignArtworkRules.SpeakerAt(CuesFor(artPath), seconds);
        for (int i = 0; i < CampaignArtworkRules.Ids.Length; i++)
        {
            string name = CampaignArtworkRules.Names[i];
            bool speaking = cue.Speaker.StartsWith(name, StringComparison.Ordinal);
            var feet = new Vector2(CampaignArtworkRules.Positions[i], 765 + MathF.Sin(seconds * 1.6f + i) * 1.2f);
            float height = i is 0 or 5 ? 255 : 235;
            DrawOperative(canvas, CampaignArtworkRules.Ids[i], feet, height, speaking);
            CanvasColor color = Hex(CampaignArtworkRules.ColorHex[i], speaking ? .85f : .25f);
            canvas.DrawArc(feet.x, feet.y + 6, speaking ? 51 : 32, 0, MathF.PI * 2, 32, color, speaking ? 3 : 1, true);
            if (speaking)
                canvas.DrawString(AxText.Fallback, feet.x - 60, feet.y - height - 24, name, AxHAlign.Left, -1, 20,
                    Hex(CampaignArtworkRules.ColorHex[i], 1f));
        }
    }

    /// <summary>
    /// Draws one squad member from their SpriteCook atlas (<c>assets/characters/rendered/&lt;id&gt;_atlas.png</c>), or
    /// nothing when the atlas is absent. Each 256 x 256 cell has the feet on y 224 with the body centred, so the cell is
    /// scaled to <paramref name="height"/> over that baseline and stood on <paramref name="feet"/>. A speaker uses the
    /// second idle frame so the pose changes slightly while they talk.
    /// </summary>
    public static void DrawOperative(AxCanvas canvas, string id, Vector2 feet, float height, bool speaking)
    {
        var texture = Texture($"app://assets/characters/rendered/{id}_atlas.png", out var size);
        if (texture == null) return;
        const float cell = 256, baseline = 224;
        float scale = height / baseline;
        float sx = speaking ? cell : 0;
        canvas.DrawTextureRectRegion(texture, feet.x - cell / 2 * scale, feet.y - baseline * scale, cell * scale, cell * scale,
            sx / size.x, 0, (sx + cell) / size.x, cell / size.y, White);
    }

    /// <summary>Draws one SpriteCook civilian (variant 0 to 2) standing on <paramref name="feet"/>; false when the sheet is absent.</summary>
    public static bool DrawCivilian(AxCanvas canvas, Vector2 feet, float height, int variant = 0)
    {
        var texture = Texture("app://assets/environment/names/civilians.png", out var size);
        if (texture == null) return false;
        var r = CampaignArtworkRules.Civilian(feet.x, feet.y, height, variant);
        canvas.DrawTextureRectRegion(texture, r.X, r.Y, r.W, r.H,
            r.SrcX / size.x, 0, (r.SrcX + r.SrcW) / size.x, r.SrcH / size.y, White);
        return true;
    }

    /// <summary>Draws the deployment drone's authored region (840, 440, 240 x 60) centred on <paramref name="centre"/>, <paramref name="width"/> wide.</summary>
    public static void DrawDrone(AxCanvas canvas, Vector2 centre, float width)
    {
        var dest = new Vector2(width, width / 4);
        foreach (string layer in new[] { "structure", "lights" })
        {
            var texture = Texture($"app://assets/cutscenes/deployment/live/drone_{layer}.png", out var size);
            if (texture == null) continue;
            canvas.DrawTextureRectRegion(texture, centre.x - dest.x / 2, centre.y - dest.y / 2, dest.x, dest.y,
                840 / size.x, 440 / size.y, 1080 / size.x, 500 / size.y, White);
        }
    }

    /// <summary>
    /// Attaches the family's boss armour plates (structure, then lights) to <paramref name="boss"/>'s <c>VisualRoot</c>
    /// child, or to the boss itself: Sprite2D children at 0.45 scale, 7 px up, Nearest filtering, unlit. Separate shield,
    /// aura and orbital indicators stay visible. Missing art leaves a gap.
    /// </summary>
    /// <remarks>
    /// The original's <c>ZIndex = 2</c> (relative to the parent) becomes a sorting order 2 above the body's own canvas item, or 2
    /// when the body draws nothing itself.
    /// </remarks>
    public static void AttachBoss(Transform boss, string family)
    {
        Transform body = boss.Find("VisualRoot") ?? boss;
        int baseOrder = body.TryGetComponent<AxCanvasItem>(out var bodyItem) ? bodyItem.SortingOrder : 0;
        foreach (string layer in new[] { "structure", "lights" })
        {
            var texture = Texture(FamilyPath(family) + "boss_" + layer + ".png", out _);
            if (texture == null) continue;
            var go = new GameObject("Armor_" + layer);
            go.transform.SetParent(body, false);
            go.transform.localPosition = PixelSpace.ToUnity(new Vector2(0, -7));
            go.transform.localScale = Vector3.one * .45f;
            var sprite = go.AddComponent<AxSprite2D>();
            sprite.Texture = texture;
            sprite.Item.TextureFilter = AxTextureFilter.Nearest;
            sprite.Item.Unshaded = true;
            sprite.SortingOrder = baseOrder + 2;
        }
    }

    /// <summary>Fits the family's boss plates inside <paramref name="destination"/> (game pixels, y down) without stretching them.</summary>
    public static void DrawBoss(AxCanvas canvas, string family, Rect destination, CanvasColor? tint = null)
    {
        foreach (string layer in new[] { "structure", "lights" })
        {
            var texture = Texture(FamilyPath(family) + "boss_" + layer + ".png", out var native);
            if (texture == null) continue;
            var r = CampaignArtworkRules.Fit(native.x, native.y, destination.x, destination.y, destination.width, destination.height);
            canvas.DrawTextureRect(texture, r.X, r.Y, r.W, r.H, tint ?? White);
        }
    }

    /// <summary>Draws the Judgment Day commander plate standing on <paramref name="feet"/> (the same armour as its encounter).</summary>
    public static void DrawCommander(AxCanvas canvas, Vector2 feet) =>
        DrawBoss(canvas, "judgment_day", new Rect(feet.x - 130, feet.y - 225, 260, 260));

    /// <summary>Forgets cached sizes and cues (tests, or after the Editor reimports art).</summary>
    public static void ClearCache()
    {
        Sizes.Clear();
        Cues.Clear();
    }

    /// <summary><c>Color(html, alpha)</c>: the hex channels divided by 255, the alpha kept as a float.</summary>
    private static CanvasColor Hex(string rgb, float alpha) => CanvasColor.FromFloat(
        Convert.ToByte(rgb.Substring(0, 2), 16) / 255f, Convert.ToByte(rgb.Substring(2, 2), 16) / 255f,
        Convert.ToByte(rgb.Substring(4, 2), 16) / 255f, Math.Clamp(alpha, 0f, 1f));
}
