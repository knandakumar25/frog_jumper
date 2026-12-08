using System;

namespace AxiomForce.Compat
{
    /// <summary>
    /// Where the original's MP3 playback starts and ends inside the samples Unity decodes, for a file with an
    /// Xing/Info + LAME tag (gapless information). Unity plays such a file from its first frame; the original does not.
    /// </summary>
    /// <remarks>
    /// <para>The original engine decodes MP3 with minimp3 (<c>minimp3_ex.h</c>). When the first frame is an Xing or Info
    /// tag frame, minimp3 does not output that frame, skips <c>encoder delay + 529</c> samples (529 is the
    /// standard MP3 decoder delay) and stops <c>padding - 529</c> samples before the end, so it plays
    /// <c>xingFrames x samplesPerFrame - delay - padding</c> samples. Unity's decoder outputs every frame,
    /// the tag frame included (as silence), and trims nothing.</para>
    /// <para>So, in Unity clip samples, the original's audio starts at <see cref="Trim.StartSample"/> =
    /// <c>samplesPerFrame + delay + 529</c> and lasts <see cref="Trim.SampleCount"/> samples. Measured on the
    /// game's 66 tagged files: the count equals the original's length for all 66, and
    /// the start matches the original's waveform on the clips checked. Files without a tag (and OGG/WAV) need no trim.</para>
    /// <para>Only what the game's files use was verified: MPEG-1 Layer III at 44.1 kHz with tags written by
    /// LAME, Lavc and Lavf. MPEG-2/2.5 are parsed the same way (576 samples per frame) but unverified.
    /// Engine-free and allocation-free apart from the result; safe to call from the Editor.</para>
    /// </remarks>
    public static class AxMp3Gapless
    {
        /// <summary>The fixed MP3 decoder delay that minimp3 adds to the tag's encoder delay.</summary>
        public const int DecoderDelay = 529;

        /// <summary>The playable window of a tagged MP3, in samples per channel of the fully decoded file.</summary>
        public readonly struct Trim
        {
            /// <summary>First sample the original plays, counted from the start of Unity's clip (tag frame included).</summary>
            public readonly int StartSample;
            /// <summary>Number of samples the original plays (the original's stream length times the sample rate).</summary>
            public readonly int SampleCount;
            /// <summary>Sample rate of the file in Hz.</summary>
            public readonly int SampleRate;
            /// <summary>Samples per frame: 1152 (MPEG-1) or 576 (MPEG-2 and 2.5).</summary>
            public readonly int SamplesPerFrame;
            /// <summary>Frames in the file, including the tag frame (Unity's clip has this many x <see cref="SamplesPerFrame"/> samples).</summary>
            public readonly int TotalFrames;

            /// <summary>Creates a trim window; see the field docs.</summary>
            public Trim(int startSample, int sampleCount, int sampleRate, int samplesPerFrame, int totalFrames)
            {
                StartSample = startSample; SampleCount = sampleCount; SampleRate = sampleRate;
                SamplesPerFrame = samplesPerFrame; TotalFrames = totalFrames;
            }
        }

        private static readonly int[] BitratesV1 = { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320 };
        private static readonly int[] BitratesV2 = { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 };

        /// <summary>
        /// Reads <paramref name="mp3"/> (the whole file) and returns true with the trim window when its first
        /// audio frame is an Xing/Info tag frame that carries LAME gapless fields. Returns false for an untagged
        /// file or anything that does not parse as Layer III; such files are played whole, as in the original.
        /// </summary>
        public static bool TryGetTrim(byte[] mp3, out Trim trim)
        {
            trim = default;
            if (mp3 == null) return false;
            int pos = SkipId3v2(mp3);
            if (!NextFrame(mp3, ref pos, out var first)) return false;

            // The tag sits after the 4-byte header and the side information, whose size depends on the
            // MPEG version and on mono versus stereo.
            bool mono = first.ChannelMode == 3;
            int side = first.Mpeg1 ? (mono ? 17 : 32) : (mono ? 9 : 17);
            int tag = pos + 4 + side;
            if (tag + 8 > mp3.Length) return false;
            bool xing = Match(mp3, tag, "Xing") || Match(mp3, tag, "Info");
            if (!xing) return false;

            int flags = ReadInt32BE(mp3, tag + 4);
            int q = tag + 8;
            int xingFrames = -1;
            if ((flags & 1) != 0) { xingFrames = ReadInt32BE(mp3, q); q += 4; }
            if ((flags & 2) != 0) q += 4;     // byte count
            if ((flags & 4) != 0) q += 100;   // seek table
            if ((flags & 8) != 0) q += 4;     // quality
            // LAME extension: 9-byte encoder string, then fields; delay and padding are 12 bits each at +21.
            if (q + 24 > mp3.Length) return false;
            int delay = (mp3[q + 21] << 4) | (mp3[q + 22] >> 4);
            int padding = ((mp3[q + 22] & 0x0F) << 8) | mp3[q + 23];

            // Count every frame (the tag frame included) so callers can check the clip length.
            int frames = 0;
            int scan = pos;
            while (NextFrame(mp3, ref scan, out var f)) { frames++; scan += f.Length; }
            // minimp3 takes the audio frame count from the tag when present.
            int audioFrames = xingFrames >= 0 ? xingFrames : frames - 1;

            int start = first.SamplesPerFrame + delay + DecoderDelay;
            int count = audioFrames * first.SamplesPerFrame - delay - padding;
            if (count <= 0) return false;
            trim = new Trim(start, count, first.SampleRate, first.SamplesPerFrame, frames);
            return true;
        }

        /// <summary>One parsed MPEG audio frame header.</summary>
        private readonly struct FrameHeader
        {
            public readonly bool Mpeg1; public readonly int SampleRate, SamplesPerFrame, Length, ChannelMode;
            public FrameHeader(bool mpeg1, int rate, int spf, int length, int channelMode)
            { Mpeg1 = mpeg1; SampleRate = rate; SamplesPerFrame = spf; Length = length; ChannelMode = channelMode; }
        }

        /// <summary>Length of an ID3v2 tag at the start of the file (header, body and footer), or 0.</summary>
        private static int SkipId3v2(byte[] b)
        {
            if (b.Length < 10 || b[0] != 'I' || b[1] != 'D' || b[2] != '3') return 0;
            int size = (b[6] << 21) | (b[7] << 14) | (b[8] << 7) | b[9];
            return 10 + size + ((b[5] & 0x10) != 0 ? 10 : 0);
        }

        /// <summary>
        /// Moves <paramref name="pos"/> forward to the next valid Layer III frame header and parses it.
        /// Bytes that are not a valid header are skipped one at a time (sync search). Returns false at the end.
        /// </summary>
        private static bool NextFrame(byte[] b, ref int pos, out FrameHeader frame)
        {
            frame = default;
            for (; pos + 4 <= b.Length; pos++)
            {
                if (b[pos] != 0xFF || (b[pos + 1] & 0xE0) != 0xE0) continue;
                int version = (b[pos + 1] >> 3) & 3;   // 3 = MPEG-1, 2 = MPEG-2, 0 = MPEG-2.5, 1 = reserved
                int layer = (b[pos + 1] >> 1) & 3;     // 1 = Layer III
                int bitrateIndex = b[pos + 2] >> 4;
                int rateIndex = (b[pos + 2] >> 2) & 3;
                if (version == 1 || layer != 1 || bitrateIndex == 0 || bitrateIndex == 15 || rateIndex == 3) continue;
                bool mpeg1 = version == 3;
                int rate = (mpeg1 ? new[] { 44100, 48000, 32000 } : version == 2 ? new[] { 22050, 24000, 16000 } : new[] { 11025, 12000, 8000 })[rateIndex];
                int kbps = (mpeg1 ? BitratesV1 : BitratesV2)[bitrateIndex];
                int spf = mpeg1 ? 1152 : 576;
                int pad = (b[pos + 2] >> 1) & 1;
                int length = spf / 8 * kbps * 1000 / rate + pad;
                frame = new FrameHeader(mpeg1, rate, spf, length, b[pos + 3] >> 6);
                return true;
            }
            return false;
        }

        /// <summary>True when the four bytes at <paramref name="at"/> are the ASCII text <paramref name="text"/>.</summary>
        private static bool Match(byte[] b, int at, string text)
        {
            for (int i = 0; i < 4; i++) if (b[at + i] != text[i]) return false;
            return true;
        }

        /// <summary>Reads a big-endian 32-bit integer.</summary>
        private static int ReadInt32BE(byte[] b, int at) => (b[at] << 24) | (b[at + 1] << 16) | (b[at + 2] << 8) | b[at + 3];
    }
}
