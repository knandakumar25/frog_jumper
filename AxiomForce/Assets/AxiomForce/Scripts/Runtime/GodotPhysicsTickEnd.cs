#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The closing half of <see cref="GodotPhysicsDriver"/>: after every other script's fixed update, sends node moves to
    /// the physics world and steps it.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class GodotPhysicsTickEnd : MonoBehaviour
    {
        /// <summary>Ends the physics tick unless a test has taken over stepping.</summary>
        private void FixedUpdate()
        {
            if (!GodotPhysicsDriver.Suspended) GodotPhysicsWorld.EndTick();
        }
    }
}
