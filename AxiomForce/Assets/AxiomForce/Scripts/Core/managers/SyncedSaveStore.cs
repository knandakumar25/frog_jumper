#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// A player's saves on this computer, copied to their cloud. Every read and write uses the files, so
/// the game works without a connection. The cloud is merged in once, when the saves are first opened,
/// and changes are sent after each write. When there is no connection at opening, nothing is sent
/// until a later start has merged. Create it on the thread the cloud must be called from.
/// </summary>
public sealed class SyncedSaveStore : ISaveStore
{
    private readonly string folder;
    private readonly ICloudFiles? cloud;
    private readonly Func<long, Task<bool>>? submitScore;
    private readonly SynchronizationContext? context = SynchronizationContext.Current;
    private CloudSaveSync? sync;
    private Task<LocalSaveStore>? opening;
    private Task sending = Task.CompletedTask;
    private bool upload;
    private bool again;
    private long best;
    private long sentScore;

    /// <param name="folder">A folder holding only this player's saves.</param>
    /// <param name="cloud">The player's cloud files, or null when offline.</param>
    /// <param name="submitScore">Sends the best campaign score to the leaderboard; null when offline.</param>
    public SyncedSaveStore(string folder, ICloudFiles? cloud, Func<long, Task<bool>>? submitScore = null)
    {
        this.folder = folder;
        this.cloud = cloud;
        this.submitScore = submitScore;
    }

    /// <summary>Completes when everything queued for the cloud has been tried.</summary>
    public Task Settled => sending;

    public async Task<IReadOnlyList<SaveSlot>> ListSlotsAsync() => await (await Open()).ListSlotsAsync();

    public async Task<SlotSnapshot?> GetSlotAsync(int slotId) => await (await Open()).GetSlotAsync(slotId);

    public async Task<Dictionary<string, string>> GetAccountDocsAsync() => await (await Open()).GetAccountDocsAsync();

    public async Task<SaveSlot> CreateSlotAsync(string character)
    {
        var slot = await (await Open()).CreateSlotAsync(character);
        Changed();
        return slot;
    }

    public async Task<CommitResult> CommitAsync(int slotId, SlotCommit commit)
    {
        LocalSaveStore local;
        try { local = await Open(); }
        catch (SaveStoreException error) { return new CommitResult(CommitOutcome.Failed, null, error.Message); }
        var result = await local.CommitAsync(slotId, commit);
        if (result.Outcome != CommitOutcome.Committed) return result;
        if (result.Snapshot != null) best = Math.Max(best, result.Snapshot.Slot.TotalScore);
        Changed();
        return result;
    }

    public async Task<bool> DeleteSlotAsync(int slotId)
    {
        bool deleted = await (await Open()).DeleteSlotAsync(slotId);
        Changed();
        return deleted;
    }

    public async Task<int> DeleteAllSlotsAsync()
    {
        int deleted = await (await Open()).DeleteAllSlotsAsync();
        Changed();
        return deleted;
    }

    public async Task PutAccountDocAsync(string key, string json)
    {
        await (await Open()).PutAccountDocAsync(key, json);
        Changed();
    }

    /// <summary>The loaded files; a failed opening is tried again by the next call.</summary>
    private Task<LocalSaveStore> Open()
    {
        if (opening is { IsFaulted: true }) opening = null;
        return opening ??= OpenAsync();
    }

    private async Task<LocalSaveStore> OpenAsync()
    {
        if (cloud != null)
        {
            try
            {
                sync = new CloudSaveSync(folder, cloud);
                upload = await sync.PullAsync();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The files still load below; the merge is tried again at the next start.
                upload = false;
            }
        }
        var local = new LocalSaveStore(folder);
        var slots = await local.ListSlotsAsync();
        best = slots.Select(slot => slot.TotalScore).DefaultIfEmpty(0).Max();
        Changed();
        return local;
    }

    /// <summary>Queues a send on the creating thread; a commit may finish on another.</summary>
    private void Changed()
    {
        if (cloud == null && submitScore == null) return;
        if (context != null && SynchronizationContext.Current != context) context.Post(_ => Send(), null);
        else Send();
    }

    private void Send()
    {
        again = true;
        if (sending.IsCompleted) sending = SendAsync();
    }

    /// <summary>Sends until nothing new arrived meanwhile. What fails is sent after the next change or start.</summary>
    private async Task SendAsync()
    {
        while (again)
        {
            again = false;
            try
            {
                if (upload && sync != null) await sync.PushAsync();
                long score = best;
                if (submitScore != null && ScoreGuard.IsPlausibleCampaignScore(score)
                    && score > sentScore && await submitScore(score))
                    sentScore = score;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException
                or SaveStoreException)
            {
            }
        }
    }
}
