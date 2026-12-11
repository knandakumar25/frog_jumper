#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// One player's saves as files in a folder: <c>slot_&lt;id&gt;.json</c> per campaign and
/// <c>account.json</c> for the account documents. It works with no connection. The commit rules are
/// <see cref="InMemorySaveStore"/>'s; this class only loads and writes. A change counts only once it
/// is on disk, and each write keeps the file before it as <c>.bak</c>.
/// </summary>
public sealed class LocalSaveStore : ISaveStore
{
    /// <summary>Format of both file kinds; a higher number was written by a newer game.</summary>
    internal const int SignedFileVersion = 2;
    private const int FileVersion = SignedFileVersion;
    private const string WriteFailed = "The save could not be written to this computer. Check the free space and retry.";
    private const string NewerGame = "This save was made by a newer game version.";
    private static readonly byte[] IntegrityKey = Encoding.UTF8.GetBytes("wardline-2157-local-save-integrity-v2");

    private readonly string folder;
    private readonly InMemorySaveStore rules = new();
    private readonly Dictionary<string, string> account = new();
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <summary>Loads the folder, creating it when missing.</summary>
    /// <param name="folder">A folder holding only this player's saves.</param>
    /// <exception cref="SaveStoreException">The folder cannot be used, or holds a newer game's save.</exception>
    public LocalSaveStore(string folder)
    {
        this.folder = folder;
        try
        {
            Directory.CreateDirectory(folder);
            Load();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SaveStoreException("The saves on this computer could not be read.");
        }
    }

    public Task<IReadOnlyList<SaveSlot>> ListSlotsAsync() => rules.ListSlotsAsync();

    public Task<SlotSnapshot?> GetSlotAsync(int slotId) => rules.GetSlotAsync(slotId);

    public Task<Dictionary<string, string>> GetAccountDocsAsync()
    {
        lock (account) return Task.FromResult(new Dictionary<string, string>(account));
    }

    public Task<SaveSlot> CreateSlotAsync(string character) => Locked(async () =>
    {
        var slot = await rules.CreateSlotAsync(character).ConfigureAwait(false);
        try
        {
            // The account file goes first: a number that was handed out is never handed out again.
            WriteAccount();
            WriteSlot(slot.Id);
        }
        catch (SaveStoreException)
        {
            rules.Restore(slot.Id, null);
            throw;
        }
        return slot;
    });

    public Task<CommitResult> CommitAsync(int slotId, SlotCommit commit) => Locked(async () =>
    {
        var before = rules.Capture(slotId);
        var result = await rules.CommitAsync(slotId, commit).ConfigureAwait(false);
        if (result.Outcome != CommitOutcome.Committed) return result;
        try { WriteSlot(slotId); }
        catch (SaveStoreException error)
        {
            rules.Restore(slotId, before);
            return new CommitResult(CommitOutcome.Failed, null, error.Message);
        }
        return result;
    });

    public Task<bool> DeleteSlotAsync(int slotId) => Locked(() => Task.FromResult(Delete(slotId)));

    public Task<int> DeleteAllSlotsAsync() => Locked(() => Task.FromResult(rules.SlotIds.Count(Delete)));

    public Task PutAccountDocAsync(string key, string json) => Locked(() =>
    {
        lock (account)
        {
            bool had = account.TryGetValue(key, out var before);
            account[key] = json;
            try { WriteAccount(); }
            catch (SaveStoreException)
            {
                if (had) account[key] = before!;
                else account.Remove(key);
                throw;
            }
        }
        return Task.FromResult(true);
    });

    /// <summary>Runs one change at a time.</summary>
    private async Task<T> Locked<T>(Func<Task<T>> change)
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try { return await change().ConfigureAwait(false); }
        finally { gate.Release(); }
    }

    private string SlotPath(int id) => Path.Combine(folder, $"slot_{id}.json");

    private string AccountPath => Path.Combine(folder, "account.json");

    /// <summary>Removes a slot's files and memory. The backup goes first, so it cannot bring the slot back.</summary>
    private bool Delete(int slotId)
    {
        if (rules.Capture(slotId) == null) return false;
        try
        {
            File.Delete(SlotPath(slotId) + ".bak");
            File.Delete(SlotPath(slotId));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SaveStoreException("The campaign could not be deleted. Retry.");
        }
        rules.Restore(slotId, null);
        return true;
    }

    /// <summary>Reads every file. An unreadable file falls back to its backup, else is left untouched and skipped.</summary>
    private void Load()
    {
        var saved = Read(AccountPath);
        if (saved?["docs"] is JsonObject docs)
            foreach (var (key, value) in docs)
                account[key] = value!.GetValue<string>();

        int highest = 0;
        // A slot whose main file is gone or damaged may still have its backup.
        var ids = Directory.GetFiles(folder, "slot_*.json*")
            .Select(path => Path.GetFileName(path).Split('.')[0].Substring("slot_".Length))
            .Select(text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? id : 0)
            .Where(id => id > 0).Distinct();
        foreach (int id in ids)
        {
            highest = Math.Max(highest, id);
            var file = Read(SlotPath(id));
            if (file != null && SlotFrom(id, file) is { } state)
                rules.Restore(id, state);
        }
        rules.NextId = Math.Max(highest + 1, saved?["nextId"]?.GetValue<int>() ?? 1);
    }

    /// <summary>The first of the file and its backup that holds a readable save, or null.</summary>
    private static JsonObject? Read(string path)
    {
        foreach (string candidate in new[] { path, path + ".bak" })
        {
            if (!File.Exists(candidate)) continue;
            try
            {
                if (JsonNode.Parse(File.ReadAllText(candidate)) is not JsonObject file ||
                    file["version"] is not { } version) continue;
                int fileVersion = version.GetValue<int>();
                // Loading it as it stands, or the backup, would later overwrite newer progress.
                if (fileVersion > FileVersion) throw new SaveStoreException(NewerGame);
                if (fileVersion >= SignedFileVersion && !HasValidSignature(file)) continue;
                return file;
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException) { }
        }
        return null;
    }

    /// <summary>A slot's contents from its file, or null when fields are missing or of the wrong kind.</summary>
    private static InMemorySaveStore.SlotState? SlotFrom(int id, JsonObject file)
    {
        try
        {
            var row = file["slot"]!;
            var slot = new SaveSlot(id, row["character"]!.GetValue<string>(), row["level"]!.GetValue<int>(),
                row["score"]!.GetValue<long>(), row["collectables"]!.GetValue<int>(),
                row["created"]!.GetValue<string>(), row["played"]!.GetValue<string>(), row["revision"]!.GetValue<long>());
            var docs = file["docs"]!.AsObject().ToDictionary(pair => pair.Key,
                pair => new SlotDoc(pair.Value!["schema"]!.GetValue<int>(), pair.Value["json"]!.GetValue<string>()));
            var receipts = file["receipts"]!.AsObject().ToDictionary(pair => pair.Key,
                pair => (pair.Value!["kind"]!.GetValue<string>(), pair.Value["json"]!.GetValue<string>()));
            return new InMemorySaveStore.SlotState(slot, docs, receipts);
        }
        catch (Exception error) when (error is InvalidOperationException or FormatException or NullReferenceException)
        {
            return null;
        }
    }

    /// <summary>Writes one slot's file. Documents are kept as text so they return exactly as given.</summary>
    private void WriteSlot(int id)
    {
        var state = rules.Capture(id)!;
        var row = state.Row;
        var docs = new JsonObject();
        foreach (var (key, doc) in state.Docs)
            docs[key] = new JsonObject { ["schema"] = doc.SchemaVersion, ["json"] = doc.Json };
        var receipts = new JsonObject();
        foreach (var (token, receipt) in state.Receipts)
            receipts[token] = new JsonObject { ["kind"] = receipt.Kind, ["json"] = receipt.Json };
        Write(SlotPath(id), new JsonObject
        {
            ["version"] = FileVersion,
            ["slot"] = new JsonObject
            {
                ["character"] = row.Character, ["level"] = row.CurrentLevel, ["score"] = row.TotalScore,
                ["collectables"] = row.Collectables, ["created"] = row.CreatedAt, ["played"] = row.LastPlayed,
                ["revision"] = row.Revision,
            },
            ["docs"] = docs,
            ["receipts"] = receipts,
        });
    }

    private void WriteAccount()
    {
        var docs = new JsonObject();
        lock (account)
            foreach (var (key, json) in account)
                docs[key] = json;
        Write(AccountPath, new JsonObject
        {
            ["version"] = FileVersion, ["nextId"] = rules.NextId,
            // CloudSaveSync keeps the later of two diverged account files.
            ["saved"] = DateTime.UtcNow.ToString("O"), ["docs"] = docs,
        });
    }

    private static void Write(string path, JsonObject content)
    {
        content["hmac"] = ComputeHmac(content.ToJsonString());
        WriteText(path, content.ToJsonString());
    }

    internal static bool HasValidSignature(JsonObject file)
    {
        if (file["hmac"] is not JsonValue hmacNode || !hmacNode.TryGetValue(out string? expected)
            || string.IsNullOrEmpty(expected))
            return false;
        var unsigned = JsonNode.Parse(file.ToJsonString())!.AsObject();
        unsigned.Remove("hmac");
        string actual = ComputeHmac(unsigned.ToJsonString());
        return FixedTimeEquals(actual, expected);
    }

    private static string ComputeHmac(string payload)
    {
        using var hmac = new HMACSHA256(IntegrityKey);
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        int diff = 0;
        for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }

    /// <summary>Writes beside the file, then swaps it in, so a crash cannot leave half a save.</summary>
    internal static void WriteText(string path, string content)
    {
        try
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, content);
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SaveStoreException(WriteFailed);
        }
    }
}
