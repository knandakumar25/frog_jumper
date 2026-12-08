using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The per-file MP3 trim table: for each MP3 with a gapless (Xing/Info + LAME) tag, the sample where
    /// The original's playback starts inside the Unity clip and how many samples the original plays.
    /// </summary>
    /// <remarks>
    /// <para>Owner decision (2026-12-01): the MP3 files stay byte-identical and the audio player trims them.
    /// A built player has only the decoded <see cref="AudioClip"/>, not the MP3 bytes, so the Editor writes
    /// the table (<c>Resources/AudioTrimTable.txt</c>, by <c>AxiomForce.Editor.AudioTrimTableBuilder</c>
    /// from <see cref="Compat.AxMp3Gapless"/>) and this class reads it.</para>
    /// <para>Format: one line per tagged file, <c>app://path TAB startSample TAB sampleCount</c>, sorted
    /// ordinally, LF line ends. A path not in the table plays whole (untagged MP3, OGG, WAV).</para>
    /// <para>Main thread only, like <see cref="AssetPaths"/>.</para>
    /// </remarks>
    public static class AxAudioTrim
    {
        /// <summary>Name of the generated table under <c>Resources</c> (without extension).</summary>
        public const string TableName = "AudioTrimTable";

        private static Dictionary<string, (int start, int count)>? _table;

        /// <summary>Every entry, keyed by <c>app://</c> path. Empty when the table is missing.</summary>
        public static IReadOnlyDictionary<string, (int start, int count)> Entries => Table();

        /// <summary>
        /// True with the original's window when <paramref name="resPath"/> needs a trim; false (start 0, count -1)
        /// when the clip plays from its first sample to its end.
        /// </summary>
        public static bool TryGet(string resPath, out int startSample, out int sampleCount)
        {
            if (resPath != null && Table().TryGetValue(resPath, out var e))
            {
                startSample = e.start; sampleCount = e.count;
                return true;
            }
            startSample = 0; sampleCount = -1;
            return false;
        }

        /// <summary>Parses the table text (see the class remarks). Blank lines are ignored; a malformed line throws.</summary>
        public static Dictionary<string, (int start, int count)> Parse(string text)
        {
            var table = new Dictionary<string, (int start, int count)>(StringComparer.Ordinal);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0) continue;
                string[] parts = line.Split('\t');
                if (parts.Length != 3) throw new FormatException("Bad audio trim line: " + line);
                table[parts[0]] = (int.Parse(parts[1], CultureInfo.InvariantCulture), int.Parse(parts[2], CultureInfo.InvariantCulture));
            }
            return table;
        }

        /// <summary>Forgets the cached table so the next call reads it again (after the Editor rewrites it).</summary>
        public static void Invalidate() => _table = null;

        /// <summary>Loads the table once; a missing table gives an empty one rather than an error.</summary>
        private static Dictionary<string, (int start, int count)> Table()
        {
            if (_table != null) return _table;
            var text = Resources.Load<TextAsset>(TableName);
            _table = text != null ? Parse(text.text) : new Dictionary<string, (int start, int count)>(StringComparer.Ordinal);
            return _table;
        }
    }
}
