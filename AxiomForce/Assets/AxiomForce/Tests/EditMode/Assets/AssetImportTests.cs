using System.Buffers.Binary;
using System.Text.Json;
using System.Text.RegularExpressions;
using AxiomForce;
using AxiomForce.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 4 gate: every shipped Godot asset is in Unity at the same path and size, imports with the
/// Godot rules, and can be found by its <c>res://</c> path. Reads the Godot checkout (via
/// <see cref="GodotReference"/>) only to compare; the Unity copy under <c>Resources/assets</c> is what is
/// tested. UNITY PORT TEST (Phase 4, new).
/// </summary>
[TestFixture]
public class AssetImportTests
{
    /// <summary>Extensions the copy script takes; must match <c>parity/tools/Copy-GodotAssets.ps1</c>.</summary>
    private static readonly string[] Included = { ".png", ".mp3", ".ogg", ".wav", ".ttf", ".otf", ".json", ".csv", ".txt", ".md" };

    /// <summary>Tooling output that has an included extension but is not an asset.</summary>
    private static readonly string[] SkippedNames = { "translate_progress.log", "translate_all.js" };

    private static string GodotAssets => Path.Combine(GodotReference.Root, "assets");
    private static string UnityAssets => Path.GetFullPath(Path.Combine(Application.dataPath, "AxiomForce", "Resources", "assets"));
    private static string RepoDocs => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs"));
    private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    /// <summary>Relative paths (forward slashes) of every Godot file the copy script takes.</summary>
    private static List<string> SourceFiles() =>
        Directory.EnumerateFiles(GodotAssets, "*", SearchOption.AllDirectories)
            .Where(f => Included.Contains(Path.GetExtension(f).ToLowerInvariant()) && !SkippedNames.Contains(Path.GetFileName(f)))
            .Select(f => f.Substring(GodotAssets.Length + 1).Replace('\\', '/'))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();

    /// <summary>Reads width and height from a PNG header (IHDR holds them big-endian at bytes 16 to 23).</summary>
    private static (int w, int h) PngSize(string file)
    {
        byte[] header = new byte[24];
        using (var s = File.OpenRead(file)) TestCompat.ReadExactly(s, header);
        return (BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }

    /// <summary>Every source file is in the Unity copy, byte for byte, and nothing else is there.</summary>
    [Test]
    public void CopyIsIdenticalToTheGodotAssets()
    {
        var source = SourceFiles();
        Assert.That(source.Count, Is.GreaterThan(800), "Godot asset count looks wrong");
        var differing = source.Where(p => !File.Exists(Path.Combine(UnityAssets, p)) ||
            !File.ReadAllBytes(Path.Combine(UnityAssets, p)).SequenceEqual(File.ReadAllBytes(Path.Combine(GodotAssets, p)))).ToList();
        Assert.That(differing, Is.Empty, "missing or different in Unity");

        var extras = Directory.EnumerateFiles(UnityAssets, "*", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith(".meta") && !f.EndsWith(".asset"))
            .Select(f => f.Substring(UnityAssets.Length + 1).Replace('\\', '/'))
            .Except(source).ToList();
        Assert.That(extras, Is.Empty, "files in Unity that Godot does not have");
    }

    /// <summary>The path index lists every copied file, plus each converted SpriteFrames file as its Godot <c>.tres</c> path, and is up to date.</summary>
    [Test]
    public void PathIndexListsEveryAssetAndIsCurrent()
    {
        GodotRes.Invalidate();
        var expected = SourceFiles().Select(p => "res://assets/" + p)
            .Concat(Directory.GetFiles(Path.Combine(GodotAssets, "characters", "rendered"), "*.tres").Select(f => "res://assets/characters/rendered/" + Path.GetFileName(f)))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();
        Assert.That(GodotRes.Paths.OrderBy(p => p, StringComparer.Ordinal).ToList(), Is.EqualTo(expected), "AssetIndex.txt");
        Assert.That(AssetIndexBuilder.CollectPaths(), Is.EqualTo(expected), "files on disk");
    }

    /// <summary>Unity imported each file as the right kind of asset.</summary>
    [Test]
    public void EveryFileImportsAsTheRightType()
    {
        var wrong = new List<string>();
        foreach (string p in SourceFiles())
        {
            string ext = Path.GetExtension(p).ToLowerInvariant();
            Type expected = ext switch
            {
                ".png" => typeof(Texture2D),
                ".mp3" or ".ogg" or ".wav" => typeof(AudioClip),
                ".ttf" or ".otf" => typeof(Font),
                _ => typeof(TextAsset),
            };
            Type? actual = AssetDatabase.GetMainAssetTypeAtPath(GodotAssetImport.ResourcesAssetsRoot + p);
            if (actual != expected) wrong.Add($"{p}: {actual?.Name ?? "none"} (expected {expected.Name})");
        }
        Assert.That(wrong, Is.Empty);
    }

    /// <summary>
    /// Every image keeps its source pixel size: the importer reads the same size as the PNG header, never
    /// scales, allows at least that size, and uses the rules in <see cref="GodotAssetImport"/>.
    /// </summary>
    [Test]
    public void EveryImageKeepsItsSizeAndTheGodotImportRules()
    {
        var problems = new List<string>();
        int checkedCount = 0;
        foreach (string p in SourceFiles().Where(p => p.EndsWith(".png")))
        {
            string assetPath = GodotAssetImport.ResourcesAssetsRoot + p;
            var imp = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            var (w, h) = PngSize(Path.Combine(GodotAssets, p));
            imp.GetSourceTextureWidthAndHeight(out int sw, out int sh);
            var platform = imp.GetDefaultPlatformTextureSettings();
            bool sliced = imp.userData == GodotAssetImport.SlicedMarker;
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);

            if ((sw, sh) != (w, h)) problems.Add($"{p}: source {sw}x{sh} != png {w}x{h}");
            if (platform.maxTextureSize < Math.Max(w, h)) problems.Add($"{p}: max size {platform.maxTextureSize} < {Math.Max(w, h)}");
            if (imp.npotScale != TextureImporterNPOTScale.None) problems.Add($"{p}: npotScale {imp.npotScale}");
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) problems.Add($"{p}: compressed");
            bool glyph = GodotAssetImport.IsInputGlyph(p);
            if (imp.mipmapEnabled != glyph) problems.Add($"{p}: mipmaps {imp.mipmapEnabled}, expected {glyph}");
            if (!imp.alphaIsTransparency) problems.Add($"{p}: alphaIsTransparency off");
            if (imp.spritePixelsPerUnit != 100f) problems.Add($"{p}: ppu {imp.spritePixelsPerUnit}");
            if (imp.textureType != TextureImporterType.Sprite) problems.Add($"{p}: type {imp.textureType}");
            if (imp.spriteImportMode != (sliced ? SpriteImportMode.Multiple : SpriteImportMode.Single)) problems.Add($"{p}: sprite mode {imp.spriteImportMode}");
            if (s.spriteMeshType != SpriteMeshType.FullRect) problems.Add($"{p}: mesh {s.spriteMeshType}");
            var expectedFilter = glyph ? FilterMode.Trilinear :
                GodotAssetImport.PointFilteredPaths.Contains(p.ToLowerInvariant()) ? FilterMode.Point : FilterMode.Bilinear;
            if (imp.filterMode != expectedFilter) problems.Add($"{p}: filter {imp.filterMode}");
            checkedCount++;
        }
        Assert.That(checkedCount, Is.EqualTo(449), "PNG count");
        Assert.That(problems, Is.Empty);
    }

    /// <summary>The six images wider or taller than 2048 px load at their full size (Unity's default cap would shrink them).</summary>
    [Test]
    public void ImagesLargerThan2048LoadAtFullSize()
    {
        var big = SourceFiles().Where(p => p.EndsWith(".png")).Select(p => (p, size: PngSize(Path.Combine(GodotAssets, p))))
            .Where(x => Math.Max(x.size.w, x.size.h) > 2048).ToList();
        Assert.That(big.Count, Is.EqualTo(5));
        foreach (var (p, size) in big)
        {
            var tex = GodotRes.Load<Texture2D>("res://assets/" + p);
            Assert.That(tex, Is.Not.Null, p);
            Assert.That((tex!.width, tex.height), Is.EqualTo(size), p);
            Resources.UnloadAsset(tex);
        }
    }

    /// <summary>All images listed in <c>docs/art_regeneration.json</c> that exist on disk have the listed size in the Unity copy.</summary>
    [Test]
    public void ArtManifestSizesMatchTheUnityCopy()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoDocs, "art_regeneration.json")));
        var entries = doc.RootElement.GetProperty("groups").EnumerateArray()
            .SelectMany(g => g.GetProperty("images").EnumerateArray())
            .Select(i => (path: i.GetProperty("path").GetString()!, w: i.GetProperty("width").GetInt32(), h: i.GetProperty("height").GetInt32()))
            .Where(e => e.path.StartsWith("assets/") && e.path.EndsWith(".png") && File.Exists(Path.Combine(GodotReference.Root, e.path))).ToList();
        // 324 listed images exist on disk: 323 PNGs and the application icon (.ico, copied in Phase 15).
        Assert.That(entries.Count, Is.EqualTo(323));
        var mismatches = new List<string>();
        foreach (var (path, w, h) in entries)
        {
            string copy = Path.Combine(UnityAssets, path.Substring("assets/".Length));
            if (!File.Exists(copy)) { mismatches.Add(path + ": no Unity copy"); continue; }
            if (PngSize(copy) != (w, h)) mismatches.Add($"{path}: {PngSize(copy)} != {w}x{h}");
        }
        Assert.That(mismatches, Is.Empty);
    }

    /// <summary>The carried-over docs and SpriteCook manifest are identical in content to the Godot files, and every Unity copy matches its recorded sha12.</summary>
    [Test]
    public void SpriteCookManifestMatchesTheUnityCopies()
    {
        foreach (string rel in new[] { "spritecook-assets.json", "docs/ART_REGENERATION.md", "docs/art_regeneration.json" })
        {
            string a = File.ReadAllText(Path.Combine(RepoRoot, rel)).Replace("\r\n", "\n");
            string b = File.ReadAllText(Path.Combine(GodotReference.Root, rel)).Replace("\r\n", "\n");
            Assert.That(a, Is.EqualTo(b), rel + " differs from the Godot copy");
        }
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "spritecook-assets.json")));
        var files = doc.RootElement.GetProperty("files").EnumerateArray()
            .Select(f => (path: f.GetProperty("path").GetString()!, sha12: f.GetProperty("sha12").GetString()!)).ToList();
        Assert.That(files.Count, Is.EqualTo(324));
        var bad = new List<string>();
        foreach (var (path, sha12) in files)
        {
            string copy = Path.Combine(UnityAssets, path.Substring("assets/".Length));
            if (!File.Exists(copy)) { if (!path.EndsWith(".ico")) bad.Add(path + ": missing"); continue; }   // the .ico belongs to Phase 15
            string actual = TestCompat.ToHexStringLower(TestCompat.Sha256(File.ReadAllBytes(copy))).Substring(0, 12);
            if (actual != sha12) bad.Add($"{path}: {actual} != {sha12}");
        }
        Assert.That(bad, Is.Empty);
    }

    /// <summary>Each SpriteFrames file converts to a <see cref="SpriteFramesData"/> with the same animations, speeds, loops, frames and slice rectangles.</summary>
    [Test]
    public void SpriteFramesMatchTheGodotFiles()
    {
        string dir = Path.Combine(GodotAssets, "characters", "rendered");
        int total = 0;
        foreach (string tres in Directory.GetFiles(dir, "*.tres").OrderBy(p => p, StringComparer.Ordinal))
        {
            string res = "res://assets/characters/rendered/" + Path.GetFileName(tres);
            var parsed = GodotSpriteFramesParser.Parse(File.ReadAllText(tres));
            var data = GodotRes.Load<SpriteFramesData>(res);
            Assert.That(data, Is.Not.Null, res);
            Assert.That(data!.sourceResPath, Is.EqualTo(res));
            Assert.That(data.animations.Select(a => a.name), Is.EqualTo(parsed.Animations.Select(a => a.Name)), res + " animation names");
            var regions = parsed.Regions.ToDictionary(r => r.Id);
            for (int i = 0; i < parsed.Animations.Count; i++)
            {
                var want = parsed.Animations[i]; var got = data.animations[i];
                Assert.That(got.speed, Is.EqualTo(want.Speed), $"{res} {want.Name} speed");
                Assert.That(got.loop, Is.EqualTo(want.Loop), $"{res} {want.Name} loop");
                Assert.That(got.frames.Count, Is.EqualTo(want.Frames.Count), $"{res} {want.Name} frame count");
                for (int f = 0; f < want.Frames.Count; f++)
                {
                    var region = regions[want.Frames[f].RegionId];
                    var sprite = got.frames[f].sprite;
                    Assert.That(sprite, Is.Not.Null, $"{res} {want.Name}[{f}]");
                    Assert.That(got.frames[f].duration, Is.EqualTo(want.Frames[f].Duration));
                    Assert.That(sprite!.name, Is.EqualTo(region.Id));
                    // Godot's rectangle starts at the top left; Unity's at the bottom left.
                    Assert.That(sprite.rect, Is.EqualTo(new Rect(region.X, sprite.texture.height - region.Y - region.Height, region.Width, region.Height)), $"{res} {region.Id} rect");
                    Assert.That(sprite.pivot, Is.EqualTo(new Vector2(region.Width / 2f, region.Height / 2f)), "centre pivot");
                    Assert.That(sprite.pixelsPerUnit, Is.EqualTo(100f));
                    total++;
                }
            }
        }
        Assert.That(total, Is.GreaterThan(500));
    }

    /// <summary>The same Cyber Shogun sprite is shared by the animations that reuse a frame (idle, default, finished, hit).</summary>
    [Test]
    public void ReusedFramesShareOneSprite()
    {
        var d = GodotRes.Load<SpriteFramesData>("res://assets/characters/rendered/cyber_shogun.tres")!;
        Assert.That(d.Find("hit")!.frames[3].sprite, Is.SameAs(d.Find("idle")!.frames[3].sprite));
        Assert.That(d.Find("falling")!.frames[0].sprite, Is.SameAs(d.Find("jumping")!.frames[0].sprite));
    }

    /// <summary>
    /// Every plain <c>res://assets/...</c> string in the Godot game's own scripts (C# and GDScript) that names
    /// a file Godot has, of a kind the copy takes, resolves through <see cref="GodotRes"/>. This is the
    /// end-to-end check that the paths the game already contains work against the Unity layout. Paths built
    /// at run time (with <c>{...}</c> or ending in a folder) are not literals and are skipped.
    /// </summary>
    [Test]
    public void EveryPlainPathInTheGodotScriptsResolves()
    {
        var literals = new SortedSet<string>(StringComparer.Ordinal);
        string scripts = Path.Combine(GodotReference.Root, "scripts");
        foreach (string file in Directory.EnumerateFiles(scripts, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".cs") || f.EndsWith(".gd")))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"(res://assets/[^\"{}]+)\""))
                if (!m.Groups[1].Value.EndsWith("/")) literals.Add(m.Groups[1].Value);
        Assert.That(literals.Count, Is.GreaterThan(60), "expected many path literals in the Godot scripts (89 when written)");

        bool Copied(string p) => Included.Contains(Path.GetExtension(p).ToLowerInvariant())
            || (p.StartsWith("res://assets/characters/rendered/") && p.EndsWith(".tres"));
        var onGodotDisk = literals.Where(p => File.Exists(Path.Combine(GodotReference.Root, p.Substring("res://".Length))) && Copied(p)).ToList();
        Assert.That(onGodotDisk.Count, Is.GreaterThan(30), "literals that name copied files");
        var unresolved = onGodotDisk.Where(p => !GodotRes.Exists(p)).ToList();
        Assert.That(unresolved, Is.Empty, "paths that exist in Godot but do not resolve in Unity");
    }

    /// <summary><see cref="GodotRes"/> returns the right type for each kind of asset and null for the wrong type or an unknown path.</summary>
    [Test]
    public void GodotResLoadsEachKindOfAsset()
    {
        Assert.That(GodotRes.Exists("res://assets/images/level1/ghost_gridlock.png"), Is.True);
        Assert.That(GodotRes.Exists("res://assets/images/level1/does_not_exist.png"), Is.False);
        Assert.That(GodotRes.Exists("assets/images/level1/ghost_gridlock.png"), Is.False, "needs the res:// prefix");
        Assert.That(GodotRes.Exists("res://assets/IMAGES/level1/ghost_gridlock.png"), Is.False, "case sensitive, like a Godot export");

        Assert.That(GodotRes.Load<Sprite>("res://assets/images/level1/ghost_gridlock.png"), Is.Not.Null);
        Assert.That(GodotRes.Load<Texture2D>("res://assets/images/level1/ghost_gridlock.png"), Is.Not.Null);
        Assert.That(GodotRes.Load<AudioClip>("res://assets/images/level1/ghost_gridlock.png"), Is.Null, "wrong type");
        Assert.That(GodotRes.Load<Texture2D>("res://assets/nope.png"), Is.Null);
        Assert.That(GodotRes.Load<AudioClip>("res://assets/audio/sfx/blade_clash.wav"), Is.Not.Null);
        Assert.That(GodotRes.Load<AudioClip>("res://assets/music/Dystopian_Dawn_FULL_SONG_MusicGPT (2).mp3"), Is.Not.Null, "name with space and parentheses");
        Assert.That(GodotRes.Load<Font>("res://assets/fonts/Cairo.ttf"), Is.Not.Null);
        Assert.That(GodotRes.LoadText("res://assets/translations/Translations - Sheet1.csv"), Does.Contain(","));
        Assert.That(GodotRes.LoadText("res://assets/nope.json"), Is.Null);

        Assert.That(GodotRes.ToResourcesPath("res://assets/a/b.png"), Is.EqualTo("assets/a/b"));
        Assert.That(GodotRes.ToResourcesPath("res://assets/a.b/c.d.png"), Is.EqualTo("assets/a.b/c.d"));
        Assert.That(GodotRes.ToResourcesPath("res://assets/a.b/noext"), Is.EqualTo("assets/a.b/noext"));
        Assert.Throws<ArgumentException>(() => GodotRes.ToResourcesPath("assets/a.png"));
    }

    /// <summary>Every font has a dynamic TMP asset, and the locale selector font has Godot's fallback chain in Godot's order.</summary>
    [Test]
    public void FontAssetsExistAndLocaleSelectorChainMatchesGodot()
    {
        var fonts = SourceFiles().Where(p => p.StartsWith("fonts/") && (p.EndsWith(".ttf") || p.EndsWith(".otf"))).ToList();
        Assert.That(fonts.Count, Is.EqualTo(21));
        foreach (string f in fonts)
        {
            var asset = Resources.Load<TMP_FontAsset>("assets/fonts/" + Path.GetFileNameWithoutExtension(f) + " SDF");
            Assert.That(asset, Is.Not.Null, f);
            Assert.That(asset!.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Dynamic), f);
        }
        var selector = Resources.Load<TMP_FontAsset>("assets/fonts/LocaleSelectorFont SDF");
        Assert.That(selector, Is.Not.Null);
        Assert.That(selector!.fallbackFontAssetTable.Select(a => a.name),
            Is.EqualTo(GodotFontAssets.LocaleSelectorChain.fallbacks.Select(n => Path.GetFileNameWithoutExtension(n) + " SDF")));

        // The chain in code must equal the chain in Godot's own file.
        string tres = File.ReadAllText(Path.Combine(GodotAssets, "fonts", "LocaleSelectorFont.tres"));
        var ids = Regex.Matches(tres, @"path=""res://assets/fonts/([^""]+)"" id=""(\d+)""").Cast<Match>().ToDictionary(m => m.Groups[2].Value, m => m.Groups[1].Value);
        Assert.That(ids[Regex.Match(tres, @"base_font = ExtResource\(""(\d+)""\)").Groups[1].Value], Is.EqualTo(GodotFontAssets.LocaleSelectorChain.baseFont));
        var godotChain = Regex.Matches(Regex.Match(tres, @"fallbacks = Array\[Font\]\(\[(.*?)\]\)").Groups[1].Value, @"ExtResource\(""(\d+)""\)")
            .Cast<Match>().Select(m => ids[m.Groups[1].Value]).ToList();
        Assert.That(godotChain, Is.EqualTo(GodotFontAssets.LocaleSelectorChain.fallbacks));
    }
}
