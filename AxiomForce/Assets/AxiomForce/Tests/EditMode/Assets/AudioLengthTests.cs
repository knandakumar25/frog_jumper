using System.Text.Json;
using AxiomForce;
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
/// drops them. That is 26 to 75 ms of extra silence, mostly before the speech starts. It is pinned by
/// <see cref="TaggedMp3ClipsAreLongerByTheTagFramePlusPadding"/> and must be trimmed by Phase 5's audio
/// player; see docs/PHASE4_IMPORT_NOTES.md.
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

    /// <summary>
    /// Reads an MP3's sample rate and whether the first frame is an Xing/Info tag frame (a VBR header,
    /// not audio). Returns (sampleRate, tagged, samplesPerFrame): 1152 for MPEG-1, 576 for MPEG-2 and 2.5.
    /// </summary>
    private static (int sampleRate, bool tagged, int samplesPerFrame) Mp3Header(string file)
    {
        byte[] b = File.ReadAllBytes(file);
        int i = 0;
        if (b.Length > 10 && b[0] == 'I' && b[1] == 'D' && b[2] == '3')   // skip an ID3v2 tag
            i = 10 + ((b[6] << 21) | (b[7] << 14) | (b[8] << 7) | b[9]);
        while (i < b.Length - 4 && !(b[i] == 0xFF && (b[i + 1] & 0xE0) == 0xE0)) i++;
        int version = (b[i + 1] >> 3) & 3, rate = (b[i + 2] >> 2) & 3;
        int[] table = version == 3 ? new[] { 44100, 48000, 32000 } : version == 2 ? new[] { 22050, 24000, 16000 } : new[] { 11025, 12000, 8000 };
        string window = System.Text.Encoding.ASCII.GetString(b, i + 4, Math.Min(48, b.Length - i - 4));
        return (table[rate], window.Contains("Xing") || window.Contains("Info"), version == 3 ? 1152 : 576);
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
            if (Mp3Header(Path.Combine(GodotReference.Root, path)).tagged) continue;
            n++;
            double diffMs = (UnityLength(path) - godot) * 1000.0;
            if (Math.Abs(diffMs) > 1.0) bad.Add($"{path}: {diffMs:F3} ms");
        }
        Assert.That(n, Is.EqualTo(154));
        Assert.That(bad, Is.Empty);
    }

    /// <summary>
    /// KNOWN DEVIATION, pinned: the 66 tagged MP3 clips are longer in Unity than in Godot by at least the
    /// tag frame (1152 samples) and by less than 100 ms. This test records the size of the problem so a
    /// change (a fix, or a different Editor decoder) is noticed; it does not accept the deviation as final.
    /// Phase 5 must make playback start and end where Godot's does.
    /// </summary>
    [Test]
    public void TaggedMp3ClipsAreLongerByTheTagFramePlusPadding()
    {
        var wrong = new List<string>();
        int n = 0;
        foreach (var (path, godot) in GodotLengths().Where(kv => kv.Key.EndsWith(".mp3")))
        {
            var (rate, tagged, samplesPerFrame) = Mp3Header(Path.Combine(GodotReference.Root, path));
            if (!tagged) continue;
            n++;
            double extraMs = (UnityLength(path) - godot) * 1000.0;
            double tagFrameMs = (double)samplesPerFrame / rate * 1000.0;
            // At least the tag frame; 100 ms is far above the largest padding seen (about 75 ms).
            if (extraMs < tagFrameMs - 1.0 || extraMs > 100.0) wrong.Add($"{path}: extra {extraMs:F3} ms (tag frame {tagFrameMs:F3} ms)");
        }
        Assert.That(n, Is.EqualTo(66));
        Assert.That(wrong, Is.Empty);
    }
}
