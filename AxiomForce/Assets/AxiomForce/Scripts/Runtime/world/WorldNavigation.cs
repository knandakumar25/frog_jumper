#nullable enable
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Campaign menu/world handoff. Stores transitions before leaving.</summary>
    public static class WorldNavigation
    {
        public static async Task<string> ResumePath(int session, int progress, string operative)
        {
            var state = await WorldStorage.LoadAsync(session, progress, preferredOperative: operative);
            if (state == null) return LevelCatalog.ScenePath(1);
            if (state.Resume == "mission")
            {
                CampaignProgress.PrepareMission(state.Mission, state.Operative);
                return WorldMissionRouting.LaunchPath(state.Mission);
            }
            await WorldStorage.SaveAsync(session, state);
            return WorldCatalog.Scene;
        }

        public static async Task SelectEntrance(MonoBehaviour owner, int mission)
        {
            if (owner == null) return;
            int progress = Global.Instance?.UnlockedLevels ?? 1;
            if (mission < 1 || mission > progress || mission > LevelCatalog.Count) return;
            if (progress == 1 && mission == 1)
            {
                CampaignProgress.PrepareMission(1);
                FrontEndHost.Instance?.Load(WorldMissionRouting.LaunchPath(1));
                return;
            }
            int session = SessionManager.Instance?.CurrentSessionId ?? -1;
            try
            {
                var state = await WorldStorage.LoadAsync(session, progress) ?? WorldSave.AfterMission(Math.Max(1, progress - 1));
                state = state with { Resume = "world", Waypoint = WorldCatalog.Entrances[mission - 1].Position, CurrentCity = null };
                if (session > 0) await WorldStorage.SaveAsync(session, state);
                if (owner != null) FrontEndHost.Instance?.Load(WorldCatalog.Scene);
            }
            catch (Exception)
            {
                Debug.LogWarning(WorldText.Get("Save failed. Retry to continue."));
            }
        }
    }
}
