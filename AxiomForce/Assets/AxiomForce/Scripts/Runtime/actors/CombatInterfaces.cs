using UnityEngine;

namespace AxiomForce
{
    /// <summary>Implemented by enemies, destructibles, or bosses that can take player melee or deflected damage.</summary>
    public interface IDamageable
    {
        /// <summary>Applies <paramref name="damage"/> to the target.</summary>
        void TakeDamage(float damage);
    }

    /// <summary>Implemented by mission ability gates (Phase 11) notified when an operative uses a signature ability.</summary>
    public interface IAbilityGateReceiver
    {
        /// <summary>Notifies the gate of an ability <paramref name="tag"/> fired at <paramref name="origin"/> facing <paramref name="facingSign"/>.</summary>
        void ReceiveAbility(string tag, Vector2 origin, float facingSign);
    }
}
