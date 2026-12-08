using System;
using System.Collections.Generic;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a <c>AudioStream</c> resource (<c>AudioStreamMP3</c>, <c>AudioStreamOggVorbis</c>,
    /// <c>AudioStreamWAV</c>): the Unity <see cref="AudioClip"/> that sounds, where the original's audio starts inside it, and
    /// the <see cref="AxAudioStreamInfo"/> the timing model counts with.
    /// </summary>
    /// <remarks>
    /// <para>The original shares one resource per path: <c>load()</c> returns the same object, so setting <c>loop</c> on it
    /// affects every player of that file. <see cref="Load"/> keeps that rule with a cache; <see cref="Duplicate"/> is
    /// The original's <c>duplicate()</c> (a separate copy whose <see cref="ResourcePath"/> is empty).</para>
    /// <para>MP3 files with a gapless tag start <see cref="ClipStartSample"/> samples into the Unity clip and last the
    /// table's count (<see cref="AxAudioTrim"/>); every other file starts at 0 and lasts the whole clip.</para>
    /// </remarks>
    public sealed class AxAudioStream
    {
        private static readonly Dictionary<string, AxAudioStream> Cache = new(StringComparer.Ordinal);

        /// <summary>The clip that is played (null only for a stream whose data was never set).</summary>
        public AudioClip? Clip { get; private set; }

        /// <summary>The original's <c>resource_path</c>: the <c>app://</c> path for a loaded file, empty for duplicates and code-built streams.</summary>
        public string ResourcePath { get; private set; } = "";

        /// <summary>First sample of the original's audio inside <see cref="Clip"/> (the gapless trim; 0 for most files).</summary>
        public int ClipStartSample { get; private set; }

        /// <summary>The timing model's view of the stream (kind, rate, length, loop).</summary>
        public AxAudioStreamInfo Info { get; private set; } = new();

        /// <summary>The stream's <c>loop</c> property (MP3 and OGG).</summary>
        public bool Loop { get => Info.Loop; set => Info.Loop = value; }

        /// <summary>The stream's <c>loop_offset</c> in seconds (MP3 and OGG).</summary>
        public double LoopOffset { get => Info.LoopOffset; set => Info.LoopOffset = value; }

        /// <summary>The original's <c>get_length()</c> in seconds.</summary>
        public double GetLength() => Info.LengthSeconds;

        /// <summary>
        /// The original's <c>load("app://...mp3|ogg|wav")</c>: the shared stream for <paramref name="resPath"/>, or null when the
        /// file is unknown or not audio.
        /// </summary>
        public static AxAudioStream? Load(string resPath)
        {
            if (Cache.TryGetValue(resPath, out var cached)) return cached;
            var clip = AssetPaths.Load<AudioClip>(resPath);
            if (clip == null) return null;
            AxAudioStreamKind kind;
            if (resPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) kind = AxAudioStreamKind.Mp3;
            else if (resPath.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) kind = AxAudioStreamKind.Ogg;
            else if (resPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) kind = AxAudioStreamKind.Wav;
            else return null;
            long length = clip.samples;
            int start = 0;
            if (AxAudioTrim.TryGet(resPath, out int trimStart, out int trimCount)) { start = trimStart; length = trimCount; }
            var stream = new AxAudioStream
            {
                Clip = clip,
                ResourcePath = resPath,
                ClipStartSample = start,
                Info = new AxAudioStreamInfo { Kind = kind, SampleRate = clip.frequency, LengthFrames = length },
            };
            Cache[resPath] = stream;
            return stream;
        }

        /// <summary>The original's <c>duplicate()</c>: same sound, its own loop settings, empty <see cref="ResourcePath"/>.</summary>
        public AxAudioStream Duplicate() => new()
        {
            Clip = Clip,
            ResourcePath = "",
            ClipStartSample = ClipStartSample,
            Info = new AxAudioStreamInfo { Kind = Info.Kind, SampleRate = Info.SampleRate, LengthFrames = Info.LengthFrames, Loop = Info.Loop, LoopOffset = Info.LoopOffset },
        };

        /// <summary>
        /// A code-built <c>AudioStreamWAV</c> with <c>FORMAT_16_BITS</c> data (little-endian signed 16-bit samples, as
        /// <c>UISoundManager</c> and <c>CombatSoundManager</c> build their tones), loop disabled.
        /// </summary>
        public static AxAudioStream FromPcm16(byte[] data, int mixRate, bool stereo, string name = "AxAudioStreamWAV")
        {
            int channels = stereo ? 2 : 1;
            int frames = data.Length / 2 / channels;
            var samples = new float[frames * channels];
            for (int i = 0; i < samples.Length; i++) samples[i] = (short)(data[2 * i] | (data[2 * i + 1] << 8)) / 32768f;
            var clip = AudioClip.Create(name, Math.Max(1, frames), channels, mixRate, false);
            if (frames > 0) clip.SetData(samples, 0);
            return new AxAudioStream
            {
                Clip = clip,
                Info = new AxAudioStreamInfo { Kind = AxAudioStreamKind.Wav, SampleRate = mixRate, LengthFrames = frames },
            };
        }

        /// <summary>Forgets every loaded stream (tests, or after the Editor reimports audio). Loop flags set on them are lost.</summary>
        public static void ClearCache() => Cache.Clear();
    }
}
