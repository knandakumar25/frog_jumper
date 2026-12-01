using System.Text.RegularExpressions;

/// <summary>
/// Checks <see cref="GodotSpriteFramesParser"/> against the eight real Godot SpriteFrames files, using
/// counts taken from the raw text with simple string searches (an independent method), plus a few
/// hand-written cases for the error paths. UNITY PORT TEST (Phase 4, new).
/// </summary>
[TestFixture]
public class SpriteFramesParserTests
{
    private static string[] TresFiles() =>
        Directory.GetFiles(Path.Combine(GodotReference.Root, "assets", "characters", "rendered"), "*.tres")
            .OrderBy(p => p, StringComparer.Ordinal).ToArray();

    /// <summary>There are eight SpriteFrames files: six 48-slice operatives and two 8-slice enemies.</summary>
    [Test]
    public void EightSpriteFramesFilesExist()
    {
        Assert.That(TresFiles().Select(Path.GetFileNameWithoutExtension),
            Is.EquivalentTo(new[] { "apex_titan", "cyber_shogun", "heavy", "mirage_blade", "oceanus", "phoenicia", "surya_prime", "vanguard" }));
    }

    /// <summary>Slice, animation and frame counts equal the raw counts in the file text.</summary>
    [Test]
    public void ParsedCountsMatchTheRawText()
    {
        foreach (string file in TresFiles())
        {
            string text = File.ReadAllText(file);
            var parsed = GodotSpriteFramesParser.Parse(text);
            string name = Path.GetFileName(file);
            Assert.That(parsed.Regions.Count, Is.EqualTo(Regex.Matches(text, @"\[sub_resource ").Count), name + " slices");
            Assert.That(parsed.Animations.Count, Is.EqualTo(Regex.Matches(text, @"""name"":&""").Count), name + " animations");
            Assert.That(parsed.Animations.Sum(a => a.Frames.Count), Is.EqualTo(Regex.Matches(text, @"""texture"":SubResource").Count), name + " frames");
            Assert.That(parsed.Regions.Select(r => r.Id), Is.Unique, name + " slice ids");
        }
    }

    /// <summary>Cyber Shogun's animation table is exactly the one in docs/ART_REGENERATION.md (speeds, loops, 8 frames each).</summary>
    [Test]
    public void CyberShogunAnimationsMatchTheDocumentedTable()
    {
        var parsed = GodotSpriteFramesParser.Parse(File.ReadAllText(Path.Combine(GodotReference.Root, "assets", "characters", "rendered", "cyber_shogun.tres")));
        var table = parsed.Animations.ToDictionary(a => a.Name);
        (string name, float speed, bool loop)[] expected =
        {
            ("idle", 8f, true), ("default", 8f, true), ("finished", 8f, true), ("running", 12f, true),
            ("jumping", 12f, true), ("falling", 12f, true), ("double_jump", 12f, true), ("blade_dash", 56f, false),
            ("sword_attack", 32f, false), ("karate_attack", 26.666667f, false), ("hit", 8f, false),
        };
        Assert.That(table.Keys, Is.EquivalentTo(expected.Select(e => e.name)));
        foreach (var (name, speed, loop) in expected)
        {
            Assert.That(table[name].Speed, Is.EqualTo(speed).Within(1e-5f), name + " speed");
            Assert.That(table[name].Loop, Is.EqualTo(loop), name + " loop");
            Assert.That(table[name].Frames.Count, Is.EqualTo(8), name + " frames");
            Assert.That(table[name].Frames.Select(f => f.Duration), Is.All.EqualTo(1f), name + " duration");
        }
        // Slice grid: six rows of eight 256 px cells.
        var r = parsed.Regions.First(x => x.Id == "running_1");
        Assert.That((r.X, r.Y, r.Width, r.Height), Is.EqualTo((256f, 256f, 256f, 256f)));
    }

    /// <summary>A file that is not a SpriteFrames resource, or that names a missing slice, fails loudly.</summary>
    [Test]
    public void BadInputThrows()
    {
        Assert.Throws<FormatException>(() => GodotSpriteFramesParser.Parse("[gd_resource type=\"Theme\" format=3]\n[resource]\n"));
        const string danglingFrame = "[gd_resource type=\"SpriteFrames\" format=3]\n[ext_resource type=\"Texture2D\" path=\"res://a.png\" id=\"1\"]\n" +
            "[sub_resource type=\"AtlasTexture\" id=\"a_0\"]\natlas = ExtResource(\"1\")\nregion = Rect2(0, 0, 8, 8)\n" +
            "[resource]\nanimations = [{\"frames\":[{\"duration\":1.0,\"texture\":SubResource(\"missing\")}],\"loop\":true,\"name\":&\"x\",\"speed\":5.0}]\n";
        Assert.Throws<FormatException>(() => GodotSpriteFramesParser.Parse(danglingFrame));
        Assert.Throws<ArgumentNullException>(() => GodotSpriteFramesParser.Parse(null!));
    }
}
