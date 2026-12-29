using System.Text.Json;

namespace IdmCleaner.Core;

/// <summary>What the one-click automation is allowed to do on its own.</summary>
public sealed class AutomationOptions
{
    /// <summary>Fix stored paths for files found elsewhere with exact name+size.</summary>
    public bool FixMovedPaths { get; set; } = true;

    /// <summary>Delete orphan + completed-leftover temp folders (never incomplete ones).</summary>
    public bool CleanSafeTemp { get; set; } = true;

    /// <summary>Also auto-delete NotFound list entries. OFF by default: needs human review.</summary>
    public bool DeleteNotFoundEntries { get; set; } = false;

    /// <summary>Auto-create/find IDM categories per source host and assign entries (JDownloader-style packages, inside IDM categories). OFF by default: it creates many host categories in IDM, so it is opt-in only.</summary>
    public bool AutoGroupBySource { get; set; } = false;
}

/// <summary>One source package: all entries downloaded from the same host.</summary>
public sealed record SourceGroup(string Host, List<string> EntryIds);

/// <summary>Groups entries by download source host (Referer/Host fields), like JDownloader packages.</summary>
public static class SourceGrouper
{
    public static List<SourceGroup> GroupByHost(IEnumerable<IdmEntry> entries, int minGroupSize = 2)
    {
        var byHost = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            string? host = !string.IsNullOrWhiteSpace(entry.Host) ? entry.Host.Trim().ToLowerInvariant()
                : (Uri.TryCreate(entry.Url, UriKind.Absolute, out var uri) ? uri.Host.ToLowerInvariant() : null);
            if (string.IsNullOrWhiteSpace(host)) continue;
            if (!byHost.TryGetValue(host, out var list)) { list = new List<string>(); byHost[host] = list; }
            list.Add(entry.Id);
        }
        return byHost
            .Where(kv => kv.Value.Count >= minGroupSize)
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => new SourceGroup(kv.Key, kv.Value))
            .ToList();
    }
}

public sealed record AutomationPlan(
    List<string> FixEntryIds,
    List<string> DeleteEntryIds,
    List<TempFolderInfo> TempFoldersToDelete)
{
    public bool IsEmpty => FixEntryIds.Count == 0 && DeleteEntryIds.Count == 0 && TempFoldersToDelete.Count == 0;
    public long TempBytesToFree => TempFoldersToDelete.Sum(t => t.SizeBytes);
}

/// <summary>
/// Pure decision logic for one-click automation. Safety rules are hard-coded:
/// Suspicious entries are NEVER touched automatically (manual confirmation only),
/// incomplete temp folders are NEVER deleted automatically, and NotFound entries
/// are only deleted when the user explicitly opted in.
/// </summary>
public static class AutomationPlanner
{
    public static AutomationPlan Build(
        IReadOnlyList<(string Id, MatchResult Result)> classified,
        IReadOnlyList<TempFolderInfo> tempFolders,
        AutomationOptions options)
    {
        var fix = new List<string>();
        var delete = new List<string>();
        foreach (var (id, result) in classified)
        {
            switch (result.Category)
            {
                case MatchCategory.FoundMoved when options.FixMovedPaths:
                    fix.Add(id);
                    break;
                case MatchCategory.NotFound when options.DeleteNotFoundEntries:
                    delete.Add(id);
                    break;
                // Found: nothing to do. Suspicious: manual confirmation only, never automatic.
            }
        }

        var temps = options.CleanSafeTemp
            ? tempFolders.Where(t => t.Category != TempCategory.Incomplete).ToList()
            : new List<TempFolderInfo>();

        return new AutomationPlan(fix, delete, temps);
    }
}

/// <summary>Persisted app preferences (settings.json next to the executable).</summary>
public sealed class AppSettings
{
    /// <summary>UI language code: "en" (default) or "fa".</summary>
    public string Language { get; set; } = "en";
    public bool AutoScanOnStart { get; set; } = true;
    public bool IncludeAllDrives { get; set; } = false;
    public AutomationOptions Automation { get; set; } = new();
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;

    public SettingsStore(string path) => _path = path;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path)) return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonOptions)
                   ?? new AppSettings();
        }
        catch { return new AppSettings(); }
    }

    public void Save(AppSettings settings)
    {
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(_path, JsonSerializer.Serialize(settings, JsonOptions));
    }
}
