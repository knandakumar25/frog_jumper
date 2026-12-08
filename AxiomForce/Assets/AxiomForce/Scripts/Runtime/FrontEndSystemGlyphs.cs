#nullable enable
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace AxiomForce
{
    /// <summary>Supplies the authored menu symbols that need system font fallback on Windows.</summary>
    internal static class FrontEndSystemGlyphs
    {
        private const string Emoji = "⚡💥💨🛡";
        // ⚔ is the Plasma Nanite Edge icon; the original draws it from the monochrome system symbol font as well.
        private const string Symbols = "■□◆▶✔✕⚔" + Emoji;
        private static readonly List<TMP_FontAsset> Fonts = new();

        /// <summary>Appends glyph-only fallbacks after the existing font chain for this play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            Remove();
            if (Application.platform is not (RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer) ||
                TMP_Settings.instance == null) return;

            string directory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            if (string.IsNullOrEmpty(directory)) return;
            Add(Path.Combine(directory, "seguiemj.ttf"), Emoji, GlyphRenderMode.COLOR);
            // Segoe UI Symbol also has monochrome outlines for the emoji if the color face is unavailable.
            Add(Path.Combine(directory, "seguisym.ttf"), Symbols, GlyphRenderMode.SDFAA);
            if (Fonts.Count > 0) Application.quitting += Remove;
        }

        /// <summary>Builds a temporary atlas and freezes it so unrelated characters still use the existing fonts.</summary>
        private static void Add(string path, string characters, GlyphRenderMode mode)
        {
            if (!File.Exists(path)) return;
            const int pointSize = 72;
            const int atlasSize = 512;
            int padding = mode == GlyphRenderMode.COLOR ? 1 : 7;
            var font = TMP_FontAsset.CreateFontAsset(path, 0, pointSize, padding, mode, atlasSize, atlasSize);
            if (font == null) return;
            font.name = mode == GlyphRenderMode.COLOR ? "Windows menu emoji" : "Windows menu symbols";
            font.hideFlags = HideFlags.HideAndDontSave;
            font.isMultiAtlasTexturesEnabled = false;
            // TMP's bulk overload for uint[] combines UTF-16 surrogate pairs; the string overload reads each char alone.
            var codeUnits = Array.ConvertAll(characters.ToCharArray(), value => (uint)value);
            font.TryAddCharacters(codeUnits);
            if (font.characterTable.Count == 0)
            {
                Destroy(font);
                return;
            }
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            Fonts.Add(font);
            TMP_Settings.fallbackFontAssets ??= new List<TMP_FontAsset>();
            TMP_Settings.fallbackFontAssets.Add(font);
        }

        /// <summary>Removes only this session's runtime fallbacks, including when domain reload is disabled.</summary>
        private static void Remove()
        {
            Application.quitting -= Remove;
            if (Fonts.Count == 0) return;
            foreach (var font in Fonts)
            {
                if (TMP_Settings.instance != null) TMP_Settings.fallbackFontAssets?.Remove(font);
                if (font != null) Destroy(font);
            }
            Fonts.Clear();
        }

        /// <summary>Disposes the font and its independently allocated Unity objects.</summary>
        private static void Destroy(TMP_FontAsset font)
        {
            foreach (var texture in font.atlasTextures) Object.Destroy(texture);
            Object.Destroy(font.material);
            Object.Destroy(font);
        }
    }
}
#endif
