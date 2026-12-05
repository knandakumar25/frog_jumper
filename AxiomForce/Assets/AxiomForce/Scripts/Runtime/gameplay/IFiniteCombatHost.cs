#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission boundary for finite encounters; keeps reusable enemies independent of any campaign level.</summary>
    public interface IFiniteCombatHost
    {
        CyberShogun CombatPlayer { get; }
        bool GameplaySuspended { get; }
        float EncounterRetirementDistance => 0f;
        bool HasCombatEvent(string id);
        void CompleteCombatEvent(string id);
        bool TryCompleteCombatEvent(string id)
        {
            CompleteCombatEvent(id);
            return HasCombatEvent(id);
        }
        bool CanActivateEncounter(int members);
        void RewardMember(string id);
        void LaunchRound(Vector2 origin, Vector2 heading, WildfireGunner source);
    }
}
