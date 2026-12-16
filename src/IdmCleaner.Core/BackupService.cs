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
    /// <summary>
    /// When true (default), paths stored in the backup are remapped onto the
    /// CURRENT IDM configuration captured before the import (main folder,
    /// category folders, temp path) so entries point at this machine's real
    /// folders. When false, backup paths are restored verbatim.
    /// </summary>
    public bool RemapPathsToCurrent { get; set; } = true;
}

public sealed record RestoreResult(
    int ManifestEntries,
    bool RegistryImported,
    int DataFilesRestored,
    IReadOnlyList<string> ArchivePasswords)
{
    /// <summary>How many entries had their stored final path remapped to current folders.</summary>
    public int PathsRemapped { get; init; }
    /// <summary>True when current-IDM path remapping was applied.</summary>
    public bool UsedCurrentPaths { get; init; }
}

/// <summary>
/// Restores a .idmbak into IDM: imports the registry key, copies data files
/// back, optionally restores temp parts, and returns the vault passwords.
/// Caller (UI) must close IDM first and take a safety backup of the current state.
///
/// Path handling: by default (RemapPathsToCurrent) the CURRENT IDM folders
/// (main, categories, temp) are captured BEFORE the import and every path in
/// the backup is remapped onto them afterwards — so entries end up pointing
/// at this machine's real folders. With remapping off, backup paths are
/// restored verbatim.
/// </summary>
public static class RestoreService
{
    public static RestoreResult Restore(string zipPath, RestoreOptions options)
    {
        var manifest = FullBackupService.ReadManifest(zipPath);
        string appData = options.AppDataIdmFolderOverride
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IDM");
        var store = new RegistryStore(options.RegistryBasePath);

        // Capture THIS machine's current IDM paths before the import overwrites them.
        PathSnapshot? currentSnapshot = options.RemapPathsToCurrent ? CaptureSnapshot(store) : null;
        string? currentTempRoot = options.TempRootOverride ?? currentSnapshot?.TempPath;

        bool imported = false;
        int dataFiles = 0;
        var archivePasswords = new List<string>();
        int pathsRemapped = 0;
        bool usedCurrentPaths = false;
        PathMapper? mapper = null;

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

        // 1b) Remap backup paths onto the CURRENT IDM folders captured above.
        if (currentSnapshot != null && imported)
        {
            var restoredSnapshot = CaptureSnapshot(store);
            mapper = new PathMapper(restoredSnapshot, currentSnapshot, Environment.UserName);
            pathsRemapped = ApplyRemappedPaths(store, mapper, currentSnapshot);
            usedCurrentPaths = currentSnapshot.HasAny;
            foreach (string folder in mapper.MappedFoldersToCreate)
            {
                try { Directory.CreateDirectory(folder); } catch { /* best effort */ }
            }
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
                string tempRoot = currentTempRoot
                    ?? new RegistryStore(options.RegistryBasePath).GetTempPath()
                    ?? Path.Combine(appData, "..", "IDM");
                string rel = entry.FullName.Substring("temp/".Length);
                if (mapper != null) rel = mapper.RemapTempEntryName(rel);
                string dest = Path.Combine(tempRoot, rel.Replace('/', Path.DirectorySeparatorChar));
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

        return new RestoreResult(manifest.Count, imported, dataFiles, archivePasswords)
        {
            PathsRemapped = pathsRemapped,
            UsedCurrentPaths = usedCurrentPaths,
        };
    }

    private sealed record PathSnapshot(
        string? MainFolder,
        string? TempPath,
        Dictionary<int, string?> CategoryById,
        Dictionary<string, string?> CategoryByName)
    {
        public bool HasAny => MainFolder != null || TempPath != null
            || CategoryById.Values.Any(v => v != null);
    }

    private static PathSnapshot CaptureSnapshot(RegistryStore store)
    {
        var byId = new Dictionary<int, string?>();
        var byName = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var cat in store.GetCategories())
        {
            byId[cat.Id] = cat.FolderPath;
            byName[cat.Name] = cat.FolderPath;
        }
        return new PathSnapshot(store.GetDownloadFolder(), store.GetTempPath(), byId, byName);
    }

    /// <summary>
    /// Applies current-machine paths after import: main folder, temp path,
    /// category folders, and every entry's stored final/temp/log paths.
    /// Returns how many entries had their final path remapped.
    /// </summary>
    private static int ApplyRemappedPaths(RegistryStore store, PathMapper mapper, PathSnapshot current)
    {
        if (current.MainFolder != null) store.SetDownloadFolder(current.MainFolder);
        if (current.TempPath != null) store.SetTempPath(current.TempPath);

        foreach (var cat in store.GetCategories())
        {
            string? mapped = mapper.ResolveCategoryFolder(cat.Id, cat.Name, cat.FolderPath);
            if (mapped != null && !string.Equals(mapped, cat.FolderPath, StringComparison.OrdinalIgnoreCase))
                store.SetCategoryFolderPath(cat.Id, mapped);
        }

        int remapped = 0;
        foreach (var entry in store.ReadEntries(statusFilter: null))
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                $@"{store.BasePath}\{entry.Id}", writable: true);
            if (k == null) continue;

            bool expectedChanged = false;
            string? newExpected = mapper.MapFinalPath(entry.ExpectedPath, entry.CategoryId);
            if (newExpected != null && entry.ExpectedPath != null
                && !string.Equals(newExpected, entry.ExpectedPath, StringComparison.OrdinalIgnoreCase))
            {
                k.SetValue("EncLNFSW", RegistryStore.EncodeExpectedPath(newExpected), Microsoft.Win32.RegistryValueKind.Binary);
                expectedChanged = true;
            }
            foreach (string valueName in new[] { "LocalPath", "LocalFileName", "LogFileName" })
            {
                if (k.GetValue(valueName) is string oldValue)
                {
                    string newValue = mapper.MapTempPath(oldValue);
                    if (!string.Equals(newValue, oldValue, StringComparison.OrdinalIgnoreCase))
                        k.SetValue(valueName, newValue, Microsoft.Win32.RegistryValueKind.String);
                }
            }
            if (expectedChanged) remapped++;
        }
        return remapped;
    }

    /// <summary>Maps backup-time paths onto current-machine folders.</summary>
    private sealed class PathMapper
    {
        private readonly string? _oldMain;
        private readonly string? _currentMain;
        private readonly string? _oldTemp;
        private readonly string? _currentTemp;
        private readonly string _currentUser;
        private readonly List<(int Id, string? OldFolder, string? MappedFolder)> _categories;
        private readonly List<(string OldFolder, string MappedFolder)> _mappingsByLength;

        public PathMapper(PathSnapshot restored, PathSnapshot current, string currentUser)
        {
            _oldMain = restored.MainFolder;
            _currentMain = current.MainFolder;
            _oldTemp = restored.TempPath;
            _currentTemp = current.TempPath;
            _currentUser = currentUser;
            _categories = new List<(int, string?, string?)>();
            _mappingsByLength = new List<(string, string)>();
            foreach (var (id, oldFolder) in restored.CategoryById)
            {
                string? name = restored.CategoryByName.FirstOrDefault(kv => kv.Value == oldFolder).Key;
                string? mapped = ResolveCategoryFolder(id, name, oldFolder, restored, current);
                _categories.Add((id, oldFolder, mapped));
                if (oldFolder != null && mapped != null)
                    _mappingsByLength.Add((Normalize(oldFolder), Normalize(mapped)));
            }
            _mappingsByLength.Sort((a, b) => b.OldFolder.Length.CompareTo(a.OldFolder.Length));
        }

        public IEnumerable<string> MappedFoldersToCreate
        {
            get
            {
                var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (_currentMain != null) folders.Add(_currentMain);
                if (_currentTemp != null) folders.Add(_currentTemp);
                foreach (var cat in _categories)
                    if (cat.MappedFolder != null) folders.Add(cat.MappedFolder);
                return folders;
            }
        }

        public string? ResolveCategoryFolder(int id, string? name, string? oldFolder)
        {
            var hit = _categories.FirstOrDefault(c => c.Id == id);
            return hit.MappedFolder ?? oldFolder;
        }

        private static string? ResolveCategoryFolder(int id, string? name, string? oldFolder,
            PathSnapshot restored, PathSnapshot current)
        {
            if (oldFolder == null) return null;
            if (current.CategoryById.TryGetValue(id, out string? byId) && byId != null) return byId;
            if (name != null && current.CategoryByName.TryGetValue(name, out string? byName) && byName != null) return byName;
            if (restored.MainFolder != null && current.MainFolder != null
                && TryRelative(oldFolder, restored.MainFolder, out string rel))
                return Combine(current.MainFolder, rel);
            return oldFolder;
        }

        public string? MapFinalPath(string? path, int? categoryId)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            if (_oldTemp != null && IsUnder(path, _oldTemp)) return MapTempPath(path);

            if (categoryId != null)
            {
                var cat = _categories.FirstOrDefault(c => c.Id == categoryId.Value);
                if (cat.OldFolder != null && cat.MappedFolder != null && IsUnder(path, cat.OldFolder))
                    return Combine(cat.MappedFolder, Relative(path, cat.OldFolder));
            }
            foreach (var (oldFolder, mapped) in _mappingsByLength)
            {
                if (IsUnder(path, oldFolder)) return Combine(mapped, Relative(path, oldFolder));
            }
            if (_oldMain != null && _currentMain != null && IsUnder(path, _oldMain))
                return Combine(_currentMain, Relative(path, _oldMain));
            return path;
        }

        public string MapTempPath(string path)
        {
            if (_oldTemp == null || _currentTemp == null) return path;
            if (!IsUnder(path, _oldTemp)) return path;
            string rel = Relative(path, _oldTemp);
            var segments = rel.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 2 && segments[0].Equals("DwnlData", StringComparison.OrdinalIgnoreCase))
                segments[1] = _currentUser;
            string mapped = Combine(_currentTemp, string.Join("\\", segments));
            return path.EndsWith("\\") && !mapped.EndsWith("\\") ? mapped + "\\" : mapped;
        }

        /// <summary>Remaps the user segment of a backup temp entry name (DwnlData/&lt;oldUser&gt;/...).</summary>
        public string RemapTempEntryName(string relativeAfterTemp)
        {
            var segments = relativeAfterTemp.Split('/');
            if (segments.Length >= 2 && segments[0].Equals("DwnlData", StringComparison.OrdinalIgnoreCase))
                segments[1] = _currentUser;
            return string.Join("/", segments);
        }

        private static string Normalize(string path)
        {
            string p = path.Replace('/', '\\').Trim().Trim('"');
            p = p.TrimEnd('\\');
            if (p.EndsWith(':')) p += "\\";
            return p;
        }

        private static bool IsUnder(string path, string root)
        {
            string p = Normalize(path), r = Normalize(root);
            return p.Equals(r, StringComparison.OrdinalIgnoreCase)
                || p.StartsWith(r.EndsWith("\\") ? r : r + "\\", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryRelative(string path, string root, out string rel)
        {
            rel = "";
            if (!IsUnder(path, root)) return false;
            rel = Relative(path, root);
            return true;
        }

        private static string Relative(string path, string root)
        {
            string p = Normalize(path), r = Normalize(root).TrimEnd('\\');
            if (p.Length <= r.Length) return "";
            return p.Substring(r.Length).TrimStart('\\');
        }

        private static string Combine(string root, string rel)
        {
            string r = Normalize(root);
            if (string.IsNullOrEmpty(rel)) return r;
            return (r.EndsWith("\\") ? r : r + "\\") + rel;
        }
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
