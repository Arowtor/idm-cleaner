using System.Collections.Concurrent;

namespace IdmCleaner.Core;

/// <summary>
/// Everything-style in-memory index: file name (case-insensitive) -> hits.
/// Built by parallel level-by-level directory enumeration (all subfolders at
/// once, on multiple cores) — name/path/size only, no content crawling, so a
/// crowded download folder indexes in about a second.
/// </summary>
public sealed class FileIndex
{
    private readonly ConcurrentDictionary<string, ConcurrentBag<FileHit>> _byName =
        new(StringComparer.OrdinalIgnoreCase);
    private int _totalFiles;

    public int TotalFiles => _totalFiles;
    public bool UsedEverythingIndex { get; internal set; }

    public IReadOnlyList<FileHit> Lookup(string name)
    {
        if (!_byName.TryGetValue(name, out var bag)) return Array.Empty<FileHit>();
        // Sizes are resolved lazily (see Add): stat only the hits being matched,
        // not every indexed file. This is what makes indexing feel instant.
        var hits = bag.ToArray();
        foreach (var hit in hits) hit.EnsureSize();
        return hits;
    }

    public void Add(FileHit hit)
    {
        _byName.GetOrAdd(hit.Name, _ => new ConcurrentBag<FileHit>()).Add(hit);
        Interlocked.Increment(ref _totalFiles);
    }

    /// <summary>Roots of all ready fixed drives (e.g. C:\, D:\), for finding files moved anywhere.</summary>
    public static List<string> AllFixedDriveRoots() =>
        DriveInfo.GetDrives()
            .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
            .Select(d => d.Name)
            .ToList();

    public static FileIndex Build(IEnumerable<string> roots, IProgress<int>? progress = null)
    {
        var index = new FileIndex();
        var frontier = new ConcurrentBag<string>();
        // Drop roots that are covered by another root (e.g. main download folder
        // plus its Music/Video subfolders) so files are indexed exactly once.
        var normalized = roots
            .Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r))
            .Select(r => Path.GetFullPath(r.Trim()).TrimEnd('\\', '/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(r => r.Length)
            .ToList();
        var kept = new List<string>();
        foreach (var r in normalized)
        {
            bool covered = kept.Any(k => r.Equals(k, StringComparison.OrdinalIgnoreCase)
                || r.StartsWith(k + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            if (!covered) kept.Add(r);
        }
        foreach (var root in kept) frontier.Add(root);

        while (!frontier.IsEmpty)
        {
            var current = frontier.ToArray();
            frontier = new ConcurrentBag<string>();
            var next = frontier;
            Parallel.ForEach(current, dir =>
            {
                try
                {
                    foreach (var path in Directory.EnumerateFiles(dir))
                    {
                        // Name/path only here; size is stat'ed lazily on Lookup.
                        index.Add(new FileHit(path, Path.GetFileName(path), -1));
                    }
                }
                catch { /* inaccessible directory */ }

                try
                {
                    foreach (var sub in Directory.EnumerateDirectories(dir))
                        next.Add(sub);
                }
                catch { /* inaccessible directory */ }
            });
            progress?.Report(index.TotalFiles);
        }
        return index;
    }
}
