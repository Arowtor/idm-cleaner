namespace IdmCleaner.Core;

public sealed class IdmEntry
{
    public required string Id { get; init; }
    public string? FileNameRaw { get; init; }
    public string? LocalFileName { get; init; }
    public int? Status { get; init; }
    public long FileSizeBytes { get; set; }
    public string? DateAdded { get; init; }
    public int? CategoryId { get; init; }

    /// <summary>
    /// Final saved path as stored by IDM in EncLNFSW (decoded), if present.
    /// This is where IDM itself expects the completed file to be.
    /// </summary>
    public string? ExpectedPath { get; set; }

    /// <summary>Display name: saved file name, else URL-decoded file name.</summary>
    public string DisplayName =>
        NameCandidates.CleanLocalBase(ExpectedPath)
        ?? NameCandidates.Clean(FileNameRaw)
        ?? NameCandidates.CleanLocalBase(LocalFileName)
        ?? "(unnamed)";

    public IReadOnlyList<string> Candidates => NameCandidates.Build(FileNameRaw, LocalFileName, ExpectedPath);
}

public sealed class FileHit
{
    public FileHit(string fullPath, string name, long size)
    {
        FullPath = fullPath;
        Name = name;
        Size = size;
    }

    public string FullPath { get; }
    public string Name { get; }
    /// <summary>Size in bytes, or -1 until resolved lazily.</summary>
    public long Size { get; private set; }

    public void EnsureSize()
    {
        if (Size >= 0) return;
        try { Size = new FileInfo(FullPath).Length; }
        catch { Size = 0; }
    }
}

public enum MatchCategory { Found, FoundMoved, NotFound, Suspicious }

public sealed record MatchResult(
    MatchCategory Category,
    string? MatchedPath,
    long? MatchedSize,
    int HitCount,
    string Reason)
{
    /// <summary>Localization key for Reason (UI translates it); Reason stays as fallback text.</summary>
    public string? ReasonKey { get; init; }
    /// <summary>Optional verification hint (disk creation date vs record date), language-neutral dates.</summary>
    public string? DiskNote { get; init; }
}
