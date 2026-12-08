using System;
using System.Collections.Generic;
using System.Text.Json;

/// <summary>
/// The engine-free half of <c>CampaignArtwork</c>: the squad's ids, names, colours and stage positions, the speaker
/// cues read from a cutscene's <c>cues.json</c>, the camera focus on the current speaker, and the size rules for the
/// civilian and boss plates. Port of the matching parts of <c>frog_jumper/scripts/ui/CampaignArtwork.cs</c> with the
/// same float arithmetic. UNITY PORT (Phase 5).
/// </summary>
public static class CampaignArtworkRules
{
    /// <summary>One subtitle cue: start and end in seconds and the speaker in upper case.</summary>
    public readonly struct Cue
    {
        /// <summary>Start, in seconds.</summary>
        public readonly float Start;
        /// <summary>End (exclusive), in seconds.</summary>
        public readonly float End;
        /// <summary>Speaker name, upper case ("" when absent).</summary>
        public readonly string Speaker;

        /// <summary>Creates a cue.</summary>
        public Cue(float start, float end, string speaker) { Start = start; End = end; Speaker = speaker; }
    }

    /// <summary>Operative ids, left to right on the stage.</summary>
    public static readonly string[] Ids = { "surya_prime", "oceanus", "cyber_shogun", "phoenicia", "mirage_blade", "apex_titan" };

    /// <summary>Speaker names matched against the start of a cue's speaker.</summary>
    public static readonly string[] Names = { "SURYA", "OCEANUS", "KAITO", "AURA", "MIRAGE", "TITAN" };

    /// <summary>Each operative's beacon colour as an HTML hex string.</summary>
    public static readonly string[] ColorHex = { "ffe29a", "66d9e8", "f87171", "f472b6", "34d399", "c084fc" };

    /// <summary>Each operative's stage x, in pixels.</summary>
    public static readonly float[] Positions = { 470, 665, 860, 1055, 1250, 1450 };

    /// <summary>Path of a cutscene's cue file: <paramref name="artPath"/> without trailing slashes, plus <c>/cues.json</c>.</summary>
    public static string CuesPath(string artPath) => artPath.TrimEnd('/') + "/cues.json";

    /// <summary>Resource folder of one later-campaign environment family.</summary>
    public static string FamilyPath(string family) => $"app://assets/environments/later_campaign/{family}/";

    /// <summary>Reads a <c>cues.json</c> array (<c>start</c>, <c>end</c>, <c>speaker</c> per entry).</summary>
    public static List<Cue> ParseCues(string json)
    {
        var cues = new List<Cue>();
        using var document = JsonDocument.Parse(json);
        foreach (var cue in document.RootElement.EnumerateArray())
            cues.Add(new Cue(cue.GetProperty("start").GetSingle(), cue.GetProperty("end").GetSingle(),
                cue.GetProperty("speaker").GetString()?.ToUpperInvariant() ?? ""));
        return cues;
    }

    /// <summary>The speaker at <paramref name="seconds"/> and how long their cue has run; ("", 0) between cues.</summary>
    public static (string Speaker, float Age) SpeakerAt(IReadOnlyList<Cue> cues, float seconds)
    {
        foreach (var cue in cues) if (seconds >= cue.Start && seconds < cue.End) return (cue.Speaker, seconds - cue.Start);
        return ("", 0);
    }

    /// <summary>Index of the operative whose name starts the speaker's name, or -1.</summary>
    public static int SpeakerIndex(string speaker) => Array.FindIndex(Names, name => speaker.StartsWith(name, StringComparison.Ordinal));

    /// <summary>The original's <c>Mathf.SmoothStep</c>.</summary>
    public static float SmoothStep(float from, float to, float weight)
    {
        // The original's IsEqualApprox: equal, or closer than 1e-6 relative to `from` (at least 1e-6 absolute).
        float tolerance = Math.Max(1e-6f * MathF.Abs(from), 1e-6f);
        if (from == to || MathF.Abs(from - to) < tolerance) return from;
        float x = Math.Clamp((weight - from) / (to - from), 0f, 1f);
        return x * x * (3 - 2 * x);
    }

    /// <summary>
    /// Moves a dialogue shot's focus from <paramref name="authoredX"/>, <paramref name="authoredY"/> toward the current
    /// speaker over 1.2 s: AXIOM narration frames the whole squad (960, 560), the Void Commander (960, 450), an operative
    /// their stage position at y 575; anyone else keeps the authored focus.
    /// </summary>
    public static (float X, float Y) Focus(IReadOnlyList<Cue> cues, float seconds, float authoredX, float authoredY)
    {
        var cue = SpeakerAt(cues, seconds);
        int speaker = SpeakerIndex(cue.Speaker);
        float blend = SmoothStep(0, 1, Math.Clamp(cue.Age / 1.2f, 0, 1));
        if (cue.Speaker.StartsWith("AXIOM", StringComparison.Ordinal)) return Lerp(authoredX, authoredY, 960, 560, blend);
        if (cue.Speaker.StartsWith("VOID COMMANDER", StringComparison.Ordinal)) return Lerp(authoredX, authoredY, 960, 450, blend);
        if (speaker < 0) return (authoredX, authoredY);
        return Lerp(authoredX, authoredY, Positions[speaker], 575, blend);
    }

    /// <summary>
    /// The civilian sheet's source region for <paramref name="variant"/> (clamped to 0..2) and the destination rectangle
    /// that stands it on <paramref name="feetX"/>, <paramref name="feetY"/> at <paramref name="height"/> pixels tall. The
    /// numbers are the measured alpha bounds of the three figures in the 512 x 512 sheet.
    /// </summary>
    public static (float X, float Y, float W, float H, float SrcX, float SrcW, float SrcH) Civilian(float feetX, float feetY, float height, int variant)
    {
        variant = Math.Clamp(variant, 0, 2);
        int left = variant == 0 ? 0 : variant == 1 ? 171 : 341;
        int width = variant == 1 ? 170 : 171;
        int baseline = variant == 1 ? 443 : 453;
        float centre = variant == 0 ? 74.5f : variant == 1 ? 85 : 100;
        float scale = height / 394f;
        return (feetX - centre * scale, feetY - baseline * scale, width * scale, baseline * scale, left, width, baseline);
    }

    /// <summary>A plate of <paramref name="nativeW"/> x <paramref name="nativeH"/> fitted, centred, inside the destination box without stretching.</summary>
    public static (float X, float Y, float W, float H) Fit(float nativeW, float nativeH, float boxX, float boxY, float boxW, float boxH)
    {
        float fit = Math.Min(boxW / nativeW, boxH / nativeH);
        float w = nativeW * fit, h = nativeH * fit;
        return (boxX + (boxW - w) * .5f, boxY + (boxH - h) * .5f, w, h);
    }

    private static (float, float) Lerp(float ax, float ay, float bx, float by, float t) => (ax + (bx - ax) * t, ay + (by - ay) * t);
}
