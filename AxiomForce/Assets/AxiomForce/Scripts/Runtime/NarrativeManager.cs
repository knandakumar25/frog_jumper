using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Loads the localized archival narrative and overlays translated mission-card metadata.</summary>
    public sealed class NarrativeManager : MonoBehaviour
    {
        private const string Directory = "app://assets/narrative/";
        private const string FallbackLocale = "english";
        private JsonElement _data;

        /// <summary>The narrative component registered by the manager root.</summary>
        public static NarrativeManager? Instance { get; private set; }

        /// <summary>Canonical name of the loaded resource, or empty when unavailable.</summary>
        public string LoadedLocale { get; private set; } = "";

        /// <summary>Registers the autoload and reads the starting narrative for the selected locale.</summary>
        public void Initialize()
        {
            Instance = this;
            ReloadForLocale(LocaleService.Instance?.Language.Key);
        }

        /// <summary>Returns a copy of a mission's data with live card title and objective applied.</summary>
        public Dictionary<string, JsonElement> GetLevel(object levelNumber)
        {
            string key = Convert.ToString(levelNumber, CultureInfo.InvariantCulture) ?? "";
            var result = CopyObject(Get(Get(_data, "levels"), key));
            var card = Get(Get(_data, "mission_cards"), key);
            if (card.ValueKind == JsonValueKind.Object)
            {
                SetCardField(result, card, "title", "title_key");
                SetCardField(result, card, "objective", "objective_key");
            }
            return result;
        }

        /// <summary>Returns the zero-based archival dialogue line or an empty dictionary for an absent entry.</summary>
        public Dictionary<string, JsonElement> GetDialogue(object levelNumber, int lineIndex)
        {
            var lines = GetLevelArray(levelNumber, "dialogue");
            return lines.ValueKind == JsonValueKind.Array && lineIndex >= 0 && lineIndex < lines.GetArrayLength()
                ? CopyObject(lines[lineIndex]) : new();
        }

        /// <summary>Returns the number of archival dialogue lines in the mission.</summary>
        public int GetDialogueCount(object levelNumber)
        {
            var lines = GetLevelArray(levelNumber, "dialogue");
            return lines.ValueKind == JsonValueKind.Array ? lines.GetArrayLength() : 0;
        }

        /// <summary>Returns the mission's solo monologues as immutable JSON values.</summary>
        public IReadOnlyList<JsonElement> GetMonologues(object levelNumber)
        {
            var monologues = GetLevelArray(levelNumber, "solo_monologues");
            return monologues.ValueKind == JsonValueKind.Array
                ? monologues.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
        }

        /// <summary>Returns an act or arc by its narrative key, or an empty dictionary if absent.</summary>
        public Dictionary<string, JsonElement> GetArc(string arcKey) => CopyObject(Get(Get(_data, "acts"), arcKey));

        /// <summary>Returns the displayed mission title or an empty string.</summary>
        public string GetLevelTitle(object levelNumber) => GetLevelString(levelNumber, "title");

        /// <summary>Returns the archived mission setting or an empty string.</summary>
        public string GetLevelSetting(object levelNumber) => GetLevelString(levelNumber, "setting");

        /// <summary>Returns the displayed mission objective or an empty string.</summary>
        public string GetLevelObjective(object levelNumber) => GetLevelString(levelNumber, "objective");

        /// <summary>Reports whether the archived narrative marks the dialogue as scripted.</summary>
        public bool IsDialogueReady(object levelNumber) => GetLevelString(levelNumber, "dialogue_status") == "scripted";

        /// <summary>Loads the requested resource, with an English fallback when the localized file is absent.</summary>
        public void ReloadForLocale(string? locale) => LoadForLocale(locale, AssetPaths.LoadText);

        /// <summary>Loads through a supplied asset reader so missing and malformed resources can be verified.</summary>
        internal void LoadForLocale(string? locale, Func<string, string?> load)
        {
            string canonical = LocaleCatalog.Resolve(locale).Key;
            string path = Directory + canonical + ".json";
            string? text = load(path);
            if (text == null && canonical != FallbackLocale)
            {
                Debug.LogWarning($"NarrativeManager: No narrative file for locale '{canonical}', falling back to '{FallbackLocale}'.");
                canonical = FallbackLocale;
                path = Directory + canonical + ".json";
                text = load(path);
            }

            _data = default;
            LoadedLocale = "";
            if (text == null)
            {
                Debug.LogError($"NarrativeManager: Fallback narrative file '{path}' not found.");
                return;
            }

            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    throw new JsonException("The narrative root must be an object.");
                _data = doc.RootElement.Clone();
                LoadedLocale = canonical;
            }
            catch (JsonException)
            {
                Debug.LogError($"NarrativeManager: Invalid narrative JSON in '{path}'.");
            }
        }

        /// <summary>Finds an object property or returns an undefined element when its shape is absent.</summary>
        private static JsonElement Get(JsonElement parent, string key) =>
            parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(key, out var value) ? value : default;

        /// <summary>Copies an object into an independently editable dictionary for callers.</summary>
        private static Dictionary<string, JsonElement> CopyObject(JsonElement value)
        {
            var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            if (value.ValueKind == JsonValueKind.Object)
                foreach (var field in value.EnumerateObject())
                    result[field.Name] = field.Value;
            return result;
        }

        /// <summary>Reads an archival array from the unmodified mission document.</summary>
        private JsonElement GetLevelArray(object levelNumber, string key)
        {
            string level = Convert.ToString(levelNumber, CultureInfo.InvariantCulture) ?? "";
            return Get(Get(Get(_data, "levels"), level), key);
        }

        /// <summary>Reads a display string from the mission's merged metadata.</summary>
        private string GetLevelString(object levelNumber, string key) =>
            GetLevel(levelNumber).TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? "" : "";

        /// <summary>Translates a mission card field from its reviewed key when present.</summary>
        private static void SetCardField(Dictionary<string, JsonElement> level, JsonElement card, string field, string key)
        {
            var value = Get(card, key);
            if (value.ValueKind != JsonValueKind.String || value.GetString() is not string source) return;
            level[field] = JsonSerializer.SerializeToElement(LocaleService.Instance?.Translate(source) ?? source);
        }

        /// <summary>Releases the registration when the persistent root is destroyed.</summary>
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
