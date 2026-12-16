namespace IdmCleaner.Core;

public static class Matcher
{
    public static MatchResult Classify(IdmEntry entry, FileIndex index)
    {
        // 1) IDM's own stored final path (EncLNFSW): if the file is right there, done.
        if (!string.IsNullOrWhiteSpace(entry.ExpectedPath))
        {
            try
            {
                if (File.Exists(entry.ExpectedPath))
                {
                    long diskSize = new FileInfo(entry.ExpectedPath).Length;
                    if (entry.FileSizeBytes > 0 && diskSize != entry.FileSizeBytes)
                    {
                        return new MatchResult(MatchCategory.Suspicious, entry.ExpectedPath, diskSize, 1,
                            "At stored path but size differs")
                        {
                            ReasonKey = "reason_stored_size_mismatch",
                            DiskNote = DiskNote(entry, entry.ExpectedPath),
                        };
                    }
                    return new MatchResult(MatchCategory.Found, entry.ExpectedPath, diskSize, 1,
                        "Present at stored path")
                    { ReasonKey = "reason_stored_ok" };
                }
            }
            catch { /* stored path on an unavailable drive etc. — fall through to search */ }
        }

        // 2) Search the index by candidate names (includes the saved file name).
        var hits = new List<FileHit>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in entry.Candidates)
        {
            foreach (var hit in index.Lookup(candidate))
            {
                if (seenPaths.Add(hit.FullPath)) hits.Add(hit);
            }
        }

        if (hits.Count == 0)
        {
            return new MatchResult(MatchCategory.NotFound, null, null, 0, "Not found")
            { ReasonKey = "reason_notfound" };
        }

        bool moved = !string.IsNullOrWhiteSpace(entry.ExpectedPath);
        string? expectedBase = NameCandidates.CleanLocalBase(entry.ExpectedPath);

        if (entry.FileSizeBytes > 0)
        {
            var exact = hits.FirstOrDefault(h => h.Size == entry.FileSizeBytes);
            if (exact != null)
            {
                bool isExpected = entry.ExpectedPath != null &&
                    string.Equals(exact.FullPath, entry.ExpectedPath, StringComparison.OrdinalIgnoreCase);
                // Fixable only when the hit carries the name IDM stored (allowing
                // duplicate-download suffixes like _2 / (1)). A same-size hit under
                // a genuinely different name is probably another file.
                bool nameMatchesStored = NameMatchesStored(exact.Name, expectedBase);
                if (moved && !isExpected && nameMatchesStored)
                {
                    return new MatchResult(MatchCategory.FoundMoved, exact.FullPath, exact.Size, hits.Count,
                        "Found at another path; fixable")
                    { ReasonKey = "reason_moved" };
                }
                if (moved && !isExpected && !nameMatchesStored)
                {
                    return new MatchResult(MatchCategory.Suspicious, exact.FullPath, exact.Size, hits.Count,
                        "Same-size file with different name")
                    {
                        ReasonKey = "reason_diff_name",
                        DiskNote = DiskNote(entry, exact.FullPath),
                    };
                }
                return new MatchResult(MatchCategory.Found, exact.FullPath, exact.Size, hits.Count,
                    "Found (exact size)")
                {
                    ReasonKey = hits.Count > 1 ? "reason_found_size_many" : "reason_found_size",
                };
            }
            return new MatchResult(MatchCategory.Suspicious, hits[0].FullPath, hits[0].Size, hits.Count,
                "Same-name file, size differs")
            {
                ReasonKey = "reason_size_mismatch",
                DiskNote = DiskNote(entry, hits[0].FullPath),
            };
        }

        if (moved && NameMatchesStored(hits[0].Name, expectedBase))
        {
            return new MatchResult(MatchCategory.FoundMoved, hits[0].FullPath, hits[0].Size, hits.Count,
                "Found by name elsewhere; fixable")
            { ReasonKey = "reason_moved_nameonly" };
        }
        return new MatchResult(MatchCategory.Found, hits[0].FullPath, hits[0].Size, hits.Count,
            "Found (by name)")
        { ReasonKey = "reason_found_nameonly" };
    }

    /// <summary>Exact name, or same name modulo a duplicate-download suffix (_2, (1), -3).</summary>
    internal static bool NameMatchesStored(string hitName, string? expectedBase)
    {
        if (expectedBase == null) return false;
        if (string.Equals(hitName, expectedBase, StringComparison.OrdinalIgnoreCase)) return true;
        return string.Equals(NormalizeStem(hitName), NormalizeStem(expectedBase), StringComparison.OrdinalIgnoreCase)
            && string.Equals(Path.GetExtension(hitName), Path.GetExtension(expectedBase), StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeStem(string fileName)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName);
        // Strip one trailing duplicate suffix: track_2, track (1), track-3
        return System.Text.RegularExpressions.Regex.Replace(stem, @"[\s_\-]*(\(\d+\)|_\d+|-\d+)$", "");
    }

    /// <summary>Extra verification hint for suspicious rows: when the disk file was created.</summary>
    private static string? DiskNote(IdmEntry entry, string path)
    {
        try
        {
            var created = new FileInfo(path).CreationTime;
            string download = string.IsNullOrWhiteSpace(entry.DateAdded) ? "unknown" : entry.DateAdded;
            return $"Disk created: {created:yyyy-MM-dd} | Downloaded: {download}";
        }
        catch { return null; }
    }
}
