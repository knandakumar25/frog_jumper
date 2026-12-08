#nullable enable
using UnityEngine;
using UnityEngine.InputSystem;

namespace AxiomForce
{
    /// <summary>Answers whether this frame's mouse click or touch landed on a world object, as the original's per-node input handlers did.</summary>
    internal static class WorldTap
    {
        /// <summary>
        /// True when the primary pointer was pressed this frame inside <paramref name="local"/>, a rectangle in game pixels
        /// (y down) relative to <paramref name="target"/>. False without a pointer or a main camera.
        /// </summary>
        public static bool PressedOn(Transform target, Rect local)
        {
            var pointer = Pointer.current;
            var camera = Camera.main;
            if (pointer == null || camera == null || !pointer.press.wasPressedThisFrame) return false;
            Vector3 world = camera.ScreenToWorldPoint(pointer.position.ReadValue());
            Vector3 offset = target.InverseTransformPoint(new Vector3(world.x, world.y, target.position.z));
            // One Unity unit is 100 game pixels and the original's y axis points down.
            return local.Contains(new Vector2(offset.x * 100f, -offset.y * 100f));
        }
    }
}
