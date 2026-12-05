using UnityEngine;
using UnityEngine.InputSystem;

namespace AxiomForce.Tests.Parity
{
    /// <summary>Removes the fixture's injected controller when the parity runner destroys its scene.</summary>
    public sealed class Phase7FixtureDevice : MonoBehaviour
    {
        /// <summary>The synthetic generic controller associated with this fixture.</summary>
        public InputDevice? Device { get; set; }

        /// <summary>Clears the device before the next parity scene starts.</summary>
        private void OnDestroy()
        {
            if (Device?.added == true) InputSystem.RemoveDevice(Device);
        }
    }
}
