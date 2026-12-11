#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Physical action evidence shared by Missions 6-12.
    /// </summary>
    public abstract class LaterCodeLevel : CodeLevel
    {
        protected abstract ILaterMissionProgress Ledger { get; }
        private readonly HashSet<string> _requiredActions = new HashSet<string>();
        private readonly HashSet<string> _actions = new HashSet<string>();
        private readonly List<(string Id, string Tag, ProtectedCrossing Crossing)> _crossings =
            new List<(string, string, ProtectedCrossing)>();
        private LaterEnvironmentView? _environment;

        protected string EnvironmentFamily => MissionNumber switch
        {
            6 => "cyber_grave",
            7 => "foundry_forge",
            8 => "stratos_docks",
            9 => "spire_outer_hull",
            10 => "cyber_nexus",
            11 => "apex_bastion",
            _ => "judgment_day"
        };

        protected override void OnLevelReady()
        {
            AddPlatform(0f, WorldBounds.y - 60f, WorldBounds.width, 60f, PalaceSurface.Wall);
            var boundaries = MissionNumber == 6
                ? new[] { (8400f, "incubation_cleared"), (12900f, "coolant_override"), (17400f, "grid_phase"), (22400f, "siphon_contain") }
                : new[] { (4000f, Ledger.ObjectiveIds[0]), (9800f, Ledger.ObjectiveIds[3]),
                    (15800f, Ledger.ObjectiveIds[6]), (20300f, Ledger.ObjectiveIds[8]), (24600f, Ledger.ObjectiveIds[11]) };
            foreach (var (x, objective) in boundaries)
            {
                var go = new GameObject("Interlock_" + objective.Replace(':', '_'));
                go.transform.SetParent(Actors, false);
                var interlock = go.AddComponent<MissionInterlock2D>();
                interlock.Height = 600f - WorldBounds.y;
                interlock.Accepted = () => Ledger.Has(objective);
                interlock.SetSpawnPosition(new Vector2(x, 600f));
            }
        }

        protected override void BuildBackdrop()
        {
            var layer = new GameObject("BackdropLayer");
            layer.transform.SetParent(transform, false);
            // Behind the world and fixed to the screen, as the painted and skyline backdrops are; without the layer the
            // scenery sits at the level's first screen and slides out of view as the operative walks.
            layer.AddComponent<AxCanvasLayer>().Layer = -10;
            _environment = layer.AddComponent<LaterEnvironmentView>();
            _environment.Family = EnvironmentFamily;
        }

        protected override void UpdateBackdrop()
        {
            if (_environment != null && Camera != null)
                _environment.CameraX = Camera.GlobalPosition.x;
        }

        public bool HasActionEvidence(string id) => !_requiredActions.Contains(id) || _actions.Contains(id);

        protected bool AcceptTerminal(PalaceObjective terminal, string objective, Func<string, bool> commit)
        {
            if (!commit(objective))
            {
                ShowDialogue("TERMINAL LOCKED // " + ComputeObjective(), 2f);
                return false;
            }
            terminal.SetCollected();
            return true;
        }

        private bool ActionReady(string id)
        {
            if (MissionComplete || Player == null || Player.CurrentHealth <= 0f || Time.timeScale == 0f) return false;
            int index = Ledger.ObjectiveIds.ToList().IndexOf(id);
            return index >= 0 && Ledger.ObjectiveIds.Take(index).All(Ledger.Has);
        }

        protected AbilityGate AddObjectiveGate(string name, GateKind kind, Vector2 position, string objective)
        {
            _requiredActions.Add(objective);
            var size = new Vector2(kind == GateKind.RubbleWall || kind == GateKind.SonicLock ? 120f : 320f,
                position.y - WorldBounds.y);
            var gate = AddGate(name, kind, position, size);
            gate.ObjectiveId = objective;
            gate.Acceptance = () => ActionReady(objective);

            var lblGo = new GameObject("AbilityTarget");
            lblGo.transform.SetParent(gate.transform, false);
            lblGo.transform.localPosition = Phase11Helper.ToUnity(0f, -180f);
            var target = lblGo.AddComponent<TextMeshPro>();
            SetUpWorldLabel(target);
            target.alignment = TextAlignmentOptions.Center;
            target.color = new Color(0.467f, 0.937f, 1f);
            target.text = kind switch
            {
                GateKind.FireVent => "OCEANUS // DOUSE",
                GateKind.RubbleWall => "TITAN // SLAM",
                GateKind.SonicLock => "AURA // RESONATE",
                _ => "SURYA // CROSS WITH BULWARK"
            };

            if (kind == GateKind.HeatVent)
            {
                _crossings.Add((objective, LevelCatalog.Bulwark, new ProtectedCrossing(position.x - 184f,
                    position.x + 184f, WorldBounds.y + 46f, position.y - 30f, 80f)));
            }
            else
            {
                gate.GateCleared += () =>
                {
                    _actions.Add(objective);
                    if (kind == GateKind.FireVent) gate.SecureForEvacuation();
                };
            }
            return gate;
        }

        protected void TrackPhaseBoundary(CyberLaserGrid2D laser, string objective)
        {
            _requiredActions.Add(objective);
            var pos = Phase11Helper.ToUnity(laser.transform.localPosition.x * 100f, WorldBounds.y);
            laser.transform.localPosition = pos;
            laser.BeamLength = 600f - WorldBounds.y;
            laser.AlwaysActive = true;
            laser.Damage = 999f;
            float pixelX = laser.transform.localPosition.x * 100f;
            _crossings.Add((objective, LevelCatalog.Phase, new ProtectedCrossing(pixelX - 30f,
                pixelX + 30f, WorldBounds.y + 46f, 570f, 240f)));
        }

        protected override void UpdateMission()
        {
            foreach (var crossing in _crossings)
            {
                bool protectedNow = Player.AbilityTag == crossing.Tag &&
                    (crossing.Tag == LevelCatalog.Phase ? Player.IsPhased : Player.IsBulwarked);
                bool crossed = crossing.Crossing.Sample(Player.GlobalPosition.x, Player.GlobalPosition.y, protectedNow);
                if (crossed && ActionReady(crossing.Id)) _actions.Add(crossing.Id);
            }
        }

        protected void ClearTransientCombat()
        {
            foreach (var crossing in _crossings) crossing.Crossing.Reset();
            if (Actors == null) return;
            for (int i = Actors.childCount - 1; i >= 0; i--)
            {
                var child = Actors.GetChild(i);
                if (child.TryGetComponent<ICampaignProjectile>(out var proj)) proj.Cancel();
                else if (child.GetComponent<WildfireRound>() != null) Destroy(child.gameObject);
            }
        }

        protected void ResetArenaAttempt<T>(ref T? boss, ref bool spawned, string prefix, string[] formations)
            where T : MonoBehaviour
        {
            ClearTransientCombat();
            if (Ledger.Has(prefix + ":3")) return;
            Ledger.ResetArena(prefix, formations);
            if (boss != null) Destroy(boss.gameObject);
            boss = null;
            spawned = false;
            GetComponentInChildren<CyberCombatHud>()?.HideCampaignBoss();
        }
    }
}
