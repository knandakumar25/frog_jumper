using System;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Loads operative and enemy <see cref="SpriteFramesData"/> atlases from <c>app://assets/characters/rendered</c>,
    /// returning an invisible placeholder with all expected animations when an atlas is absent.
    /// </summary>
    public static class OperativeVisuals
    {
        private static readonly string[] AnimationNames =
        {
            "default", "idle", "running", "jumping", "falling", "double_jump", "hit",
            "blade_dash", "sword_attack", "karate_attack", "finished",
        };

        private static readonly string[] OneShot = { "blade_dash", "sword_attack", "karate_attack", "hit" };

        private static SpriteFramesData? _placeholder;

        /// <summary>Path of the SpriteFrames resource for the named operative.</summary>
        public static string ResourcePath(string name) =>
            $"app://assets/characters/rendered/{OperativeRegistry.GetProfile(name).Id}.frames";

        /// <summary>Path of the selection-card portrait for the named operative.</summary>
        public static string PortraitPath(string name) =>
            $"app://assets/characters/rendered/{OperativeRegistry.GetProfile(name).Id}_portrait.png";

        /// <summary>Loads the named operative's animations, or the invisible placeholder when the art is missing.</summary>
        public static SpriteFramesData LoadFrames(string name) => LoadFramesAt(ResourcePath(name));

        /// <summary>Loads a SpriteFrames resource by path, or the invisible placeholder when missing.</summary>
        public static SpriteFramesData LoadFramesAt(string path) => TryLoadAt(path) ?? Placeholder;

        /// <summary>Loads the named operative's animations, or null when missing.</summary>
        public static SpriteFramesData? TryLoadFrames(string name) => TryLoadAt(ResourcePath(name));

        /// <summary>Converts an engine-free <see cref="OperativeColor"/> to a Unity <see cref="Color"/>.</summary>
        public static Color ToUnityColor(this OperativeColor c) => new(c.R, c.G, c.B, c.A);

        /// <summary>Shared placeholder defining all 11 animations with no frame textures.</summary>
        public static SpriteFramesData Placeholder => _placeholder ??= BuildPlaceholder();

        private static SpriteFramesData? TryLoadAt(string path) => AssetPaths.Load<SpriteFramesData>(path);

        private static SpriteFramesData BuildPlaceholder()
        {
            var data = ScriptableObject.CreateInstance<SpriteFramesData>();
            foreach (string name in AnimationNames)
            {
                data.animations.Add(new SpriteFramesData.Animation
                {
                    name = name,
                    speed = 5f,
                    loop = Array.IndexOf(OneShot, name) < 0,
                    frames = { new SpriteFramesData.Frame { sprite = null, duration = 1f } }
                });
            }
            return data;
        }
    }
}
