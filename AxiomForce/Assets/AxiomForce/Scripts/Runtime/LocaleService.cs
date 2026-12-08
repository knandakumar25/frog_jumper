using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Resolves locale aliases and updates fonts and narrative metadata in place when language changes.</summary>
    public sealed class LocaleService : MonoBehaviour
    {
        private const string FontDirectory = "app://assets/fonts/";
        private const string Cairo = FontDirectory + "Cairo.ttf";
        private const string NotoArabic = FontDirectory + "NotoSansArabic.ttf";
        private static readonly string[] StyledFonts =
        {
            "Orbitron-VariableFont.ttf", "Rajdhani-Bold.ttf", "Rajdhani-Medium.ttf", "Rajdhani-Regular.ttf"
        };
        private readonly Dictionary<TMP_FontAsset, List<TMP_FontAsset>> _originalFallbacks = new();
        private const string TranslationFolder = "app://assets/translations/";
        private TranslationTable _translations = null!;
        private IReadOnlyDictionary<string, string> _subtitleKeys = new Dictionary<string, string>();

        /// <summary>The locale component registered by the manager root.</summary>
        public static LocaleService? Instance { get; private set; }

        /// <summary>Current language, initially English like the original autoload.</summary>
        public LocaleCatalog.Language Language { get; private set; } = LocaleCatalog.Resolve("en");

        /// <summary>The original's general theme fallback font for the current locale.</summary>
        public TMP_FontAsset? ThemeFallback { get; private set; }

        /// <summary>The original's default custom theme font, or Cairo in Arabic.</summary>
        public TMP_FontAsset? ThemeDefaultFont { get; private set; }

        /// <summary>The custom theme button font, or Cairo in Arabic.</summary>
        public TMP_FontAsset? ThemeButtonFont { get; private set; }

        /// <summary>Fires after locale assets and narrative metadata are ready for consumers to refresh.</summary>
        public event Action<string>? LanguageChanged;

        /// <summary>Registers this component and builds the English startup presentation.</summary>
        public void Initialize()
        {
            Instance = this;
            var aliases = ReadMap("source_aliases.json");
            _translations = new TranslationTable(
                AssetPaths.LoadText(TranslationFolder + "Translations - Sheet1.csv") ?? "",
                AssetPaths.LoadText(TranslationFolder + "InputPrompts.csv") ?? "", aliases);
            _subtitleKeys = ReadMap("subtitle_bindings.json");
            ApplyLocale("en");
        }

        /// <summary>Lists the language selector labels and their canonical keys in catalog order.</summary>
        public IReadOnlyDictionary<string, string> GetLanguages() =>
            LocaleCatalog.All.ToDictionary(language => language.DisplayName, language => language.Key);

        /// <summary>Returns the canonical asset/catalog key for an ISO or legacy language name.</summary>
        public string Canonical(string? locale) => LocaleCatalog.Resolve(locale).Key;

        /// <summary>Returns the normalized ISO identity used for locale-sensitive presentation.</summary>
        public string Iso(string? locale) => LocaleCatalog.Resolve(locale).Iso;

        /// <summary>Returns the original resource path to the language's selected script font.</summary>
        public string FontPath(string? locale) => FontDirectory + LocaleCatalog.Resolve(locale).Font;

        /// <summary>Returns the text direction from the shared catalog.</summary>
        public bool IsRtl(string? locale) => LocaleCatalog.Resolve(locale).Rtl;

        /// <summary>Applies locale presentation without changing the scene, game state, or voice playback.</summary>
        public void ApplyLocale(string? locale)
        {
            Language = LocaleCatalog.Resolve(locale);
            UpdateFontForLocale(Language.Key);
            NarrativeManager.Instance?.ReloadForLocale(Language.Key);
            LanguageChanged?.Invoke(Language.Key);
        }

        /// <summary>Resolves a direct key or reviewed alias in this locale, then English and the source key.</summary>
        public string Translate(string key) => _translations.Translate(Language.Key, key);

        /// <summary>Resolves a stable cue, using its inventory key when no reviewed binding exists.</summary>
        public string Subtitle(string cueId, string authoredText, string inventoryKey = "")
        {
            string key = _subtitleKeys.GetValueOrDefault(cueId, inventoryKey);
            if (key.Length == 0) return authoredText;
            string text = Translate(key);
            return text == key || string.IsNullOrWhiteSpace(text) ? Translate(authoredText) : text;
        }

        /// <summary>Loads a reviewed identity map from the mirrored the original resources.</summary>
        private static Dictionary<string, string> ReadMap(string file) =>
            JsonSerializer.Deserialize<Dictionary<string, string>>(AssetPaths.LoadText(TranslationFolder + file) ?? "{}") ?? new();

        /// <summary>Returns the ordered, duplicate-free fallback resource paths used by the styled HUD fonts.</summary>
        public IReadOnlyList<string> FallbackFontPaths(string? locale) =>
            new[] { FontPath(locale), NotoArabic, Cairo }.Distinct(StringComparer.Ordinal).ToArray();

        /// <summary>Applies the ordered runtime fallback chains on the existing Phase 4 TMP fonts.</summary>
        public void UpdateFontForLocale(string? locale)
        {
            bool arabic = Canonical(locale) == "arabic";
            ThemeFallback = AssetPaths.LoadTmpFont(arabic ? Cairo : FontPath(locale));
            ThemeDefaultFont = AssetPaths.LoadTmpFont(arabic ? Cairo : FontDirectory + "Rajdhani-Medium.ttf");
            ThemeButtonFont = AssetPaths.LoadTmpFont(arabic ? Cairo : FontDirectory + "Rajdhani-Bold.ttf");

            var fallbacks = FallbackFontPaths(locale).Select(AssetPaths.LoadTmpFont).OfType<TMP_FontAsset>().ToList();
            foreach (string source in StyledFonts)
            {
                TMP_FontAsset? styled = AssetPaths.LoadTmpFont(FontDirectory + source);
                if (styled == null) continue;

                // Save each asset's authored chain once so Play Mode restarts restore the original project assets.
                if (!_originalFallbacks.ContainsKey(styled))
                    _originalFallbacks.Add(styled, styled.fallbackFontAssetTable);
                styled.fallbackFontAssetTable = new List<TMP_FontAsset>(fallbacks);
            }
        }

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
