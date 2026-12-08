#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Runs <see cref="AxPhysicsWorld"/> in play: <see cref="AxPhysicsWorld.BeginTick"/> before every other script's
    /// fixed update. Without it no area ever reports a body, so hazards, pickups and finish lines stay inert.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class AxPhysicsDriver : MonoBehaviour
    {
        /// <summary>Switches the driver off for a test that needs the world left unstepped or steps it itself.</summary>
        public static bool Suspended;

        /// <summary>Creates the single driver object, which survives scene changes.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            Suspended = false;
            var go = new GameObject("AxPhysicsDriver") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<AxPhysicsDriver>();
            go.AddComponent<AxPhysicsTickEnd>();
        }

        /// <summary>Delivers the previous step's area signals and pending node moves.</summary>
        private void FixedUpdate()
        {
            if (Suspended) return;
            AxCollisionNode2D.SyncAll();
            AxPhysicsWorld.BeginTick();
        }
    }
}
