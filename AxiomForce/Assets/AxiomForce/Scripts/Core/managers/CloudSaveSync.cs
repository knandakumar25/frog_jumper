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
using System.Threading.Tasks;

/// <summary>One signed-in player's files in cloud storage. A false or null answer means it could not be done now.</summary>
public interface ICloudFiles
{
    /// <summary>The names of the player's files, or null when they cannot be listed.</summary>
    Task<IReadOnlyList<string>?> ListAsync();
    /// <summary>Reads a file. A missing file is a successful read with no text.</summary>
    Task<(bool Ok, string? Text)> ReadAsync(string name);
    /// <summary>Creates or replaces a file.</summary>
    Task<bool> WriteAsync(string name, string text);
    /// <summary>Removes a file; true also when there was none.</summary>
    Task<bool> DeleteAsync(string name);
}

/// <summary>
/// Copies the save files of a <see cref="LocalSaveStore"/> folder to and from the player's cloud files.
/// It remembers (in <c>sync.json</c>) what each file looked like when both sides last agreed, so it can
/// tell which side changed since. When both changed, the one saved later wins and the other is kept
/// beside it as <c>.conflict</c>. Calls resume on the caller's thread, which the game's cloud needs.
/// </summary>
public sealed class CloudSaveSync
{
    private const string AccountFile = "account.json";

    private readonly string folder;
    private readonly ICloudFiles cloud;
    /// <summary>File name to the hash both sides last held.</summary>
    private readonly Dictionary<string, string> synced = new();
    /// <summary>The next campaign number that neither side uses.</summary>
    private int nextFree;

    /// <summary>Reads what was last synced for this folder, creating the folder when missing.</summary>
    public CloudSaveSync(string folder, ICloudFiles cloud)
    {
        this.folder = folder;
        this.cloud = cloud;
        Directory.CreateDirectory(folder);
        try
        {
            if (File.Exists(StatePath) && JsonNode.Parse(File.ReadAllText(StatePath)) is JsonObject state)
                foreach (var (name, hash) in state)
                    synced[name] = hash!.GetValue<string>();
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            // An unreadable record only means every difference is treated as changed on both sides.
            synced.Clear();
        }
    }

    private string StatePath => Path.Combine(folder, "sync.json");

    /// <summary>
    /// Brings both sides together. Call before the folder is loaded, because it may replace files.
    /// False when the cloud could not be fully reached.
    /// </summary>
    public async Task<bool> PullAsync()
    {
        var listed = await cloud.ListAsync();
        if (listed == null) return false;
        var remote = new HashSet<string>(listed.Where(IsSaveName));
        var names = remote.Union(LocalNames()).Union(synced.Keys).ToList();
        nextFree = 1 + names.Select(SlotId).DefaultIfEmpty(0).Max();
        bool complete = true;
        foreach (string name in names)
        {
            string? theirs = null;
            if (remote.Contains(name))
            {
                var read = await cloud.ReadAsync(name);
                if (!read.Ok || read.Text == null) { complete = false; continue; }
                theirs = read.Text;
            }
            complete &= await MergeAsync(name, theirs);
        }
        return complete;
    }

    /// <summary>Sends what changed on this computer since the last agreement. It never downloads.</summary>
    public async Task<bool> PushAsync()
    {
        bool complete = true;
        foreach (string name in LocalNames().Union(synced.Keys).ToList())
        {
            string? mine = ReadLocal(name);
            synced.TryGetValue(name, out var last);
            if (Hash(mine) == last || (mine != null && !IsSave(mine))) continue;
            complete &= await SendAsync(name, mine);
        }
        return complete;
    }

    /// <summary>Settles one file that may differ between the two sides.</summary>
    private async Task<bool> MergeAsync(string name, string? theirs)
    {
        string? mine = ReadLocal(name);
        if (mine == theirs) { Remember(name, mine); return true; }
        synced.TryGetValue(name, out var last);
        bool takeCloud;
        bool complete = true;
        if (mine != null && !IsSave(mine))
        {
            // A damaged file here is repaired from the cloud, never sent to it.
            if (theirs == null || !IsSave(theirs)) return true;
            takeCloud = true;
        }
        else if (theirs != null && !IsSave(theirs))
        {
            if (mine == null) return true;
            takeCloud = false;
        }
        else if (Hash(mine) == last) takeCloud = true;
        else if (Hash(theirs) == last) takeCloud = false;
        // Deleted on one side and changed on the other: keep the progress.
        else if (mine == null) takeCloud = true;
        else if (theirs == null) takeCloud = false;
        else if (SlotId(name) > 0 && last == null && Field(mine, "created") != Field(theirs, "created"))
        {
            // Two different campaigns were given the same number while apart: keep both.
            string moved = $"slot_{nextFree++}.json";
            LocalSaveStore.WriteText(Path.Combine(folder, moved), mine);
            complete = await SendAsync(moved, mine);
            takeCloud = true;
        }
        else
        {
            // Account settings never synced from this computer are new defaults, so the cloud's stand.
            takeCloud = (name == AccountFile && last == null) ||
                string.CompareOrdinal(Field(theirs, "played"), Field(mine, "played")) > 0;
            File.WriteAllText(Path.Combine(folder, name + ".conflict"), takeCloud ? mine : theirs);
        }

        if (!takeCloud) return await SendAsync(name, mine) && complete;
        string path = Path.Combine(folder, name);
        if (theirs == null)
        {
            // The backup goes first, so it cannot bring the file back.
            File.Delete(path + ".bak");
            File.Delete(path);
        }
        else LocalSaveStore.WriteText(path, theirs);
        Remember(name, theirs);
        return complete;
    }

    /// <summary>Makes the cloud match one local file, which may be gone.</summary>
    private async Task<bool> SendAsync(string name, string? mine)
    {
        bool sent = mine == null ? await cloud.DeleteAsync(name) : await cloud.WriteAsync(name, mine);
        if (sent) Remember(name, mine);
        return sent;
    }

    /// <summary>Records that both sides now hold <paramref name="text"/> (or no file).</summary>
    private void Remember(string name, string? text)
    {
        string? hash = Hash(text);
        if (hash == null)
        {
            if (!synced.Remove(name)) return;
        }
        else
        {
            if (synced.TryGetValue(name, out var before) && before == hash) return;
            synced[name] = hash;
        }
        var state = new JsonObject();
        foreach (var (key, value) in synced) state[key] = value;
        LocalSaveStore.WriteText(StatePath, state.ToJsonString());
    }

    /// <summary>The save files present here, counting one that only has its backup.</summary>
    private IEnumerable<string> LocalNames() => Directory.GetFiles(folder)
        .Select(path => Path.GetFileName(path))
        .Select(name => name.EndsWith(".bak", StringComparison.Ordinal) ? name.Substring(0, name.Length - 4) : name)
        .Where(IsSaveName).Distinct();

    /// <summary>A file's text, from its backup when the file itself is gone. It does not block the store's writes.</summary>
    private string? ReadLocal(string name)
    {
        string path = Path.Combine(folder, name);
        if (!File.Exists(path)) path += ".bak";
        if (!File.Exists(path)) return null;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static bool IsSaveName(string name) => name == AccountFile || SlotId(name) > 0;

    /// <summary>The campaign number in <c>slot_N.json</c>, or 0.</summary>
    private static int SlotId(string name) =>
        name.StartsWith("slot_", StringComparison.Ordinal) && name.EndsWith(".json", StringComparison.Ordinal) &&
        int.TryParse(name.Substring(5, name.Length - 10), NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            ? id : 0;

    /// <summary>True when the text is a readable, integrity-checked save file.</summary>
    private static bool IsSave(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject file || file["version"] is not { } version)
                return false;
            int fileVersion = version.GetValue<int>();
            return fileVersion < LocalSaveStore.SignedFileVersion || LocalSaveStore.HasValidSignature(file);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// A time field of a save: a campaign's <c>created</c> or <c>played</c>, or the account file's
    /// <c>saved</c> (read for "played"). Empty when absent.
    /// </summary>
    private static string Field(string text, string name)
    {
        var file = JsonNode.Parse(text)!;
        var node = file["slot"] is JsonObject slot ? slot[name] : name == "played" ? file["saved"] : null;
        return node is JsonValue value && value.TryGetValue(out string? found) ? found : "";
    }

    private static string? Hash(string? text)
    {
        if (text == null) return null;
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }
}
