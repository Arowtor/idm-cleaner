using System.Text.RegularExpressions;

namespace IdmCleaner.Core;

public enum TempCategory { Orphan, CompletedLeftover, Incomplete }

public sealed record TempFolderInfo(
    string FolderPath,
    string FolderName,
    string? EntryId,
    TempCategory Category,
    long SizeBytes,
    int FileCount,
    DateTime LastWrite);

/// <summary>
/// Scans IDM's temporary download parts (TempPath\DwnlData\&lt;user&gt;\&lt;name&gt;_&lt;id&gt;).
/// Each folder belongs to one download entry, identified by the trailing _&lt;id&gt;.
/// - Orphan: no such entry exists anymore (safe to delete).
/// - CompletedLeftover: entry exists and is completed; parts are redundant (safe).
/// - Incomplete: entry exists and is not completed; parts are resume data (keep).
/// </summary>
public static class TempScanner
{
    private static readonly Regex IdSuffix = new(@"_(\d+)$", RegexOptions.Compiled);

    public static List<TempFolderInfo> Scan(string tempRoot, IReadOnlyDictionary<string, int?> entryStatuses)
    {
        var result = new List<TempFolderInfo>();
        string dwnlData = Path.Combine(tempRoot, "DwnlData");
        if (!Directory.Exists(dwnlData)) return result;

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.None,
        };

        var folders = new List<string>();
        foreach (string userDir in Directory.EnumerateDirectories(dwnlData))
            folders.AddRange(Directory.EnumerateDirectories(userDir));

        var bag = new System.Collections.Concurrent.ConcurrentBag<TempFolderInfo>();
        Parallel.ForEach(folders, folder =>
        {
                string name = Path.GetFileName(folder);
                var m = IdSuffix.Match(name);
                string? id = m.Success ? m.Groups[1].Value : null;

                long size = 0;
                int count = 0;
                try
                {
                    foreach (string file in Directory.EnumerateFiles(folder, "*", options))
                    {
                        try { size += new FileInfo(file).Length; count++; }
                        catch { /* vanished */ }
                    }
                }
                catch { /* inaccessible */ }

                TempCategory category;
                if (id == null || !entryStatuses.TryGetValue(id, out int? status))
                    category = TempCategory.Orphan;
                else if (status == 3)
                    category = TempCategory.CompletedLeftover;
                else
                    category = TempCategory.Incomplete;

                DateTime lastWrite;
                try { lastWrite = Directory.GetLastWriteTime(folder); }
                catch { lastWrite = DateTime.MinValue; }

                bag.Add(new TempFolderInfo(folder, name, id, category, size, count, lastWrite));
        });
        result.AddRange(bag);
        result.Sort((a, b) => b.SizeBytes.CompareTo(a.SizeBytes));
        return result;
    }
}
