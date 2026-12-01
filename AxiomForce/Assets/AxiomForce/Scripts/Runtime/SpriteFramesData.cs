using System;
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The Unity form of a Godot <c>SpriteFrames</c> resource: named animations, each a list of sprites
    /// with a speed (frames per second), a loop flag and per-frame relative durations.
    /// </summary>
    /// <remarks>
    /// Created by the Editor converter (<c>AxiomForce.Editor.SpriteFramesConverter</c>) from the eight
    /// <c>assets/characters/rendered/*.tres</c> files and stored next to the atlas at
    /// <c>Resources/assets/characters/rendered/&lt;id&gt;.asset</c>. Load it with
    /// <c>GodotRes.Load&lt;SpriteFramesData&gt;("res://assets/characters/rendered/&lt;id&gt;.tres")</c>.
    /// Playback (Godot's <c>AnimatedSprite2D</c> timing) is Phase 5; this type only holds the data,
    /// with the same names, speeds, loop flags and frame order as the Godot file.
    /// </remarks>
    public sealed class SpriteFramesData : ScriptableObject
    {
        /// <summary>One frame: the sprite to show and its duration relative to one frame at the animation's speed.</summary>
        [Serializable]
        public sealed class Frame
        {
            /// <summary>The atlas slice shown by this frame (centre pivot, 100 pixels per unit).</summary>
            public Sprite? sprite;

            /// <summary>Godot's <c>duration</c>: 1.0 means one frame time at the animation's speed.</summary>
            public float duration = 1f;
        }

        /// <summary>One named animation.</summary>
        [Serializable]
        public sealed class Animation
        {
            /// <summary>Animation name, for example <c>running</c> or <c>sword_attack</c>.</summary>
            public string name = "";

            /// <summary>Frames per second (Godot's <c>speed</c>), for example 8, 12 or 26.666667.</summary>
            public float speed = 5f;

            /// <summary>True when the animation repeats.</summary>
            public bool loop = true;

            /// <summary>Frames in play order. A sprite can appear in several animations.</summary>
            public List<Frame> frames = new();
        }

        /// <summary>The Godot file this asset was converted from, for example <c>res://assets/characters/rendered/cyber_shogun.tres</c>.</summary>
        public string sourceResPath = "";

        /// <summary>All animations, in the order the Godot file lists them.</summary>
        public List<Animation> animations = new();

        /// <summary>Returns the animation called <paramref name="animationName"/>, or null when there is none.</summary>
        public Animation? Find(string animationName)
        {
            foreach (var a in animations)
                if (a.name == animationName) return a;
            return null;
        }
    }
}
