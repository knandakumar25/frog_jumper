using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AxiomForce
{
    /// <summary>Looks up immutable English recordings independently of subtitle language.</summary>
    public static class EnglishSpeechCatalog
    {
        /// <summary>An authored voice cue and its original display text and resource identity.</summary>
        public sealed record Cue(string Id, string Text, string SubtitleKey, string AudioPath, string Classification);

        private static readonly Lazy<Dictionary<string, Cue>> Cues = new(Load);

        /// <summary>Returns a cue by stable ID without changing its recording selection for a locale.</summary>
        public static Cue? Get(string id) => Cues.Value.GetValueOrDefault(id);

        /// <summary>Resolves the current caption through the reviewed cue map and authored fallback.</summary>
        public static string Subtitle(Cue cue) =>
            LocaleService.Instance?.Subtitle(cue.Id, cue.Text, cue.SubtitleKey) ?? cue.Text;

        /// <summary>Loads the shared production English voice inventory from its imported the original resource.</summary>
        private static Dictionary<string, Cue> Load()
        {
            var result = new Dictionary<string, Cue>(StringComparer.Ordinal);
            using var document = JsonDocument.Parse(AssetPaths.LoadText("app://assets/audio/english/cues.json") ?? "[]");
            foreach (var row in document.RootElement.EnumerateArray())
            {
                string id = row.GetProperty("id").GetString()!;
                result.Add(id, new Cue(id, row.GetProperty("display_text").GetString()!,
                    row.GetProperty("subtitle_key").GetString() ?? "",
                    SpeechPaths.CueResource(row.GetProperty("audio_path").GetString()!),
                    row.GetProperty("classification").GetString()!));
            }
            return result;
        }
    }
}
