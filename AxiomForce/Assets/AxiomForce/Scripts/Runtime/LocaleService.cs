using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Resolves locale aliases and updates fonts and narrative metadata in place when language changes.</summary>
    public sealed class LocaleService : MonoBehaviour
    {
        private const string FontDirectory = "res://assets/fonts/";
        private const string Cairo = FontDirectory + "Cairo.ttf";
        private const string NotoArabic = FontDirectory + "NotoSansArabic.ttf";
        private static readonly string[] StyledFonts =
        {
            "Orbitron-VariableFont.ttf", "Rajdhani-Bold.ttf", "Rajdhani-Medium.ttf", "Rajdhani-Regular.ttf"
        };
        private readonly Dictionary<TMP_FontAsset, List<TMP_FontAsset>> _originalFallbacks = new();
        private Dictionary<string, string> _english = new();
        private Dictionary<string, string> _translated = new();
        private Dictionary<string, string> _sourceAliases = new();

        /// <summary>The locale component registered by the manager root.</summary>
        public static LocaleService? Instance { get; private set; }

        /// <summary>Current language, initially English like the Godot autoload.</summary>
        public LocaleCatalog.Language Language { get; private set; } = LocaleCatalog.Resolve("en");

        /// <summary>Godot's general theme fallback font for the current locale.</summary>
        public TMP_FontAsset? ThemeFallback { get; private set; }

        /// <summary>Godot's default custom theme font, or Cairo in Arabic.</summary>
        public TMP_FontAsset? ThemeDefaultFont { get; private set; }

        /// <summary>The custom theme button font, or Cairo in Arabic.</summary>
        public TMP_FontAsset? ThemeButtonFont { get; private set; }

        /// <summary>Fires after locale assets and narrative metadata are ready for consumers to refresh.</summary>
        public event Action<string>? LanguageChanged;

        /// <summary>Registers this component and builds the English startup presentation.</summary>
        public void Initialize()
        {
            Instance = this;
            var aliases = GodotRes.LoadText("res://assets/translations/source_aliases.json");
            if (aliases != null)
                _sourceAliases = JsonSerializer.Deserialize<Dictionary<string, string>>(aliases) ?? new();
            ApplyLocale("en");
        }

        /// <summary>Lists the language selector labels and their canonical keys in catalog order.</summary>
        public IReadOnlyDictionary<string, string> GetLanguages() =>
            LocaleCatalog.All.ToDictionary(language => language.DisplayName, language => language.Key);

        /// <summary>Returns the canonical asset/catalog key for an ISO or legacy language name.</summary>
        public string Canonical(string? locale) => LocaleCatalog.Resolve(locale).Key;

        /// <summary>Returns the normalized ISO identity used for locale-sensitive presentation.</summary>
        public string Iso(string? locale) => LocaleCatalog.Resolve(locale).Iso;

        /// <summary>Returns the Godot resource path to the language's selected script font.</summary>
        public string FontPath(string? locale) => FontDirectory + LocaleCatalog.Resolve(locale).Font;

        /// <summary>Returns the text direction from the shared catalog.</summary>
        public bool IsRtl(string? locale) => LocaleCatalog.Resolve(locale).Rtl;

        /// <summary>Applies locale presentation without changing the scene, game state, or voice playback.</summary>
        public void ApplyLocale(string? locale)
        {
            Language = LocaleCatalog.Resolve(locale);
            LoadManagerTranslations();
            UpdateFontForLocale(Language.Key);
            NarrativeManager.Instance?.ReloadForLocale(Language.Key);
            Global.Instance?.UpdatePromptText();
            LanguageChanged?.Invoke(Language.Key);
        }

        /// <summary>Returns the translated manager string or its English/source fallback.</summary>
        public string Translate(string key)
        {
            if (_translated.TryGetValue(key, out var text)) return text;
            if (_sourceAliases.TryGetValue(key, out string alias) && _translated.TryGetValue(alias, out text)) return text;
            if (_english.TryGetValue(key, out text)) return text;
            return alias != null && _english.TryGetValue(alias, out text) ? text : key;
        }

        /// <summary>Returns the ordered, duplicate-free fallback resource paths used by the styled HUD fonts.</summary>
        public IReadOnlyList<string> FallbackFontPaths(string? locale) =>
            new[] { FontPath(locale), NotoArabic, Cairo }.Distinct(StringComparer.Ordinal).ToArray();

        /// <summary>Applies the ordered runtime fallback chains on the existing Phase 4 TMP fonts.</summary>
        public void UpdateFontForLocale(string? locale)
        {
            bool arabic = Canonical(locale) == "arabic";
            ThemeFallback = GodotRes.LoadTmpFont(arabic ? Cairo : FontPath(locale));
            ThemeDefaultFont = GodotRes.LoadTmpFont(arabic ? Cairo : FontDirectory + "Rajdhani-Medium.ttf");
            ThemeButtonFont = GodotRes.LoadTmpFont(arabic ? Cairo : FontDirectory + "Rajdhani-Bold.ttf");

            var fallbacks = FallbackFontPaths(locale).Select(GodotRes.LoadTmpFont).OfType<TMP_FontAsset>().ToList();
            foreach (string source in StyledFonts)
            {
                TMP_FontAsset? styled = GodotRes.LoadTmpFont(FontDirectory + source);
                if (styled == null) continue;

                // Save each asset's authored chain once so Play Mode restarts restore the original project assets.
                if (!_originalFallbacks.ContainsKey(styled))
                    _originalFallbacks.Add(styled, styled.fallbackFontAssetTable);
                styled.fallbackFontAssetTable = new List<TMP_FontAsset>(fallbacks);
            }
        }

        /// <summary>Loads mission cards and the legacy state manager captions from the bundled translation sheet.</summary>
        private void LoadManagerTranslations()
        {
            _translated = new(StringComparer.Ordinal);
            _english = new(StringComparer.Ordinal);
            string? csv = GodotRes.LoadText("res://assets/translations/Translations - Sheet1.csv");
            if (csv == null) return;

            // Match CSV records including commas, escaped quotes, and line breaks inside a quoted cell.
            const string cell = "(?:\"(?:[^\"]|\"\")*\"|[^\"\\r\\n,]*)";
            int selectedColumn = -1;
            int englishColumn = -1;
            foreach (Match row in Regex.Matches(csv, $"(?:\\A|(?<=\\n)){cell}(?:,{cell})*(?=\\r?\\n|\\z)"))
            {
                if (row.Length == 0) continue;
                var fields = Regex.Matches(row.Value, $"(?:\\A|(?<=,)){cell}(?=,|\\z)")
                    .Cast<Match>().Select(field => DecodeCell(field.Value)).ToArray();
                if (fields.Length == 0) continue;
                if (row.Index == 0)
                {
                    englishColumn = Array.IndexOf(fields, "english");
                    selectedColumn = Array.IndexOf(fields, Language.Key);
                    continue;
                }

                string key = fields[0];
                if (!key.StartsWith("MISSION_", StringComparison.Ordinal) &&
                    key is not ("Points" or "Navigate" or "Select" or "Back" or "Advance" or "Skip"))
                    continue;
                if (englishColumn >= 0 && englishColumn < fields.Length && !string.IsNullOrWhiteSpace(fields[englishColumn]))
                    _english[key] = fields[englishColumn];
                if (selectedColumn >= 0 && selectedColumn < fields.Length && !string.IsNullOrWhiteSpace(fields[selectedColumn]))
                    _translated[key] = fields[selectedColumn];
            }
        }

        /// <summary>Removes CSV quoting and reduces doubled double quotes without changing the cell contents.</summary>
        private static string DecodeCell(string value) =>
            value.Length >= 2 && value[0] == '"' ? value.Substring(1, value.Length - 2).Replace("\"\"", "\"") : value;

        /// <summary>Releases the registration and restores unmodified font fallback lists after Play Mode.</summary>
        private void OnDestroy()
        {
            if (Instance != this) return;
            foreach (var (font, fallbacks) in _originalFallbacks)
                if (font != null) font.fallbackFontAssetTable = fallbacks;
            Instance = null;
        }
    }
}
