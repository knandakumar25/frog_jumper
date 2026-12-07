using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>
    /// Converts Godot <c>SpriteFrames</c> resources (<c>assets/**/*.tres</c> in the Godot checkout) into
    /// Unity: it slices each atlas PNG into the same rectangles and writes a <see cref="SpriteFramesData"/>
    /// asset with the same animations, speeds, loop flags and frame order.
    /// </summary>
    /// <remarks>
    /// <para>Godot rectangles have their origin at the top left; Unity's sprite rectangles start at the
    /// bottom left, so <c>y_unity = textureHeight - y - height</c>. Every slice has a centre pivot, as
    /// Godot's <c>AnimatedSprite2D</c> draws centred frames.</para>
    /// <para>Slice ids are deterministic (a hash of the atlas path and the Godot sub-resource id), so
    /// running the converter again changes no GUID and, when nothing differs, reimports nothing.</para>
    /// <para>The <c>.tres</c> files are read from the Godot reference checkout (<c>reference/godot/</c>); they are not copied
    /// into Unity. Run: <c>unity command script eval 'AxiomForce.Editor.SpriteFramesConverter.ConvertAll();'</c>.</para>
    /// </remarks>
    public static class SpriteFramesConverter
    {
        private const string ResourcesRoot = "Assets/AxiomForce/Resources/";

        /// <summary>The Godot reference checkout: the <c>reference/godot</c> copy inside <c>axiom_force_unity</c>.</summary>
        public static string DefaultGodotRoot() =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "reference", "godot"));

        /// <summary>Converts every SpriteFrames <c>.tres</c> under <c>&lt;godotRoot&gt;/assets</c>. Returns the number converted.</summary>
        public static int ConvertAll(string? godotRoot = null)
        {
            godotRoot ??= DefaultGodotRoot();
            string assets = Path.Combine(godotRoot, "assets");
            int n = 0;
            foreach (string tres in Directory.EnumerateFiles(assets, "*.tres", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
            {
                if (!File.ReadAllText(tres).Contains("type=\"SpriteFrames\"")) continue;
                string resPath = "res://" + tres.Substring(godotRoot.Length).TrimStart('\\', '/').Replace('\\', '/');
                Convert(File.ReadAllText(tres), resPath);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"AxiomForce SpriteFramesConverter: converted {n} SpriteFrames file(s).");
            return n;
        }

        /// <summary>Converts one SpriteFrames file (given as text and its Godot path) and writes the <c>.asset</c> beside the atlas.</summary>
        public static SpriteFramesData Convert(string tresText, string tresResPath)
        {
            GodotSpriteFrames parsed = GodotSpriteFramesParser.Parse(tresText);

            // 1. Slice each atlas into the rectangles Godot's AtlasTexture sub-resources name.
            foreach (var group in parsed.Regions.GroupBy(r => r.AtlasResPath))
                SliceAtlas(ResourcesRoot + group.Key.Substring(GodotRes.Prefix.Length), group.ToList());

            // 2. Look the new sprites up by name, per atlas.
            var sprites = new Dictionary<string, Sprite>();
            foreach (var r in parsed.Regions)
            {
                string atlasPath = ResourcesRoot + r.AtlasResPath.Substring(GodotRes.Prefix.Length);
                var byName = AssetDatabase.LoadAllAssetRepresentationsAtPath(atlasPath).OfType<Sprite>().ToDictionary(s => s.name);
                sprites[r.Id] = byName[r.Id];
            }

            // 3. Write (or update in place, keeping the asset's GUID) the SpriteFramesData.
            string assetPath = ResourcesRoot + tresResPath.Substring(GodotRes.Prefix.Length);
            assetPath = assetPath.Substring(0, assetPath.Length - ".tres".Length) + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<SpriteFramesData>(assetPath);
            bool isNew = data == null;
            if (isNew) data = ScriptableObject.CreateInstance<SpriteFramesData>();
            data!.sourceResPath = tresResPath;
            data.animations = parsed.Animations.Select(a => new SpriteFramesData.Animation
            {
                name = a.Name,
                speed = a.Speed,
                loop = a.Loop,
                frames = a.Frames.Select(f => new SpriteFramesData.Frame { sprite = sprites[f.RegionId], duration = f.Duration }).ToList(),
            }).ToList();
            if (isNew) AssetDatabase.CreateAsset(data, assetPath); else EditorUtility.SetDirty(data);
            return data;
        }

        /// <summary>
        /// Cuts <paramref name="atlasPath"/> into one sprite per region (Godot's top-left rectangles flipped to
        /// Unity's bottom-left origin). Does nothing when the texture already has exactly these slices.
        /// </summary>
        private static void SliceAtlas(string atlasPath, List<GodotAtlasRegion> regions)
        {
            var importer = (TextureImporter?)AssetImporter.GetAtPath(atlasPath)
                ?? throw new FileNotFoundException("Atlas not imported: " + atlasPath);

            // The marker makes GodotAssetImport keep Multiple mode instead of resetting to Single.
            if (importer.userData != GodotAssetImport.SlicedMarker)
            {
                importer.userData = GodotAssetImport.SlicedMarker;
                importer.SaveAndReimport();
            }

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            importer.GetSourceTextureWidthAndHeight(out _, out int textureHeight);

            var wanted = regions.Select(r => new SpriteRect
            {
                name = r.Id,
                rect = new Rect(r.X, textureHeight - r.Y - r.Height, r.Width, r.Height),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = StableId(atlasPath + "#" + r.Id),
            }).ToArray();

            var current = provider.GetSpriteRects();
            bool same = current.Length == wanted.Length && wanted.All(w =>
                current.Any(c => c.name == w.name && c.rect == w.rect && c.spriteID == w.spriteID));
            if (same) return;

            provider.SetSpriteRects(wanted);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                .SetNameFileIdPairs(wanted.Select(w => new SpriteNameFileIdPair(w.name, w.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        /// <summary>A fixed GUID derived from <paramref name="key"/>, so repeated runs produce identical sprite ids.</summary>
        private static GUID StableId(string key)
        {
            byte[] hash = MD5.Create().ComputeHash(Encoding.UTF8.GetBytes(key));
            return new GUID(string.Concat(hash.Select(b => b.ToString("x2"))));
        }
    }
}
