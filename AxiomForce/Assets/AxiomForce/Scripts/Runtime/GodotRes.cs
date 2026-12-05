using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Finds and loads assets by their Godot path, the Unity stand-in for <c>GD.Load</c>,
    /// <c>ResourceLoader.Exists</c> and <c>FileAccess.FileExists</c> on <c>res://assets/...</c> strings.
    /// </summary>
    /// <remarks>
    /// <para>Mapping: <c>res://assets/x/y.png</c> is the Unity asset <c>Resources/assets/x/y</c>; the
    /// extension is dropped because <c>Resources.Load</c> ignores it. The eight Godot
    /// <c>SpriteFrames</c> <c>.tres</c> files map to <see cref="SpriteFramesData"/> assets
    /// (<c>y.tres</c> to <c>Resources/assets/x/y.asset</c>).</para>
    /// <para><see cref="Exists"/> reads a generated list of paths (<c>Resources/AssetIndex.txt</c>, written by
    /// the Editor) so it never loads the asset itself. Loading is synchronous, as in Godot, and works on
    /// every platform including WebGL. Paths are matched exactly, case included, like a Godot export.</para>
    /// <para>Not thread-safe; call from the main thread, like the Godot API it replaces.</para>
    /// </remarks>
    public static class GodotRes
    {
        /// <summary>Prefix of every Godot resource path.</summary>
        public const string Prefix = "res://";

        /// <summary>Name of the generated index under <c>Resources</c> (without extension).</summary>
        public const string IndexName = "AssetIndex";

        private static HashSet<string>? _paths;

        /// <summary>Every <c>res://</c> path in the index, sorted ordinally. Empty when the index is missing.</summary>
        public static IReadOnlyCollection<string> Paths => Index();

        /// <summary>True when the index lists <paramref name="resPath"/>. Anything not starting with <c>res://</c> is false.</summary>
        public static bool Exists(string resPath) => resPath != null && Index().Contains(resPath);

        /// <summary>
        /// Loads the asset at <paramref name="resPath"/> as <typeparamref name="T"/>, or returns null when the
        /// path is unknown or the asset is not a <typeparamref name="T"/> (for example <c>Sprite</c> versus
        /// <c>Texture2D</c> of the same image; both load from the same path).
        /// </summary>
        public static T? Load<T>(string resPath) where T : UnityEngine.Object
        {
            if (!Exists(resPath)) return null;
            return Resources.Load<T>(ToResourcesPath(resPath));
        }

        /// <summary>Returns the text of a json, csv, txt or md asset, or null when the path is unknown.</summary>
        public static string? LoadText(string resPath) => Load<TextAsset>(resPath)?.text;

        /// <summary>Loads the Phase 4 TMP asset generated beside a Godot TTF or OTF source font.</summary>
        public static TMP_FontAsset? LoadTmpFont(string resPath) =>
            Exists(resPath) ? Resources.Load<TMP_FontAsset>(ToResourcesPath(resPath) + " SDF") : null;

        /// <summary>
        /// Converts <c>res://assets/x/y.ext</c> to the <c>Resources.Load</c> path <c>assets/x/y</c>.
        /// Only the final extension is removed, so <c>a.b.png</c> becomes <c>assets/a.b</c>.
        /// </summary>
        public static string ToResourcesPath(string resPath)
        {
            if (resPath == null || !resPath.StartsWith(Prefix, StringComparison.Ordinal))
                throw new ArgumentException("Not a res:// path: " + resPath, nameof(resPath));
            string path = resPath.Substring(Prefix.Length);
            int slash = path.LastIndexOf('/');
            int dot = path.LastIndexOf('.');
            return dot > slash ? path.Substring(0, dot) : path;
        }

        /// <summary>Forgets the cached index so the next call reads it again (after the Editor rewrites it).</summary>
        public static void Invalidate() => _paths = null;

        /// <summary>Loads the index once; a missing index gives an empty set rather than an error.</summary>
        private static HashSet<string> Index()
        {
            if (_paths != null) return _paths;
            var set = new HashSet<string>(StringComparer.Ordinal);
            var text = Resources.Load<TextAsset>(IndexName);
            if (text != null)
            {
                foreach (string line in text.text.Split('\n'))
                {
                    string p = line.Trim();
                    if (p.Length > 0) set.Add(p);
                }
            }
            _paths = set;
            return set;
        }
    }
}
