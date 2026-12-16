using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace IdmCleaner.Core;

public sealed class FullBackupOptions
{
    public string RegistryBasePath { get; set; } = RegistryStore.DefaultBasePath;
    public string? AppDataIdmFolderOverride { get; set; }
    public string? TempRootOverride { get; set; }
    public bool IncludeDataFiles { get; set; } = true;
    public bool IncludeTempParts { get; set; } = false;
    /// <summary>Optional backup passphrase. Null/empty = passwords stored plainly inside the archive.</summary>
    public string? Passphrase { get; set; }
}

public sealed record FullBackupInfo(
    string CreatedAt,
    string? IdmVersion,
    int EntryCount,
    bool PasswordsEncrypted,
    bool IncludesTempParts,
    string? TempPath);

/// <summary>One manifest row: everything needed to rebuild a download entry anywhere.</summary>
public sealed record DownloadManifestEntry(
    string Id,
    string FileName,
    string? FullPath,
    string? Url,
    string? Referer,
    string? Host,
    long SizeBytes,
    int? Status,
    int? CategoryId,
    string? DateAdded);

/// <summary>
/// Single-file full backup (.idmbak = zip): full registry export, IDM data
/// files, a sorted downloads manifest (name/path/URL/referer/host/size/date),
/// grouped links.txt, and the passwords vault (AES-encrypted when a
/// passphrase is set, plain otherwise — flagged in meta.json).
/// </summary>
public static class FullBackupService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static FullBackupInfo Create(string zipPath, FullBackupOptions options, IReadOnlyList<string> archivePasswords)
    {
        var store = new RegistryStore(options.RegistryBasePath);
        var entries = store.ReadEntries(statusFilter: null);
        var manifest = entries
            .Select(e => new DownloadManifestEntry(
                e.Id, e.DisplayName, e.ExpectedPath, e.Url, e.Referer,
                e.Host ?? GuessHost(e.Url), e.FileSizeBytes, e.Status, e.CategoryId, e.DateAdded))
            .OrderBy(m => m.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        string? tempPath = options.TempRootOverride ?? store.GetTempPath();
        string? idmVersion = null;
        try
        {
            using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(options.RegistryBasePath);
            idmVersion = root?.GetValue("idmvers") as string;
        }
        catch { /* meta only */ }

        var info = new FullBackupInfo(
            DateTime.Now.ToString("o"), idmVersion, entries.Count,
            !string.IsNullOrEmpty(options.Passphrase), options.IncludeTempParts, tempPath);

        string? dir = Path.GetDirectoryName(zipPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        using var stream = File.Create(zipPath);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);

        LinksFileService.AddText(zip, "meta.json", JsonSerializer.Serialize(info, JsonOptions));
        LinksFileService.AddText(zip, "manifest.json", JsonSerializer.Serialize(manifest, JsonOptions));

        var links = manifest.Where(m => !string.IsNullOrWhiteSpace(m.Url))
            .Select(m => new CollectedLink(m.Url!, Referer: m.Referer))
            .ToList();
        LinksFileService.AddText(zip, "links.txt", LinkParser.GroupedText(links));

        string payloadJson = JsonSerializer.Serialize(new { archivePasswords }, JsonOptions);
        var (encryption, data) = BackupCrypto.Wrap(payloadJson, options.Passphrase);
        LinksFileService.AddText(zip, "vault.json", JsonSerializer.Serialize(new { encryption, data }, JsonOptions));

        // Full registry export
        string regTemp = Path.GetTempFileName() + ".reg";
        try
        {
            ExportRegistryKey(options.RegistryBasePath, regTemp);
            AddFile(zip, "registry/full.reg", regTemp);
        }
        finally { try { File.Delete(regTemp); } catch { } }

        // IDM data files (AppData\IDM snapshot, excluding binaries and temp parts)
        if (options.IncludeDataFiles)
        {
            string appData = options.AppDataIdmFolderOverride
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IDM");
            if (Directory.Exists(appData))
            {
                foreach (string file in Directory.EnumerateFiles(appData, "*.*", SearchOption.TopDirectoryOnly))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext is ".dat" or ".txt" or ".pac")
                        AddFile(zip, "data/" + Path.GetFileName(file), file);
                }
                foreach (string sub in new[] { "Scheduler", "Grabber" })
                {
                    string subPath = Path.Combine(appData, sub);
                    if (!Directory.Exists(subPath)) continue;
                    foreach (string file in Directory.EnumerateFiles(subPath, "*", SearchOption.AllDirectories))
                    {
                        string rel = Path.GetRelativePath(appData, file).Replace('\\', '/');
                        AddFile(zip, "data/" + rel, file);
                    }
                }
            }
        }

        // Optional: temp download parts (can be many GB — off by default)
        if (options.IncludeTempParts && tempPath != null)
        {
            string dwnlData = Path.Combine(tempPath, "DwnlData");
            if (Directory.Exists(dwnlData))
            {
                foreach (string file in Directory.EnumerateFiles(dwnlData, "*", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(tempPath, file).Replace('\\', '/');
                    AddFile(zip, "temp/" + rel, file);
                }
            }
        }

        return info;
    }

    public static FullBackupInfo Inspect(string zipPath)
    {
        using var stream = File.OpenRead(zipPath);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var entry = zip.GetEntry("meta.json")
            ?? throw new InvalidOperationException("meta.json is missing in this backup file.");
        return JsonSerializer.Deserialize<FullBackupInfo>(LinksFileService.ReadText(entry), JsonOptions)
               ?? throw new InvalidOperationException("Invalid backup meta.");
    }

    public static List<DownloadManifestEntry> ReadManifest(string zipPath)
    {
        using var stream = File.OpenRead(zipPath);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var entry = zip.GetEntry("manifest.json")
            ?? throw new InvalidOperationException("manifest.json is missing in this backup file.");
        return JsonSerializer.Deserialize<List<DownloadManifestEntry>>(LinksFileService.ReadText(entry), JsonOptions)
               ?? new List<DownloadManifestEntry>();
    }

    private static string? GuessHost(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : null;

    private static void ExportRegistryKey(string basePath, string regFile)
    {
        var psi = new ProcessStartInfo("reg.exe", $"export \"HKCU\\{basePath}\" \"{regFile}\" /y")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi);
        proc!.WaitForExit();
        if (proc.ExitCode != 0 || !File.Exists(regFile) || new FileInfo(regFile).Length == 0)
            throw new InvalidOperationException($"Registry export failed (exit {proc.ExitCode}).");
    }

    private static void AddFile(ZipArchive zip, string entryName, string filePath)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
        using var entryStream = entry.Open();
        using var fileStream = File.OpenRead(filePath);
        fileStream.CopyTo(entryStream);
    }
}

public sealed class RestoreOptions
{
    public string RegistryBasePath { get; set; } = RegistryStore.DefaultBasePath;
    public string? AppDataIdmFolderOverride { get; set; }
    public string? TempRootOverride { get; set; }
    public string? Passphrase { get; set; }
    public bool RestoreDataFiles { get; set; } = true;
    public bool RestoreTempParts { get; set; } = false;
}

public sealed record RestoreResult(
    int ManifestEntries,
    bool RegistryImported,
    int DataFilesRestored,
    IReadOnlyList<string> ArchivePasswords);

/// <summary>
/// Restores a .idmbak into IDM: imports the registry key, copies data files
/// back, optionally restores temp parts, and returns the vault passwords.
/// Caller (UI) must close IDM first and take a safety backup of the current state.
/// </summary>
public static class RestoreService
{
    public static RestoreResult Restore(string zipPath, RestoreOptions options)
    {
        var manifest = FullBackupService.ReadManifest(zipPath);
        string appData = options.AppDataIdmFolderOverride
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IDM");

        bool imported = false;
        int dataFiles = 0;
        var archivePasswords = new List<string>();

        using var stream = File.OpenRead(zipPath);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);

        // 1) Registry import
        var regEntry = zip.GetEntry("registry/full.reg");
        if (regEntry != null)
        {
            string regTemp = Path.GetTempFileName() + ".reg";
            try
            {
                using (var entryStream = regEntry.Open())
                using (var fileStream = File.Create(regTemp))
                    entryStream.CopyTo(fileStream);

                var psi = new ProcessStartInfo("reg.exe", $"import \"{regTemp}\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using var proc = Process.Start(psi);
                proc!.WaitForExit();
                if (proc.ExitCode != 0)
                    throw new InvalidOperationException($"Registry import failed (exit {proc.ExitCode}).");
                imported = true;
            }
            finally { try { File.Delete(regTemp); } catch { } }
        }

        // 2) Data files (and optional temp parts)
        foreach (var entry in zip.Entries)
        {
            string name = entry.FullName.Replace('\\', '/');
            if (options.RestoreDataFiles && name.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
            {
                string dest = Path.Combine(appData, entry.FullName.Substring("data/".Length).Replace('/', Path.DirectorySeparatorChar));
                ExtractTo(entry, dest);
                dataFiles++;
            }
            else if (options.RestoreTempParts && name.StartsWith("temp/DwnlData/", StringComparison.OrdinalIgnoreCase))
            {
                string tempRoot = options.TempRootOverride
                    ?? new RegistryStore(options.RegistryBasePath).GetTempPath()
                    ?? Path.Combine(appData, "..", "IDM") ;
                string dest = Path.Combine(tempRoot, entry.FullName.Substring("temp/".Length).Replace('/', Path.DirectorySeparatorChar));
                ExtractTo(entry, dest);
            }
        }

        // 3) Vault passwords
        var vaultEntry = zip.GetEntry("vault.json");
        if (vaultEntry != null)
        {
            using var doc = JsonDocument.Parse(LinksFileService.ReadText(vaultEntry));
            string encryption = doc.RootElement.GetProperty("encryption").GetString() ?? "none";
            string data = doc.RootElement.GetProperty("data").GetString() ?? "";
            string payloadJson = BackupCrypto.Unwrap(encryption, data, options.Passphrase);
            using var payload = JsonDocument.Parse(payloadJson);
            if (payload.RootElement.TryGetProperty("archivePasswords", out var arr))
            {
                archivePasswords = arr.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => s.Length > 0).ToList();
            }
        }

        return new RestoreResult(manifest.Count, imported, dataFiles, archivePasswords);
    }

    private static void ExtractTo(ZipArchiveEntry entry, string destPath)
    {
        string? dir = Path.GetDirectoryName(destPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using var entryStream = entry.Open();
        using var fileStream = File.Create(destPath);
        entryStream.CopyTo(fileStream);
    }
}
