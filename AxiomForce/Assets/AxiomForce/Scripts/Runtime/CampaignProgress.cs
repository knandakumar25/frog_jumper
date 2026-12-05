using System.Threading.Tasks;

namespace AxiomForce
{
    /// <summary>Connects the campaign rules to Unity's runtime progress and the selected account slot.</summary>
    public static class CampaignProgress
    {
        /// <summary>Creates a new starter slot, then rebuilds the live roster at Mission 1.</summary>
        public static async Task<int> StartNewCampaignAsync()
        {
            var sessions = SessionManager.Instance;
            if (sessions == null) return -1;
            long account = sessions.AccountGeneration;
            int id = await sessions.CreateNewSessionAsync(OperativeRoster.Starter);
            if (id <= 0) return id;
            if (!IsSelected(sessions, account, id)) return -1;

            if (Global.Instance is { } global)
            {
                global.UnlockedLevels = 1;
                global.SelectedCharacter = OperativeRoster.Starter;
                global.ReachedFinish = false;
            }
            PrepareMission(1);
            return id;
        }

        /// <summary>Rebuilds the mission roster, honors a deployed operative, and retains the highest unlocked level.</summary>
        public static OperativeRoster PrepareMission(int mission, string? preferredOperative = null)
        {
            int level = LevelCatalog.Clamp(mission);
            var roster = OperativeRoster.BeginLevel(level);
            var global = Global.Instance;
            preferredOperative ??= global?.SelectedCharacter;
            if (!string.IsNullOrWhiteSpace(preferredOperative)) roster.SetActive(preferredOperative);
            if (global != null)
            {
                global.SelectedCharacter = roster.Active;
                if (level > global.UnlockedLevels) global.UnlockedLevels = level;
            }
            return roster;
        }

        /// <summary>Loads the selected campaign and resolves its saved mission or Los Angeles entry scene.</summary>
        public static async Task<string?> ResumeCampaignAsync(int sessionId)
        {
            var sessions = SessionManager.Instance;
            if (sessions == null) return null;
            long account = sessions.AccountGeneration;
            var store = sessions.ActiveStore;
            if (!await sessions.LoadSessionAsync(sessionId) || !IsSelected(sessions, account, sessionId)) return null;

            SlotSnapshot snapshot;
            try
            {
                snapshot = await WorldStorage.ResolveCampaignContinueAsync(sessionId, store);
            }
            catch (System.Exception error) when ((error is SaveStoreException or System.InvalidOperationException)
                && !IsSelected(sessions, account, sessionId))
            {
                return null;
            }
            if (!IsSelected(sessions, account, sessionId)) return null;

            int progress = LevelCatalog.Clamp(snapshot.Slot.CurrentLevel);
            var state = WorldStorage.Read(snapshot);
            if (Global.Instance is { } global)
            {
                global.UnlockedLevels = progress;
                global.ReachedFinish = false;
            }
            PrepareMission(progress, snapshot.Slot.Character);
            if (state == null) return LevelCatalog.ScenePath(1);
            if (state.Resume != "mission") return WorldCatalog.Scene;
            PrepareMission(state.Mission, state.Operative);
            return WorldMissionRouting.LaunchPath(state.Mission);
        }

        /// <summary>Verifies both the identity and the selected slot after an asynchronous step.</summary>
        private static bool IsSelected(SessionManager sessions, long account, int slot) =>
            sessions != null && sessions.AccountGeneration == account && sessions.CurrentSessionId == slot;

        /// <summary>Awaits the receipt-bearing campaign settlement before advancing the live mission selection.</summary>
        public static async Task<CompletionSaveResult> CompleteMissionAsync(int completedMission, int points, string runToken, int sessionId)
        {
            var sessions = SessionManager.Instance;
            long? account = sessions?.AccountGeneration;
            string operative = Global.Instance?.SelectedCharacter ?? OperativeRoster.Current.Active;
            var result = await CampaignSettlement.SaveAsync(sessionId, completedMission, points, runToken,
                store: sessions?.ActiveStore, operative: operative);

            // The initiating Unity context resumes this method on the main thread after the store settles.
            if (account.HasValue && (sessions == null || sessions.AccountGeneration != account.Value))
                return new(CompletionSaveStatus.Failed, Error: "The account changed before the save completed.");
            bool currentSlot = sessions == null || (sessionId <= 0 ? sessions.CurrentSessionId <= 0 : sessions.CurrentSessionId == sessionId);
            if (currentSlot && result.Status != CompletionSaveStatus.Failed && LevelCatalog.HasNext(completedMission))
                Global.Instance?.UnlockNextLevel(completedMission);
            return result;
        }
    }
}
