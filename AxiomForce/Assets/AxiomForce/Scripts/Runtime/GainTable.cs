using System;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// A generated table of per-file playback gains keyed by the original resource path. Loaded lazily so a missing table
    /// or entry leaves playback at the player's base gain.
    /// </summary>
    public sealed class GainTable
    {
        /// <summary>Default upper bound on gain magnitude, in dB.</summary>
        public const float MaxGainDb = 30f;

        private readonly string _path;
        private readonly float _limit;
        private Dictionary<string, float>? _gains;

        /// <summary>Reads the table at <paramref name="path"/> on the first lookup and clamps to the given limit.</summary>
        public GainTable(string path, float limit = MaxGainDb)
        {
            _path = path;
            _limit = limit;
        }

        /// <summary>
        /// Parses the files object and clamps valid numeric gains. Entries and objects of other shapes are ignored.
        /// Invalid JSON throws <see cref="JsonException"/>.
        /// </summary>
        public static Dictionary<string, float> Parse(string json, float limit = MaxGainDb)
        {
            var result = new Dictionary<string, float>(StringComparer.Ordinal);
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Object)
                return result;

            foreach (var entry in files.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.Object
                    && entry.Value.TryGetProperty("gain_db", out var gain) && gain.ValueKind == JsonValueKind.Number)
                    result[entry.Name] = Math.Clamp(gain.GetSingle(), -limit, limit);
            }

            return result;
        }

        /// <summary>The clamped gain for a path, or 0 dB when the table does not list it.</summary>
        public float GainDb(string resPath) => (_gains ??= Load()).GetValueOrDefault(resPath, 0f);

        /// <summary>Whether the table lists this original resource path.</summary>
        public bool Contains(string resPath) => (_gains ??= Load()).ContainsKey(resPath);

        /// <summary>Reads the imported JSON through AssetPaths. An absent or malformed resource produces an empty table.</summary>
        private Dictionary<string, float> Load()
        {
            try
            {
                string? json = AssetPaths.LoadText(_path);
                return json == null ? new() : Parse(json, _limit);
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException)
            {
                Debug.LogWarning($"GainTable: ignoring unreadable {_path}: {error.Message}");
                return new();
            }
        }
    }
}
