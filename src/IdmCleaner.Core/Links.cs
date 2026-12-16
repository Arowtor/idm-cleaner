using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IdmCleaner.Core;

public sealed record CollectedLink(string Url, string? User = null, string? Password = null, string? Referer = null)
{
    public string Host =>
        Uri.TryCreate(Url, UriKind.Absolute, out var uri) ? uri.Host : "";
}

/// <summary>Extracts download links from arbitrary pasted/imported text.</summary>
public static class LinkParser
{
    private static readonly Regex UrlRegex = new(@"https?://[^\s""'<>\[\](){}|]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<CollectedLink> Extract(string text)
    {
        var result = new List<CollectedLink>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in UrlRegex.Matches(text ?? ""))
        {
            string raw = m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '}', '"', '\'');
            if (raw.Length < 8) continue;
            if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri)) continue;
            string dedupKey = $"{uri.Scheme}://{uri.Host}:{uri.Port}{uri.PathAndQuery}";
            if (!seen.Add(dedupKey)) continue;

            string? user = null, password = null;
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var parts = uri.UserInfo.Split(':', 2);
                user = Uri.UnescapeDataString(parts[0]);
                if (parts.Length > 1) password = Uri.UnescapeDataString(parts[1]);
            }
            result.Add(new CollectedLink(raw, user, password));
        }
        return result;
    }

    /// <summary>Plain grouped URL list (by host), as stored in backups (links.txt).</summary>
    public static string GroupedText(IEnumerable<CollectedLink> links)
    {
        var sb = new StringBuilder();
        foreach (var group in links.GroupBy(l => l.Host).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            sb.AppendLine($"# {group.Key}");
            foreach (var link in group) sb.AppendLine(link.Url);
            sb.AppendLine();
        }
        return sb.ToString();
    }
}

public sealed record LinksFileData(List<CollectedLink> Links, List<string> ArchivePasswords);

/// <summary>
/// Separate portable file with links + passwords:
/// `links-passwords-&lt;ts&gt;.idmlinks` (a zip containing links.json + vault.json).
/// The vault part is AES-encrypted when a passphrase is given, plain otherwise.
/// </summary>
public static class LinksFileService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static void Create(string path, IReadOnlyList<CollectedLink> links,
        IReadOnlyList<string> archivePasswords, string? passphrase)
    {
        string payloadJson = JsonSerializer.Serialize(new { archivePasswords }, JsonOptions);
        var (encryption, data) = BackupCrypto.Wrap(payloadJson, passphrase);

        using var stream = File.Create(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        AddText(zip, "meta.json", JsonSerializer.Serialize(new
        {
            format = "idm-cleaner-links",
            version = 1,
            createdAt = DateTime.Now.ToString("o"),
            linkCount = links.Count,
            encrypted = encryption == "aesgcm",
        }, JsonOptions));
        AddText(zip, "links.json", JsonSerializer.Serialize(links, JsonOptions));
        AddText(zip, "vault.json", JsonSerializer.Serialize(new { encryption, data }, JsonOptions));
    }

    public static LinksFileData Load(string path, string? passphrase)
    {
        using var stream = File.OpenRead(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var linksEntry = zip.GetEntry("links.json")
            ?? throw new InvalidOperationException("links.json is missing in this file.");
        var links = JsonSerializer.Deserialize<List<CollectedLink>>(ReadText(linksEntry), JsonOptions)
                    ?? new List<CollectedLink>();

        var archivePasswords = new List<string>();
        var vaultEntry = zip.GetEntry("vault.json");
        if (vaultEntry != null)
        {
            using var doc = JsonDocument.Parse(ReadText(vaultEntry));
            string encryption = doc.RootElement.GetProperty("encryption").GetString() ?? "none";
            string data = doc.RootElement.GetProperty("data").GetString() ?? "";
            string payloadJson = BackupCrypto.Unwrap(encryption, data, passphrase);
            using var payload = JsonDocument.Parse(payloadJson);
            if (payload.RootElement.TryGetProperty("archivePasswords", out var arr))
            {
                archivePasswords = arr.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => s.Length > 0).ToList();
            }
        }
        return new LinksFileData(links, archivePasswords);
    }

    internal static void AddText(ZipArchive zip, string entryName, string text)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(text);
    }

    internal static string ReadText(ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
