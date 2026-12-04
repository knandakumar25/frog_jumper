using System;
using System.Collections.Generic;
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity twin of a Godot <c>AudioStream</c> resource (<c>AudioStreamMP3</c>, <c>AudioStreamOggVorbis</c>,
    /// <c>AudioStreamWAV</c>): the Unity <see cref="AudioClip"/> that sounds, where Godot's audio starts inside it, and
    /// the <see cref="GodotAudioStreamInfo"/> the timing model counts with.
    /// </summary>
    /// <remarks>
    /// <para>Godot shares one resource per path: <c>load()</c> returns the same object, so setting <c>loop</c> on it
    /// affects every player of that file. <see cref="Load"/> keeps that rule with a cache; <see cref="Duplicate"/> is
    /// Godot's <c>duplicate()</c> (a separate copy whose <see cref="ResourcePath"/> is empty).</para>
    /// <para>MP3 files with a gapless tag start <see cref="ClipStartSample"/> samples into the Unity clip and last the
    /// table's count (<see cref="GodotAudioTrim"/>); every other file starts at 0 and lasts the whole clip.</para>
    /// </remarks>
    public sealed class GodotAudioStream
    {
        private static readonly Dictionary<string, GodotAudioStream> Cache = new(StringComparer.Ordinal);

        /// <summary>The clip that is played (null only for a stream whose data was never set).</summary>
        public AudioClip? Clip { get; private set; }

        /// <summary>Godot's <c>resource_path</c>: the <c>res://</c> path for a loaded file, empty for duplicates and code-built streams.</summary>
        public string ResourcePath { get; private set; } = "";

        /// <summary>First sample of Godot's audio inside <see cref="Clip"/> (the gapless trim; 0 for most files).</summary>
        public int ClipStartSample { get; private set; }

        /// <summary>The timing model's view of the stream (kind, rate, length, loop).</summary>
        public GodotAudioStreamInfo Info { get; private set; } = new();

        /// <summary>The stream's <c>loop</c> property (MP3 and OGG).</summary>
        public bool Loop { get => Info.Loop; set => Info.Loop = value; }

        /// <summary>The stream's <c>loop_offset</c> in seconds (MP3 and OGG).</summary>
        public double LoopOffset { get => Info.LoopOffset; set => Info.LoopOffset = value; }

        /// <summary>Godot's <c>get_length()</c> in seconds.</summary>
        public double GetLength() => Info.LengthSeconds;

        /// <summary>
        /// Godot's <c>load("res://...mp3|ogg|wav")</c>: the shared stream for <paramref name="resPath"/>, or null when the
        /// file is unknown or not audio.
        /// </summary>
        public static GodotAudioStream? Load(string resPath)
        {
            if (Cache.TryGetValue(resPath, out var cached)) return cached;
            var clip = GodotRes.Load<AudioClip>(resPath);
            if (clip == null) return null;
            GodotAudioStreamKind kind;
            if (resPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) kind = GodotAudioStreamKind.Mp3;
            else if (resPath.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) kind = GodotAudioStreamKind.Ogg;
            else if (resPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) kind = GodotAudioStreamKind.Wav;
            else return null;
            long length = clip.samples;
            int start = 0;
            if (GodotAudioTrim.TryGet(resPath, out int trimStart, out int trimCount)) { start = trimStart; length = trimCount; }
            var stream = new GodotAudioStream
            {
                Clip = clip,
                ResourcePath = resPath,
                ClipStartSample = start,
                Info = new GodotAudioStreamInfo { Kind = kind, SampleRate = clip.frequency, LengthFrames = length },
            };
            Cache[resPath] = stream;
            return stream;
        }

        /// <summary>Godot's <c>duplicate()</c>: same sound, its own loop settings, empty <see cref="ResourcePath"/>.</summary>
        public GodotAudioStream Duplicate() => new()
        {
            Clip = Clip,
            ResourcePath = "",
            ClipStartSample = ClipStartSample,
            Info = new GodotAudioStreamInfo { Kind = Info.Kind, SampleRate = Info.SampleRate, LengthFrames = Info.LengthFrames, Loop = Info.Loop, LoopOffset = Info.LoopOffset },
        };

        /// <summary>
        /// A code-built <c>AudioStreamWAV</c> with <c>FORMAT_16_BITS</c> data (little-endian signed 16-bit samples, as
        /// <c>UISoundManager</c> and <c>CombatSoundManager</c> build their tones), loop disabled.
        /// </summary>
        public static GodotAudioStream FromPcm16(byte[] data, int mixRate, bool stereo, string name = "GodotAudioStreamWAV")
        {
            int channels = stereo ? 2 : 1;
            int frames = data.Length / 2 / channels;
            var samples = new float[frames * channels];
            for (int i = 0; i < samples.Length; i++) samples[i] = (short)(data[2 * i] | (data[2 * i + 1] << 8)) / 32768f;
            var clip = AudioClip.Create(name, Math.Max(1, frames), channels, mixRate, false);
            if (frames > 0) clip.SetData(samples, 0);
            return new GodotAudioStream
            {
                Clip = clip,
                Info = new GodotAudioStreamInfo { Kind = GodotAudioStreamKind.Wav, SampleRate = mixRate, LengthFrames = frames },
            };
        }

        /// <summary>Forgets every loaded stream (tests, or after the Editor reimports audio). Loop flags set on them are lost.</summary>
        public static void ClearCache() => Cache.Clear();
    }
}
