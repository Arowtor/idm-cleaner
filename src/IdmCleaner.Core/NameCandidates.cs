namespace IdmCleaner.Core;

/// <summary>
/// Builds the list of plausible on-disk file names for an IDM entry.
/// IDM stores URL-encoded names (with query strings for grabber downloads)
/// and a temp-local name where spaces became "-20"-style fragments.
/// </summary>
public static class NameCandidates
{
    public static List<string> Build(string? fileNameRaw, string? localFileName, string? expectedPath = null)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string? name, bool requireExtension = false)
        {
            var cleaned = Clean(name);
            if (cleaned == null) return;
            // URL/temp-derived junk ("videoplayback", "get_microsoft_com", "&selected_id=..")
            // has no extension and collides with unrelated files. Only IDM's own
            // stored name (expectedPath) is trusted without an extension.
            if (requireExtension && !HasExtension(cleaned)) return;
            if (seen.Add(cleaned)) result.Add(cleaned);
        }

        // The name IDM actually saved the file under beats URL-derived names.
        var expectedBase = CleanLocalBase(expectedPath);
        Add(expectedBase);
        Add(StripDuplicateSuffix(expectedBase));
        Add(fileNameRaw, requireExtension: true);
        Add(StripDuplicateSuffix(Clean(Basename(fileNameRaw))), requireExtension: true);
        Add(Basename(fileNameRaw), requireExtension: true);
        Add(CleanLocalBase(localFileName), requireExtension: true);
        var local = CleanLocalBase(localFileName);
        if (local != null)
        {
            // Temp names use '-' where the real name has a space ("%20" -> "-20").
            Add(local.Replace("-20", " "), requireExtension: true);
            Add(local.Replace(' ', '-'), requireExtension: true);
        }
        return result;
    }

    /// <summary>Decodes %XX, strips ?query, trims quotes. Returns null for empty/garbage.</summary>
    public static string? Clean(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var s = name.Trim().Trim('"');
        int q = s.IndexOf('?');
        if (q >= 0) s = s[..q];
        try { s = Uri.UnescapeDataString(s); } catch { /* keep raw */ }
        s = s.Trim().Trim('"');
        return s.Length == 0 ? null : s;
    }

    public static string? CleanLocalBase(string? localFileName)
    {
        if (string.IsNullOrWhiteSpace(localFileName)) return null;
        try { var b = Path.GetFileName(localFileName.Trim()); return string.IsNullOrWhiteSpace(b) ? null : b; }
        catch { return null; }
    }

    /// <summary>"track_2.mp3" -> "track.mp3" (duplicate-download suffix removed).</summary>
    private static string? StripDuplicateSuffix(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string ext = Path.GetExtension(name);
        string stem = Path.GetFileNameWithoutExtension(name);
        string stripped = System.Text.RegularExpressions.Regex.Replace(stem, @"[\s_\-]*(\(\d+\)|_\d+|-\d+)$", "");
        return stripped.Length == stem.Length ? name : stripped + ext;
    }

    private static bool HasExtension(string name)
    {
        string baseName = name;
        int slash = baseName.LastIndexOfAny(new[] { '\\', '/' });
        if (slash >= 0) baseName = baseName[(slash + 1)..];
        int dot = baseName.LastIndexOf('.');
        return dot > 0 && dot < baseName.Length - 1;
    }

    private static string? Basename(string? name)
    {
        var c = Clean(name);
        if (c == null) return null;
        try { var b = Path.GetFileName(c); return string.IsNullOrWhiteSpace(b) ? c : b; }
        catch { return c; }
    }
}
