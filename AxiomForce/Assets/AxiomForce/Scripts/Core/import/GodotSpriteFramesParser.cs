using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

// UNITY PORT FILE (Phase 4, new; not in Godot). Reads Godot's text format for a SpriteFrames resource
// (`*.tres`) into plain records so the Editor converter and the tests can use it without Godot or Unity.

/// <summary>One slice of an atlas texture: Godot's <c>AtlasTexture</c> sub-resource.</summary>
/// <param name="Id">Sub-resource id, for example <c>idle_3</c>. Frames refer to it by this id.</param>
/// <param name="AtlasResPath">The atlas image as a Godot path, for example <c>res://assets/characters/rendered/cyber_shogun_atlas.png</c>.</param>
/// <param name="X">Left edge in Godot pixels (origin top-left).</param>
/// <param name="Y">Top edge in Godot pixels (origin top-left; Unity's sprite rects start bottom-left).</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public sealed record GodotAtlasRegion(string Id, string AtlasResPath, float X, float Y, float Width, float Height);

/// <summary>One frame of an animation: which slice to show and its relative duration (Godot's <c>duration</c>).</summary>
public sealed record GodotFrameRef(string RegionId, float Duration);

/// <summary>One named animation of a SpriteFrames resource.</summary>
/// <param name="Name">Animation name, for example <c>running</c>.</param>
/// <param name="Speed">Frames per second at speed scale 1 (Godot's <c>speed</c>).</param>
/// <param name="Loop">True when the animation repeats.</param>
/// <param name="Frames">Frames in play order; a slice may appear in several animations.</param>
public sealed record GodotAnimation(string Name, float Speed, bool Loop, IReadOnlyList<GodotFrameRef> Frames);

/// <summary>A parsed SpriteFrames resource.</summary>
/// <param name="Regions">Every atlas slice, in file order.</param>
/// <param name="Animations">Every animation, in file order.</param>
public sealed record GodotSpriteFrames(IReadOnlyList<GodotAtlasRegion> Regions, IReadOnlyList<GodotAnimation> Animations);

/// <summary>
/// Parses the Godot 4 text resource format (<c>[gd_resource type="SpriteFrames" ...]</c>) for the
/// SpriteFrames files under <c>assets/characters/rendered</c>.
/// </summary>
/// <remarks>
/// The format has three parts: <c>[ext_resource]</c> lines naming each atlas image under an id,
/// <c>[sub_resource type="AtlasTexture"]</c> blocks (an atlas id and a <c>Rect2</c> region), and one
/// <c>[resource]</c> block whose <c>animations</c> array lists each animation's frames, loop flag, name
/// and speed. The parser reads exactly that and throws <see cref="FormatException"/> on anything it does
/// not recognise, so a changed file fails loudly instead of converting wrongly.
/// </remarks>
public static class GodotSpriteFramesParser
{
    private static readonly Regex ExtResource = new(@"^\[ext_resource\b(?<attrs>[^\]]*)\]", RegexOptions.Multiline);
    private static readonly Regex Attr = new(@"(?<k>\w+)=""(?<v>[^""]*)""");
    private static readonly Regex Rect = new(@"Rect2\(\s*(?<x>[-\d.eE+]+)\s*,\s*(?<y>[-\d.eE+]+)\s*,\s*(?<w>[-\d.eE+]+)\s*,\s*(?<h>[-\d.eE+]+)\s*\)");
    private static readonly Regex AtlasRef = new(@"atlas\s*=\s*ExtResource\(\s*""(?<id>[^""]+)""\s*\)");
    private static readonly Regex AnimationObject = new(
        @"\{""frames"":\[(?<frames>.*?)\],""loop"":(?<loop>true|false),""name"":&""(?<name>[^""]+)"",""speed"":(?<speed>[-\d.eE+]+)\}",
        RegexOptions.Singleline);
    private static readonly Regex FrameObject = new(@"\{""duration"":(?<d>[-\d.eE+]+),""texture"":SubResource\(""(?<id>[^""]+)""\)\}");

    /// <summary>Parses the text of one SpriteFrames <c>.tres</c> file.</summary>
    /// <exception cref="FormatException">The text is not a SpriteFrames resource this parser understands.</exception>
    public static GodotSpriteFrames Parse(string text)
    {
        if (text == null) throw new ArgumentNullException(nameof(text));
        if (!text.Contains("type=\"SpriteFrames\"")) throw new FormatException("Not a SpriteFrames resource.");

        // 1. Atlas images by ext_resource id.
        var atlases = new Dictionary<string, string>();
        foreach (Match m in ExtResource.Matches(text))
        {
            string? id = null, path = null;
            foreach (Match a in Attr.Matches(m.Groups["attrs"].Value))
            {
                if (a.Groups["k"].Value == "id") id = a.Groups["v"].Value;
                else if (a.Groups["k"].Value == "path") path = a.Groups["v"].Value;
            }
            if (id != null && path != null) atlases[id] = path;
        }

        // 2. Atlas slices: split the file into blocks that start at a '[' line.
        int resourceStart = text.IndexOf("[resource]", StringComparison.Ordinal);
        if (resourceStart < 0) throw new FormatException("No [resource] block.");
        var regions = new List<GodotAtlasRegion>();
        foreach (string block in Regex.Split(text.Substring(0, resourceStart), @"(?m)^(?=\[sub_resource)"))
        {
            if (!block.StartsWith("[sub_resource", StringComparison.Ordinal)) continue;
            string header = block.Substring(0, block.IndexOf(']') + 1);
            if (!header.Contains("type=\"AtlasTexture\"")) throw new FormatException("Unsupported sub-resource: " + header);
            string id = Regex.Match(header, @"id=""([^""]+)""").Groups[1].Value;
            Match atlas = AtlasRef.Match(block), rect = Rect.Match(block);
            if (id.Length == 0 || !atlas.Success || !rect.Success) throw new FormatException("Incomplete AtlasTexture: " + header);
            if (!atlases.TryGetValue(atlas.Groups["id"].Value, out string? atlasPath)) throw new FormatException("Unknown atlas id in " + header);
            regions.Add(new GodotAtlasRegion(id, atlasPath, F(rect, "x"), F(rect, "y"), F(rect, "w"), F(rect, "h")));
        }

        // 3. Animations.
        string resource = text.Substring(resourceStart);
        var known = new HashSet<string>();
        foreach (var r in regions) known.Add(r.Id);
        var animations = new List<GodotAnimation>();
        foreach (Match a in AnimationObject.Matches(resource))
        {
            var frames = new List<GodotFrameRef>();
            foreach (Match f in FrameObject.Matches(a.Groups["frames"].Value))
            {
                string id = f.Groups["id"].Value;
                if (!known.Contains(id)) throw new FormatException($"Animation '{a.Groups["name"].Value}' uses unknown slice '{id}'.");
                frames.Add(new GodotFrameRef(id, ParseFloat(f.Groups["d"].Value)));
            }
            animations.Add(new GodotAnimation(a.Groups["name"].Value, ParseFloat(a.Groups["speed"].Value), a.Groups["loop"].Value == "true", frames));
        }
        if (animations.Count == 0) throw new FormatException("No animations found.");
        return new GodotSpriteFrames(regions, animations);
    }

    private static float F(Match m, string group) => ParseFloat(m.Groups[group].Value);

    private static float ParseFloat(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
}
