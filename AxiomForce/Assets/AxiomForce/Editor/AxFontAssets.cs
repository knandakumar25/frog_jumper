using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AxiomForce.Editor
{
    /// <summary>
    /// Creates a TextMesh Pro font asset for every TTF/OTF under <c>Resources/assets/fonts</c>, so UI text
    /// can use the same fonts as the original, and builds the one fixed fallback chain the original stores in a file.
    /// </summary>
    /// <remarks>
    /// <para>Each asset is a <em>dynamic</em> SDF asset (glyphs are rasterised when first needed, with extra
    /// atlas pages as needed). That is the only practical choice for the four 16 MB Noto CJK fonts, whose
    /// static atlases would be enormous. Output: <c>&lt;font name&gt; SDF.asset</c> beside the font, loaded by
    /// <c>Resources.Load&lt;TMP_FontAsset&gt;("assets/fonts/&lt;font name&gt; SDF")</c>.</para>
    /// <para>Fallback chains: the original's <c>LocaleSelectorFont.frames</c> is Rajdhani-Bold with the fallbacks
    /// NotoSans, Cairo, NotoSansHebrew, NotoSansThai and the four CJK fonts (jp, kr, sc, tc), in that order;
    /// <see cref="LocaleSelectorChain"/> reproduces it as <c>LocaleSelectorFont SDF</c>. The other chains
    /// are built while the game runs (<c>Global</c> <c>update_font_for_locale</c> picks a Noto font per
    /// language and adds NotoSansArabic and Cairo), so they are ported with that script in Phase 6/7.</para>
    /// <para>Text rendering will not match the original's FreeType output pixel for pixel (docs/UNITY_CONVERSION_PLAN.md,
    /// Risks); glyph positions and sizes are what is compared.</para>
    /// </remarks>
    public static class AxFontAssets
    {
        private const string FontFolder = AxAssetImport.ResourcesAssetsRoot + "fonts/";

        /// <summary>Sampling size, atlas padding and atlas page size of every generated font (Unity's Font Asset Creator defaults).</summary>
        private const int SamplingPointSize = 90, AtlasPadding = 9, AtlasSize = 1024;

        /// <summary>Base font and fallbacks of the original's <c>LocaleSelectorFont.frames</c> FontVariation, in the original's order.</summary>
        public static readonly (string baseFont, string[] fallbacks) LocaleSelectorChain = (
            "Rajdhani-Bold.ttf",
            new[]
            {
                "NotoSans-Regular.ttf", "Cairo.ttf", "NotoSansHebrew.ttf", "NotoSansThai.ttf",
                "NotoSansCJKjp-Regular.otf", "NotoSansCJKkr-Regular.otf", "NotoSansCJKsc-Regular.otf", "NotoSansCJKtc-Regular.otf",
            });

        /// <summary>Creates every font asset and the locale-selector chain. Safe to repeat: existing assets are kept.</summary>
        public static int CreateAll()
        {
            var made = new Dictionary<string, TMP_FontAsset>();
            foreach (string file in Directory.EnumerateFiles(FontFolder.TrimEnd('/'))
                         .Where(f => f.EndsWith(".ttf") || f.EndsWith(".otf")).OrderBy(f => f, System.StringComparer.Ordinal))
            {
                string name = Path.GetFileName(file);
                made[name] = CreateFor(FontFolder + name, Path.GetFileNameWithoutExtension(name) + " SDF");
            }

            // LocaleSelectorFont: a separate asset (same source font as Rajdhani-Bold) carrying the fixed chain.
            var selector = CreateFor(FontFolder + LocaleSelectorChain.baseFont, "LocaleSelectorFont SDF");
            selector.fallbackFontAssetTable = LocaleSelectorChain.fallbacks.Select(n => made[n]).ToList();
            EditorUtility.SetDirty(selector);
            AssetDatabase.SaveAssets();
            Debug.Log($"AxiomForce AxFontAssets: {made.Count} font assets + LocaleSelectorFont.");
            return made.Count;
        }

        /// <summary>Returns the dynamic SDF asset <paramref name="assetName"/> for the font at <paramref name="fontPath"/>, creating it once.</summary>
        private static TMP_FontAsset CreateFor(string fontPath, string assetName)
        {
            string assetPath = FontFolder + assetName + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath)
                ?? throw new FileNotFoundException("Font not imported: " + fontPath);
            var asset = TMP_FontAsset.CreateFontAsset(font, SamplingPointSize, AtlasPadding, GlyphRenderMode.SDFAA,
                AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, true);
            asset.name = assetName;
            AssetDatabase.CreateAsset(asset, assetPath);
            // The material and atlas pages are sub-assets so they are saved with the font asset.
            asset.material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            foreach (var page in asset.atlasTextures)
            {
                page.name = assetName + " Atlas";
                AssetDatabase.AddObjectToAsset(page, asset);
            }
            EditorUtility.SetDirty(asset);
            return asset;
        }
    }
}
