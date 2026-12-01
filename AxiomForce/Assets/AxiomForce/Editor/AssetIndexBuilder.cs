using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>
    /// Writes <c>Resources/AssetIndex.txt</c>, the list of <c>res://</c> paths that <see cref="GodotRes"/>
    /// answers <c>Exists</c> from, and keeps it current whenever a file under the Godot mirror changes.
    /// </summary>
    /// <remarks>
    /// One line per asset, sorted ordinally, LF line ends. Every file under
    /// <see cref="GodotAssetImport.ResourcesAssetsRoot"/> is listed by its original Godot extension, except
    /// that a converted SpriteFrames asset (<c>x.asset</c>) is listed as the Godot file it came from
    /// (<c>x.tres</c>); other generated <c>.asset</c> files (the TMP fonts) are left out. The index file is
    /// rewritten only when its text changes, so it never triggers a pointless re-import.
    /// </remarks>
    public class AssetIndexBuilder : AssetPostprocessor
    {
        /// <summary>Project-relative path of the generated index.</summary>
        public const string IndexAssetPath = "Assets/AxiomForce/Resources/AssetIndex.txt";

        private const string ResourcesRoot = "Assets/AxiomForce/Resources/";
        private static bool _rebuildQueued;

        /// <summary>Lists the <c>res://</c> path of every asset under the Godot mirror, sorted ordinally.</summary>
        public static List<string> CollectPaths()
        {
            string root = GodotAssetImport.ResourcesAssetsRoot.TrimEnd('/');
            var paths = new List<string>();
            if (!Directory.Exists(root)) return paths;
            foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string rel = file.Replace('\\', '/').Substring(ResourcesRoot.Length);
                if (rel.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                {
                    // Only converted SpriteFrames stand for a Godot file. Other generated assets (the TMP
                    // font assets) have no Godot path and are loaded by their Unity names.
                    if (AssetDatabase.GetMainAssetTypeAtPath(file.Replace('\\', '/')) != typeof(SpriteFramesData)) continue;
                    rel = rel.Substring(0, rel.Length - ".asset".Length) + ".tres";
                }
                paths.Add(GodotRes.Prefix + rel);
            }
            paths.Sort(StringComparer.Ordinal);
            return paths;
        }

        /// <summary>Rebuilds the index file now, writing it only if the content changed. Returns true when it was rewritten.</summary>
        public static bool Rebuild()
        {
            string text = string.Join("\n", CollectPaths()) + "\n";
            if (File.Exists(IndexAssetPath) && File.ReadAllText(IndexAssetPath) == text)
            {
                GodotRes.Invalidate();
                return false;
            }
            File.WriteAllText(IndexAssetPath, text, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(IndexAssetPath, ImportAssetOptions.ForceUpdate);
            GodotRes.Invalidate();
            return true;
        }

        /// <summary>Unity calls this after any import; queues one rebuild when a Godot-mirror file was added, removed or moved.</summary>
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool touched = imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(GodotAssetImport.IsGodotAsset);
            if (!touched || _rebuildQueued) return;
            _rebuildQueued = true;
            // Writing files inside the import callback is not allowed; run once the import has finished.
            EditorApplication.delayCall += () => { _rebuildQueued = false; Rebuild(); };
        }
    }
}
