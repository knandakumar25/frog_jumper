#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Invulnerable nonblocking crossing presentation.</summary>
    public sealed class AegisCivilian : MonoBehaviour
    {
        private Vector2 _position;

        public Vector2 Position
        {
            get => _position;
            set
            {
                _position = value;
                transform.localPosition = Phase11Helper.ToUnity(value.x, value.y);
            }
        }

        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            Position = new Vector2(Mathf.Min(_position.x + 78f * dt, 27300f), 600f);
        }
    }
}
