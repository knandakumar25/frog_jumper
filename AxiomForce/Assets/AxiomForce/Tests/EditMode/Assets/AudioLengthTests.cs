using System.Text.Json;
using AxiomForce;
using AxiomForce.Compat;
using UnityEngine;

/// <summary>
/// Each clip's decoded length against the recorded reference length (<c>Tests/Fixtures/audio_lengths.json</c>).
/// </summary>
/// <remarks>
/// OGG, WAV and untagged MP3 files match exactly. Unity keeps the silent tag frame, encoder delay and padding
/// of MP3 files that carry an Xing/Info tag, so playback trims them from a generated table.
/// </remarks>
[TestFixture]
public class AudioLengthTests
{
    /// <summary>The original's length in seconds for each audio file, keyed by <c>assets/...</c> path.</summary>
    private static Dictionary<string, double> ReferenceLengths()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(ProjectFiles.Fixture("audio_lengths.json")));
        return doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
    }

    /// <summary>Unity's clip length in seconds: samples divided by the sample rate, which is exact (no float rounding of AudioClip.length).</summary>
    private static double UnityLength(string assetPath)
    {
        var clip = AssetPaths.Load<AudioClip>("app://" + assetPath);
        Assert.That(clip, Is.Not.Null, assetPath);
        return (double)clip!.samples / clip.frequency;
    }

    /// <summary>All 311 the original audio files have a Unity clip and an original reference length.</summary>
    [Test]
    public void EveryAudioFileHasAReferenceLengthAndAClip()
    {
        var lengths = ReferenceLengths();
        Assert.That(lengths.Count, Is.EqualTo(311));
        Assert.That(lengths.Values, Is.All.GreaterThan(0.0));
        foreach (string path in lengths.Keys) Assert.That(AssetPaths.Exists("app://" + path), Is.True, path);
    }

    /// <summary>OGG and WAV clips are the same length as in the original, within 1 ms (they are in fact identical).</summary>
    [Test]
    public void OggAndWavLengthsMatchReferenceWithinOneMillisecond()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var (path, expected) in ReferenceLengths().Where(kv => kv.Key.EndsWith(".ogg") || kv.Key.EndsWith(".wav")))
        {
            n++;
            double diffMs = (UnityLength(path) - expected) * 1000.0;
            if (Math.Abs(diffMs) > 1.0) bad.Add($"{path}: {diffMs:F3} ms");
        }
        Assert.That(n, Is.EqualTo(91));
        Assert.That(bad, Is.Empty);
    }

    /// <summary>MP3 clips without an Xing/Info tag match the original within 1 ms.</summary>
    [Test]
    public void UntaggedMp3LengthsMatchReferenceWithinOneMillisecond()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var (path, expected) in ReferenceLengths().Where(kv => kv.Key.EndsWith(".mp3")))
        {
            if (AxMp3Gapless.TryGetTrim(File.ReadAllBytes(Path.Combine(ProjectFiles.Resources, path)), out _)) continue;
            n++;
            double diffMs = (UnityLength(path) - expected) * 1000.0;
            if (Math.Abs(diffMs) > 1.0) bad.Add($"{path}: {diffMs:F3} ms");
        }
        Assert.That(n, Is.EqualTo(154));
        Assert.That(bad, Is.Empty);
    }

    /// <summary>
    /// Phase 5f gate for the 66 tagged MP3 clips: the trim table has exactly one entry per tagged file, and
    /// each entry plays exactly the original's length (within half a sample of the reference seconds) from a start
    /// that lies inside the Unity clip, whose length is every frame including the tag frame.
    /// Replaces the Phase 4 test that pinned the extra 26 to 75 ms.
    /// </summary>
    [Test]
    public void TaggedMp3TrimTablePlaysExactlyReferencesLength()
    {
        AxAudioTrim.Invalidate();
        var table = AxAudioTrim.Entries;
        var wrong = new List<string>();
        int n = 0;
        foreach (var (path, expected) in ReferenceLengths().Where(kv => kv.Key.EndsWith(".mp3")))
        {
            if (!AxMp3Gapless.TryGetTrim(File.ReadAllBytes(Path.Combine(ProjectFiles.Resources, path)), out var trim)) continue;
            n++;
            var clip = AssetPaths.Load<AudioClip>("app://" + path)!;
            if (!AxAudioTrim.TryGet("app://" + path, out int start, out int count)) { wrong.Add($"{path}: no table entry"); continue; }
            if (start != trim.StartSample || count != trim.SampleCount) wrong.Add($"{path}: table {start}/{count}, parser {trim.StartSample}/{trim.SampleCount}");
            if (clip.frequency != trim.SampleRate) wrong.Add($"{path}: rate {clip.frequency} vs {trim.SampleRate}");
            if (clip.samples != trim.TotalFrames * trim.SamplesPerFrame) wrong.Add($"{path}: clip {clip.samples} samples, frames x spf {trim.TotalFrames * trim.SamplesPerFrame}");
            if (start + count > clip.samples) wrong.Add($"{path}: window {start}+{count} past clip end {clip.samples}");
            double offBy = count - expected * trim.SampleRate;
            if (Math.Abs(offBy) >= 0.5) wrong.Add($"{path}: count {count} is {offBy:F3} samples from the reference {expected} s");
        }
        Assert.That(n, Is.EqualTo(66));
        Assert.That(table.Count, Is.EqualTo(66), "the table lists only tagged files");
        Assert.That(wrong, Is.Empty);
    }

    /// <summary>
    /// The trim start is the tag frame plus the encoder delay plus the 529-sample decoder delay; measured
    /// against the original's waveform for <c>audio/english/m03.fragment3.mp3</c> (2,257 samples later than an
    /// untagged clip's alignment; docs/PHASE5_NOTES.md, 5f).
    /// </summary>
    [Test]
    public void TrimStartForAMeasuredClipIsTagFramePlusDelayPlusDecoderDelay()
    {
        Assert.That(AxAudioTrim.TryGet("app://assets/audio/english/m03.fragment3.mp3", out int start, out _), Is.True);
        Assert.That(start, Is.EqualTo(1152 + 576 + 529));
    }

    /// <summary>The table text format round-trips: path, start and count separated by tabs; blank lines and CRs ignored.</summary>
    [Test]
    public void TrimTableParsesTabSeparatedLines()
    {
        var t = AxAudioTrim.Parse("app://assets/a.mp3\t2257\t1000\r\n\napp://assets/b c.mp3\t1\t2\n");
        Assert.That(t.Count, Is.EqualTo(2));
        Assert.That(t["app://assets/a.mp3"], Is.EqualTo((2257, 1000)));
        Assert.That(t["app://assets/b c.mp3"], Is.EqualTo((1, 2)));
        Assert.Throws<FormatException>(() => AxAudioTrim.Parse("app://x.mp3\t1\n"));
    }
}
