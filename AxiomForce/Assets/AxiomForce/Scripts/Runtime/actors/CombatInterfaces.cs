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

    /// <summary>Opt-in fortress boss controller seam (Phase 11 <c>AegisBossController</c>) for <see cref="CyberBossMech2D"/>.</summary>
    public interface IFortressBossController
    {
        /// <summary>Advances fortress boss logic by <paramref name="delta"/> seconds.</summary>
        void Tick(double delta);
        /// <summary>Resolves incoming or reflected damage against phase shields.</summary>
        float ResolveDamage(float currentHealth, float damage, bool reflected);
        /// <summary>Current fortress boss phase.</summary>
        int Phase { get; }
        /// <summary>True when mission gameplay is suspended (e.g. dialogue/cutscene).</summary>
        bool GameplaySuspended { get; }
        /// <summary>Explicitly owned player reference.</summary>
        CyberShogun? Player { get; }
        /// <summary>Cancels the active encounter attempt on defeat.</summary>
        void CancelAttempt();
    }
}
