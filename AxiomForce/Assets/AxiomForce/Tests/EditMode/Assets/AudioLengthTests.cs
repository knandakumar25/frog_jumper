using System.Text.Json;
using AxiomForce;
using AxiomForce.GodotCompat;
using UnityEngine;

/// <summary>
/// Phase 4 audio gate: each clip's length in Unity against the length Godot itself reports
/// (<c>parity/reference/audio_lengths_godot.json</c>, written by <c>parity/tools/Measure-GodotAudioLengths.ps1</c>
/// with Godot 4.7.2). UNITY PORT TEST (Phase 4, new).
/// </summary>
/// <remarks>
/// Result when written: OGG (82) and WAV (9) match to 0.000 ms. MP3 files without an Xing/Info tag (154)
/// match too. The 66 MP3 files that carry an Xing/Info tag are longer in Unity: Unity decodes the tag
/// frame as 1152 samples of silence and keeps the encoder delay and padding, while Godot (minimp3)
/// drops them. That is 26 to 75 ms of extra silence, mostly before the speech starts. Phase 5f trims it in
/// playback from a generated table (<see cref="GodotAudioTrim"/>); <see cref="TaggedMp3TrimTablePlaysExactlyGodotsLength"/>
/// checks every entry against Godot. See docs/PHASE4_IMPORT_NOTES.md and docs/PHASE5_NOTES.md (5f).
/// </remarks>
[TestFixture]
public class AudioLengthTests
{
    private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    /// <summary>Godot's length in seconds for each audio file, keyed by <c>assets/...</c> path.</summary>
    private static Dictionary<string, double> GodotLengths()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "parity", "reference", "audio_lengths_godot.json")));
        return doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
    }

    /// <summary>Unity's clip length in seconds: samples divided by the sample rate, which is exact (no float rounding of AudioClip.length).</summary>
    private static double UnityLength(string assetPath)
    {
        var clip = GodotRes.Load<AudioClip>("res://" + assetPath);
        Assert.That(clip, Is.Not.Null, assetPath);
        return (double)clip!.samples / clip.frequency;
    }

    /// <summary>All 311 Godot audio files have a Unity clip and a Godot reference length.</summary>
    [Test]
    public void EveryAudioFileHasAReferenceLengthAndAClip()
    {
        var lengths = GodotLengths();
        Assert.That(lengths.Count, Is.EqualTo(311));
        Assert.That(lengths.Values, Is.All.GreaterThan(0.0));
        foreach (string path in lengths.Keys) Assert.That(GodotRes.Exists("res://" + path), Is.True, path);
    }

    /// <summary>OGG and WAV clips are the same length as in Godot, within 1 ms (they are in fact identical).</summary>
    [Test]
    public void OggAndWavLengthsMatchGodotWithinOneMillisecond()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var (path, godot) in GodotLengths().Where(kv => kv.Key.EndsWith(".ogg") || kv.Key.EndsWith(".wav")))
        {
            n++;
            double diffMs = (UnityLength(path) - godot) * 1000.0;
            if (Math.Abs(diffMs) > 1.0) bad.Add($"{path}: {diffMs:F3} ms");
        }
        Assert.That(n, Is.EqualTo(91));
        Assert.That(bad, Is.Empty);
    }

    /// <summary>MP3 clips without an Xing/Info tag match Godot within 1 ms.</summary>
    [Test]
    public void UntaggedMp3LengthsMatchGodotWithinOneMillisecond()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var (path, godot) in GodotLengths().Where(kv => kv.Key.EndsWith(".mp3")))
        {
            if (GodotMp3Gapless.TryGetTrim(File.ReadAllBytes(Path.Combine(GodotReference.Root, path)), out _)) continue;
            n++;
            double diffMs = (UnityLength(path) - godot) * 1000.0;
            if (Math.Abs(diffMs) > 1.0) bad.Add($"{path}: {diffMs:F3} ms");
        }
        Assert.That(n, Is.EqualTo(154));
        Assert.That(bad, Is.Empty);
    }

    /// <summary>
    /// Phase 5f gate for the 66 tagged MP3 clips: the trim table has exactly one entry per tagged file, and
    /// each entry plays exactly Godot's length (within half a sample of the reference seconds) from a start
    /// that lies inside the Unity clip, whose length is every frame including the tag frame.
    /// Replaces the Phase 4 test that pinned the extra 26 to 75 ms.
    /// </summary>
    [Test]
    public void TaggedMp3TrimTablePlaysExactlyGodotsLength()
    {
        GodotAudioTrim.Invalidate();
        var table = GodotAudioTrim.Entries;
        var wrong = new List<string>();
        int n = 0;
        foreach (var (path, godot) in GodotLengths().Where(kv => kv.Key.EndsWith(".mp3")))
        {
            if (!GodotMp3Gapless.TryGetTrim(File.ReadAllBytes(Path.Combine(GodotReference.Root, path)), out var trim)) continue;
            n++;
            var clip = GodotRes.Load<AudioClip>("res://" + path)!;
            if (!GodotAudioTrim.TryGet("res://" + path, out int start, out int count)) { wrong.Add($"{path}: no table entry"); continue; }
            if (start != trim.StartSample || count != trim.SampleCount) wrong.Add($"{path}: table {start}/{count}, parser {trim.StartSample}/{trim.SampleCount}");
            if (clip.frequency != trim.SampleRate) wrong.Add($"{path}: rate {clip.frequency} vs {trim.SampleRate}");
            if (clip.samples != trim.TotalFrames * trim.SamplesPerFrame) wrong.Add($"{path}: clip {clip.samples} samples, frames x spf {trim.TotalFrames * trim.SamplesPerFrame}");
            if (start + count > clip.samples) wrong.Add($"{path}: window {start}+{count} past clip end {clip.samples}");
            double offBy = count - godot * trim.SampleRate;
            if (Math.Abs(offBy) >= 0.5) wrong.Add($"{path}: count {count} is {offBy:F3} samples from Godot's {godot} s");
        }
        Assert.That(n, Is.EqualTo(66));
        Assert.That(table.Count, Is.EqualTo(66), "the table lists only tagged files");
        Assert.That(wrong, Is.Empty);
    }

    /// <summary>
    /// The trim start is the tag frame plus the encoder delay plus the 529-sample decoder delay; measured
    /// against Godot's waveform for <c>audio/english/m03.fragment3.mp3</c> (2,257 samples later than an
    /// untagged clip's alignment; docs/PHASE5_NOTES.md, 5f).
    /// </summary>
    [Test]
    public void TrimStartForAMeasuredClipIsTagFramePlusDelayPlusDecoderDelay()
    {
        Assert.That(GodotAudioTrim.TryGet("res://assets/audio/english/m03.fragment3.mp3", out int start, out _), Is.True);
        Assert.That(start, Is.EqualTo(1152 + 576 + 529));
    }

    /// <summary>The table text format round-trips: path, start and count separated by tabs; blank lines and CRs ignored.</summary>
    [Test]
    public void TrimTableParsesTabSeparatedLines()
    {
        var t = GodotAudioTrim.Parse("res://assets/a.mp3\t2257\t1000\r\n\nres://assets/b c.mp3\t1\t2\n");
        Assert.That(t.Count, Is.EqualTo(2));
        Assert.That(t["res://assets/a.mp3"], Is.EqualTo((2257, 1000)));
        Assert.That(t["res://assets/b c.mp3"], Is.EqualTo((1, 2)));
        Assert.Throws<FormatException>(() => GodotAudioTrim.Parse("res://x.mp3\t1\n"));
    }
}
