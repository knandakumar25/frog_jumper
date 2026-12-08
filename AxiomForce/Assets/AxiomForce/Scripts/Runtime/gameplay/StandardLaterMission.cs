#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Shared implementation for Missions 7-12 (Foundry Forge through Judgment Day), eliminating duplicated
    /// encounter, arena boss, terminal, and recovery plumbing while preserving each mission's exact ledger and layout.
    /// </summary>
    public abstract class StandardLaterMission<TProgress, TBoss> : LaterCodeLevel, IFiniteCombatHost
        where TProgress : class, ILaterMissionProgress, new()
        where TBoss : CampaignBossBase
    {
        public TProgress Progress { get; } = new TProgress();
        protected override ILaterMissionProgress Ledger => Progress;
        public bool CanExtract => Progress.CanExtract;
        public CyberShogun CombatPlayer => Player;
        public bool GameplaySuspended => _recovering || MissionComplete || Time.timeScale == 0f;
        public float EncounterRetirementDistance => 1600f;

        protected readonly List<WildfireEncounter> Encounters = new List<WildfireEncounter>();
        protected readonly List<WildfireRound> Rounds = new List<WildfireRound>();
        protected TBoss? Boss;
        protected bool BossSpawned;
        protected PalaceObjective? CoreTerminal;
        protected PalaceObjective? ExitTrigger;
        private readonly HashSet<string> _milestoneRewards = new HashSet<string>();
        private bool _recovering;

        /// <summary>
        /// Adds a coolant vent hazard under <c>Actors</c> at <paramref name="position"/> (game pixels). The original names these per
        /// mission (for example <c>CryoVent1</c>), and the second vent of a pair starts later in its cycle through
        /// <paramref name="startOffset"/> so the two never fire together.
        /// </summary>
        protected CoolantVent AddCoolantVent(string name, Vector2 position, float startOffset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var vent = go.AddComponent<CoolantVent>();
            vent.StartOffset = startOffset;
            vent.SetSpawnPosition(position);
            return vent;
        }

        protected abstract string BossName { get; }
        protected abstract Vector2 BossSpawnPosition { get; }
        protected abstract float ArenaEntryX { get; }
        protected abstract string BossPhasePrefix { get; }
        protected abstract string[] BossFormations { get; }

        /// <summary>The right edge of the boss defense area; boss support waves start anywhere between it and 20400.</summary>
        protected virtual float ArenaExitX => 24100f;

        protected override Vector2 StartPosition => new Vector2(200f, 554f);

        protected void AddEncounter(string id, Rect activation, (Vector2 Position, bool Gunner)[] members, bool manual = false)
        {
            var go = new GameObject("Encounter_" + id);
            go.transform.SetParent(Actors, false);
            var encounter = go.AddComponent<WildfireEncounter>();
            encounter.Id = id;
            encounter.Activation = activation;
            encounter.Members = members;
            encounter.Mission = this;
            // Boss support waves ignore their own rectangle and are started by UpdateMission across the whole arena.
            encounter.ManualActivation = manual || System.Array.IndexOf(BossFormations, id) >= 0;
            encounter.Acceptance = () => Progress.CanStartFormation(id);
            Encounters.Add(encounter);
        }

        public bool CommitObjective(string id)
        {
            if (GameplaySuspended || !Progress.CanComplete(id)) return false;
            bool completed = Progress.Complete(id);
            if (completed)
            {
                if (_milestoneRewards.Add(id)) Score.AddPoint();
                CurrentObjective = ComputeObjective();
            }
            return completed;
        }

        protected override void UpdateMission()
        {
            base.UpdateMission();
            if (GameplaySuspended || Player == null) return;

            // The original: accepted stages start their next finite wave anywhere within the defense arena.
            if (Player.GlobalPosition.x >= 20400f && Player.GlobalPosition.x <= ArenaExitX)
                foreach (var encounter in Encounters)
                    if (encounter.ManualActivation) encounter.Activate();

            var ids = Progress.ObjectiveIds;
            for (int i = 0; i < 9 && i < ids.Count; i++)
            {
                string id = ids[i];
                if (!Progress.Has(id) && Progress.CanComplete(id) && HasActionEvidence(id))
                    CommitObjective(id);
            }

            if (!BossSpawned && Player.GlobalPosition.x >= ArenaEntryX && Progress.Has(ids[8]))
                SpawnBoss();

            if (CoreTerminal != null && !CoreTerminal.Collected &&
                Vector2.Distance(Player.GlobalPosition, CoreTerminal.Position) < 120f)
                AcceptTerminal(CoreTerminal, ids[12], CommitObjective);

            if (ExitTrigger != null && Progress.CanExtract &&
                Vector2.Distance(Player.GlobalPosition, ExitTrigger.Position) < 140f)
                CompleteMission();
        }

        protected virtual void SpawnBoss()
        {
            BossSpawned = true;
            var go = new GameObject(BossName);
            go.transform.SetParent(Actors, false);
            Boss = go.AddComponent<TBoss>();
            Boss.SetSpawnPosition(BossSpawnPosition);
            Boss.Target = Player;
            Boss.PhaseAcceptance = stage => Progress.CanComplete(BossPhasePrefix + ":" + stage);
            Boss.BossHealthChanged += (curr, max, phase) =>
            {
                if (phase == 2 && !Progress.Has(BossPhasePrefix + ":1") && Progress.CanComplete(BossPhasePrefix + ":1"))
                    CommitObjective(BossPhasePrefix + ":1");
                else if (phase == 3 && !Progress.Has(BossPhasePrefix + ":2") && Progress.CanComplete(BossPhasePrefix + ":2"))
                    CommitObjective(BossPhasePrefix + ":2");
            };
            Boss.BossDefeated += () =>
            {
                if (!Progress.Has(BossPhasePrefix + ":3") && Progress.CanComplete(BossPhasePrefix + ":3"))
                    CommitObjective(BossPhasePrefix + ":3");
            };
            GetComponentInChildren<CyberCombatHud>()?.BindCampaignBoss(Boss);
        }

        public bool HasCombatEvent(string id) => Progress.Has(id);
        public void CompleteCombatEvent(string id) => Progress.Complete(id);
        public bool TryCompleteCombatEvent(string id) => !GameplaySuspended && Progress.Complete(id);
        public bool CanActivateEncounter(int members) => !GameplaySuspended && Encounters.Sum(e => e.LivingMembers) + members <= 6;
        public void RewardMember(string id) { if (Progress.Reward(id)) Score.AddPoint(); }

        public void LaunchRound(Vector2 origin, Vector2 heading, WildfireGunner source)
        {
            if (GameplaySuspended || heading.sqrMagnitude <= 0f) return;
            var go = new GameObject("WildfireRound");
            go.transform.SetParent(Actors, false);
            var round = go.AddComponent<WildfireRound>();
            round.Heading = heading;
            round.Source = source;
            round.Position = origin;
            Rounds.Add(round);
        }

        protected override void OnRecoveryStarting()
        {
            _recovering = true;
            ResetArenaAttempt(ref Boss, ref BossSpawned, BossPhasePrefix, BossFormations);
            foreach (var r in Rounds) if (r != null) Destroy(r.gameObject);
            Rounds.Clear();
            foreach (var e in Encounters) e.ResetIncomplete();
        }

        protected override void OnRecoveryCompleted() => _recovering = false;
    }
}
