#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>One finite authored group; crossing its activation rectangle starts it once.</summary>
    public sealed class WildfireEncounter : MonoBehaviour
    {
        public string Id = "";
        public Rect Activation;
        public (Vector2 Position, bool Gunner)[] Members = Array.Empty<(Vector2, bool)>();
        public IFiniteCombatHost Mission = null!;
        public bool ManualActivation;
        public float GunnerWarningDuration = 1.1f;
        public float GunnerRecoveryDuration = 2.1f;
        public float SentryWarningDuration = 0.8f;
        public Func<bool>? Acceptance;

        public bool Active { get; private set; }
        public bool Completed => Mission != null && Mission.HasCombatEvent("encounter:" + Id);
        public int LivingMembers => Active ? Members.Length - _dead.Count : 0;
        public int RemainingMembers => Completed ? 0 : Members.Length - _dead.Count;

        private readonly HashSet<int> _dead = new HashSet<int>();
        private int _generation;

        private void FixedUpdate() => StepPhysics(GodotPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (Mission == null || Mission.GameplaySuspended) return;
            RetireIfRemote();
            if (!ManualActivation && !Active && !Completed && !Mission.GameplaySuspended &&
                Activation.Contains(Mission.CombatPlayer.GlobalPosition))
            {
                Activate();
            }
        }

        public void RetireIfRemote()
        {
            if (!ManualActivation && Mission != null && !Mission.GameplaySuspended && Active &&
                Mission.EncounterRetirementDistance > 0f &&
                Mathf.Abs(Mission.CombatPlayer.GlobalPosition.x - Activation.center.x) > Mission.EncounterRetirementDistance)
            {
                ResetIncomplete();
            }
        }

        public void Activate()
        {
            if (Active || Completed || Mission == null || Mission.GameplaySuspended ||
                Acceptance?.Invoke() == false || !Mission.CanActivateEncounter(Members.Length))
                return;
            Active = true;
            int generation = ++_generation;
            for (int i = 0; i < Members.Length; i++)
            {
                int index = i;
                var spec = Members[i];
                if (spec.Gunner)
                {
                    var go = new GameObject($"Gunner{i}");
                    go.transform.SetParent(transform, false);
                    var gunner = go.AddComponent<WildfireGunner>();
                    gunner.Target = Mission.CombatPlayer;
                    gunner.Mission = Mission;
                    gunner.WarningDuration = GunnerWarningDuration;
                    gunner.RecoveryDuration = GunnerRecoveryDuration;
                    gunner.SetSpawnPosition(spec.Position);
                    gunner.Defeated += () => MemberDefeated(index, generation);
                }
                else
                {
                    var go = new GameObject($"Sentry{i}");
                    go.transform.SetParent(transform, false);
                    var sentry = go.AddComponent<PalaceSentry>();
                    sentry.Target = Mission.CombatPlayer;
                    sentry.MaxHealth = 70f;
                    sentry.WarningDuration = SentryWarningDuration;
                    sentry.SetSpawnPosition(spec.Position);
                    sentry.Defeated += () => MemberDefeated(index, generation);
                }
            }
        }

        private void MemberDefeated(int index, int generation)
        {
            if (generation != _generation || !Active || !_dead.Add(index)) return;
            Mission.RewardMember($"{Id}:{index}");
            if (_dead.Count != Members.Length) return;
            if (Mission.TryCompleteCombatEvent("encounter:" + Id)) Active = false;
            else ResetIncomplete();
        }

        public void ResetIncomplete()
        {
            if (Completed) return;
            ++_generation;
            Active = false;
            _dead.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);
        }
    }
}
