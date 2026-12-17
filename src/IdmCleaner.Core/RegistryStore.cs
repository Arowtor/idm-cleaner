using System.Diagnostics;
using Microsoft.Win32;

namespace IdmCleaner.Core;

/// <summary>
/// Reads/writes IDM download entries under HKCU\Software\DownloadManager.
/// The base path is a parameter so tests can use a throwaway key instead of
/// the real IDM list.
/// </summary>
public sealed class RegistryStore
{
    public const string DefaultBasePath = @"Software\DownloadManager";

    private readonly string _basePath;
    public RegistryStore(string basePath = DefaultBasePath) => _basePath = basePath;

    /// <summary>Registry base path this store operates on (e.g. Software\DownloadManager).</summary>
    public string BasePath => _basePath;

    public List<IdmEntry> ReadEntries(int? statusFilter)
    {
        var result = new List<IdmEntry>();
        using var root = Registry.CurrentUser.OpenSubKey(_basePath);
        if (root == null) return result;

        foreach (var name in root.GetSubKeyNames())
        {
            if (!long.TryParse(name, out _)) continue;
            using var k = root.OpenSubKey(name);
            if (k == null) continue;

            int? status = k.GetValue("Status") is int si ? si : null;
            if (statusFilter.HasValue && status != statusFilter.Value) continue;

            result.Add(new IdmEntry
            {
                Id = name,
                FileNameRaw = k.GetValue("FileName") as string,
                LocalFileName = k.GetValue("LocalFileName") as string,
                Status = status,
                FileSizeBytes = ParseSize(k.GetValue("FileSize") ?? k.GetValue("FRFileSize")),
                DateAdded = k.GetValue("dateAdded") as string,
                CategoryId = k.GetValue("categoryID") is int ci ? ci : null,
                Url = k.GetValue("Url0") as string,
                Referer = k.GetValue("Referer") as string,
                Host = k.GetValue("Host") as string,
                ExpectedPath = DecodeExpectedPath(k.GetValue("EncLNFSW")),
            });
        }
        result.Sort((a, b) => long.Parse(a.Id).CompareTo(long.Parse(b.Id)));
        return result;
    }

    /// <summary>IDM's default download folder, from the LocalPathW value (REG_BINARY UTF-16).</summary>
    public string? GetDownloadFolder()
    {
        using var root = Registry.CurrentUser.OpenSubKey(_basePath);
        return NormalizeFolder(DecodePathW(root?.GetValue("LocalPathW")));
    }

    /// <summary>
    /// All folders IDM saves to: the main download folder plus every category
    /// folder (Music, Video, Pictures/Documents, Programs, Compressed, ...) as
    /// configured under FoldersTree — categories may live on other drives.
    /// </summary>
    public List<string> GetScanFolders()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? folder)
        {
            var f = NormalizeFolder(folder);
            if (f != null && seen.Add(f)) result.Add(f);
        }

        Add(GetDownloadFolder());
        using var tree = Registry.CurrentUser.OpenSubKey(_basePath + @"\FoldersTree");
        if (tree != null)
        {
            foreach (var cat in tree.GetSubKeyNames())
            {
                using var k = tree.OpenSubKey(cat);
                Add(DecodePathW(k?.GetValue("pathW")));
            }
        }
        return result;
    }

    /// <summary>Folder configured for a category ID (FoldersTree subkey whose ID matches).</summary>
    public string? GetCategoryFolder(int categoryId)
    {
        using var tree = Registry.CurrentUser.OpenSubKey(_basePath + @"\FoldersTree");
        if (tree == null) return null;
        foreach (var cat in tree.GetSubKeyNames())
        {
            using var k = tree.OpenSubKey(cat);
            if (k?.GetValue("ID") is int id && id == categoryId)
                return NormalizeFolder(DecodePathW(k.GetValue("pathW")));
        }
        return null;
    }

    private static string? DecodePathW(object? raw) => raw switch
    {
        byte[] b => System.Text.Encoding.Unicode.GetString(b),
        string s => s,
        _ => null,
    };

    private static string? NormalizeFolder(string? s)
    {
        s = s?.Trim('\0', ' ', '"');
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.TrimEnd('\\', '/');
        if (s.EndsWith(':')) s += "\\"; // drive root like "D:"
        return s;
    }

    /// <summary>IDM temporary directory (parent of DwnlData), from the TempPath value.</summary>
    public string? GetTempPath()
    {
        using var root = Registry.CurrentUser.OpenSubKey(_basePath);
        var s = NormalizeFolder(root?.GetValue("TempPath") as string);
        return s;
    }

    public string? GetIdmExePath()
    {
        using var root = Registry.CurrentUser.OpenSubKey(_basePath);
        if (root?.GetValue("ExePath") is string exe && File.Exists(exe)) return exe;
        foreach (var candidate in new[]
        {
            @"C:\Program Files (x86)\Internet Download Manager\IDMan.exe",
            @"C:\Program Files\Internet Download Manager\IDMan.exe",
        })
        {
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    /// <summary>Exports one .reg backup file per id. Throws if any export fails.</summary>
    public List<string> ExportBackup(IReadOnlyList<string> ids, string folder)
    {
        Directory.CreateDirectory(folder);
        var files = new List<string>();
        foreach (var id in ids)
        {
            string file = Path.Combine(folder, $"idm_{id}.reg");
            var psi = new ProcessStartInfo("reg.exe",
                $"export \"HKCU\\{_basePath}\\{id}\" \"{file}\" /y")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            proc!.WaitForExit();
            if (proc.ExitCode != 0 || !File.Exists(file) || new FileInfo(file).Length == 0)
            {
                throw new InvalidOperationException(
                    $"Backup failed for IDM entry {id} (reg export exit={proc.ExitCode}). Deletion aborted.");
            }
            files.Add(file);
        }
        return files;
    }

    /// <summary>Deletes the given ids. Caller MUST have a verified backup and IDM closed.</summary>
    public List<string> DeleteEntries(IReadOnlyList<string> ids)
    {
        var deleted = new List<string>();
        using var root = Registry.CurrentUser.OpenSubKey(_basePath, writable: true);
        if (root == null) throw new InvalidOperationException($"Registry key HKCU\\{_basePath} not found.");
        foreach (var id in ids)
        {
            root.DeleteSubKeyTree(id, throwOnMissingSubKey: false);
            using var check = root.OpenSubKey(id);
            if (check == null) deleted.Add(id);
        }
        return deleted;
    }

    /// <summary>
    /// Updates the entry's stored final path (EncLNFSW) to the real location
    /// where the file was found. Caller MUST have a verified backup and IDM closed.
    /// </summary>
    public void FixPath(string id, string newPath)
    {
        using var k = Registry.CurrentUser.OpenSubKey($@"{_basePath}\{id}", writable: true)
            ?? throw new InvalidOperationException($"IDM entry {id} not found.");
        k.SetValue("EncLNFSW", EncodeExpectedPath(newPath), RegistryValueKind.Binary);
    }

    /// <summary>
    /// Manual verification of a suspicious entry: user confirmed the found file
    /// is this download's file, so update stored path AND recorded size to the
    /// file's real size (e.g. a newer version replaced the downloaded one).
    /// Caller MUST have a verified backup and IDM closed.
    /// </summary>
    public void FixSuspicious(string id, string newPath, long newSizeBytes)
    {
        using var k = Registry.CurrentUser.OpenSubKey($@"{_basePath}\{id}", writable: true)
            ?? throw new InvalidOperationException($"IDM entry {id} not found.");
        byte[] sizeBytes = BitConverter.GetBytes(newSizeBytes);
        k.SetValue("EncLNFSW", EncodeExpectedPath(newPath), RegistryValueKind.Binary);
        k.SetValue("FileSize", sizeBytes, RegistryValueKind.Binary);
        k.SetValue("Downloaded", sizeBytes, RegistryValueKind.Binary);
    }

    /// <summary>EncLNFSW format: UTF-16LE of (each char XOR 15) plus a U+0000 terminator.</summary>
    public static byte[] EncodeExpectedPath(string path)
    {
        var chars = path.Select(c => (char)(c ^ 15)).Concat(new[] { '\0' }).ToArray();
        return System.Text.Encoding.Unicode.GetBytes(chars);
    }

    public static string? DecodeExpectedPath(object? raw)
    {
        if (raw is not byte[] bytes || bytes.Length < 4) return null;
        try
        {
            var obf = System.Text.Encoding.Unicode.GetString(bytes);
            var plain = new string(obf.Select(c => c == '\0' ? '\0' : (char)(c ^ 15)).ToArray())
                .TrimEnd('\0', ' ');
            if (string.IsNullOrWhiteSpace(plain)) return null;
            // Sanity: a real path contains a separator or a drive colon.
            return plain.Contains('\\') || plain.Contains(':') ? plain : null;
        }
        catch { return null; }
    }

    // ---------- Categories (FoldersTree: name, ID, mask, pathW) ----------

    public List<CategoryInfo> GetCategories()
    {
        var result = new List<CategoryInfo>();
        using var tree = Registry.CurrentUser.OpenSubKey(_basePath + @"\FoldersTree");
        if (tree == null) return result;
        foreach (var name in tree.GetSubKeyNames())
        {
            using var k = tree.OpenSubKey(name);
            if (k?.GetValue("ID") is not int id) continue;
            result.Add(new CategoryInfo(
                name, id,
                NormalizeFolder(DecodePathW(k.GetValue("pathW"))),
                k.GetValue("mask") as string));
        }
        result.Sort((a, b) => a.Id.CompareTo(b.Id));
        return result;
    }

    /// <summary>Creates a custom IDM category (visible in IDM's Categories tree). Returns its ID.</summary>
    public int CreateCategory(string name, string folderPath, string mask)
    {
        using var tree = Registry.CurrentUser.CreateSubKey(_basePath + @"\FoldersTree");
        int nextId = 100;
        foreach (var existing in tree.GetSubKeyNames())
        {
            using var k = tree.OpenSubKey(existing);
            if (k?.GetValue("ID") is int id && id >= nextId) nextId = id + 1;
        }
        using var cat = tree.CreateSubKey(name);
        cat.SetValue("ID", nextId, RegistryValueKind.DWord);
        cat.SetValue("mask", mask ?? "", RegistryValueKind.String);
        cat.SetValue("pathW", System.Text.Encoding.Unicode.GetBytes(folderPath), RegistryValueKind.Binary);
        cat.SetValue("rememberLastPath", 0, RegistryValueKind.DWord);
        cat.SetValue("forSiteOnly", 0, RegistryValueKind.DWord);
        cat.SetValue("sites", "", RegistryValueKind.String);
        return nextId;
    }

    /// <summary>Returns the ID of the named category, creating it first when missing (idempotent by name).</summary>
    public int CreateOrGetCategoryByName(string name, string folderPath, string mask)
    {
        using var tree = Registry.CurrentUser.OpenSubKey(_basePath + @"\FoldersTree");
        if (tree != null)
        {
            foreach (var existing in tree.GetSubKeyNames())
            {
                if (!existing.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                using var k = tree.OpenSubKey(existing);
                if (k?.GetValue("ID") is int id) return id;
            }
        }
        return CreateCategory(name, folderPath, mask);
    }

    /// <summary>Assigns an entry to a category (it then appears under that category inside IDM).</summary>
    public void SetCategory(string id, int categoryId)
    {
        using var k = Registry.CurrentUser.OpenSubKey($@"{_basePath}\{id}", writable: true)
            ?? throw new InvalidOperationException($"IDM entry {id} not found.");
        k.SetValue("categoryID", categoryId, RegistryValueKind.DWord);
    }

    // ---------- Queue (Queue subkey: space-separated entry ids in execution order) ----------

    public List<int> ReadQueueOrder()
    {
        using var q = Registry.CurrentUser.OpenSubKey(_basePath + @"\Queue");
        var raw = q?.GetValue("Queue");
        return raw switch
        {
            string s => s.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                         .Select(x => int.TryParse(x, out int v) ? v : -1).Where(v => v >= 0).ToList(),
            int[] arr => arr.ToList(),
            _ => new List<int>(),
        };
    }

    public void WriteQueueOrder(IReadOnlyList<int> order)
    {
        using var q = Registry.CurrentUser.CreateSubKey(_basePath + @"\Queue");
        q.SetValue("Queue", string.Join(" ", order), RegistryValueKind.String);
    }

    /// <summary>Moves entries to the front of IDM's queue (priority) and marks them queued (queueID=1).</summary>
    public void MoveEntriesToQueueFront(IReadOnlyList<string> ids)
    {
        var parsed = ids.Select(id => int.TryParse(id, out int v) ? v : -1).Where(v => v >= 0).ToList();
        var current = ReadQueueOrder();
        var reordered = QueueOrder.Reorder(current, parsed);
        // Include ids that were not in the queue yet (appended at front in given order)
        foreach (int p in parsed) if (!reordered.Contains(p)) reordered.Insert(parsed.IndexOf(p), p);
        WriteQueueOrder(reordered);
        foreach (string id in ids) SetQueueId(id, 1);
    }

    /// <summary>Removes entries from IDM's queue (order list and queueID=0).</summary>
    public void RemoveFromQueue(IReadOnlyList<string> ids)
    {
        var parsed = ids.Select(id => int.TryParse(id, out int v) ? v : -1).Where(v => v >= 0).ToHashSet();
        var current = ReadQueueOrder().Where(x => !parsed.Contains(x)).ToList();
        WriteQueueOrder(current);
        foreach (string id in ids) SetQueueId(id, 0);
    }

    private void SetQueueId(string id, int queueId)
    {
        using var k = Registry.CurrentUser.OpenSubKey($@"{_basePath}\{id}", writable: true);
        k?.SetValue("queueID", queueId, RegistryValueKind.DWord);
    }

    /// <summary>Exports the Queue subkey to a .reg file (backup before queue edits).</summary>
    public string ExportQueueBackup(string folder)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "queue.reg");
        var psi = new ProcessStartInfo("reg.exe", $"export \"HKCU\\{_basePath}\\Queue\" \"{file}\" /y")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi);
        proc!.WaitForExit();
        if (proc.ExitCode != 0 || !File.Exists(file) || new FileInfo(file).Length == 0)
            throw new InvalidOperationException("Queue backup export failed.");
        return file;
    }

    /// <summary>Sets the main download folder (LocalPathW, REG_BINARY UTF-16).</summary>
    public void SetDownloadFolder(string folder)
    {
        using var root = Registry.CurrentUser.OpenSubKey(_basePath, writable: true)
            ?? throw new InvalidOperationException("DownloadManager key not found.");
        root.SetValue("LocalPathW", System.Text.Encoding.Unicode.GetBytes(folder), RegistryValueKind.Binary);
    }

    /// <summary>Sets the temporary directory (TempPath).</summary>
    public void SetTempPath(string tempPath)
    {
        using var root = Registry.CurrentUser.OpenSubKey(_basePath, writable: true)
            ?? throw new InvalidOperationException("DownloadManager key not found.");
        root.SetValue("TempPath", tempPath, RegistryValueKind.String);
    }

    /// <summary>Sets a category's folder by category ID. Returns false if no such category exists.</summary>
    public bool SetCategoryFolderPath(int categoryId, string folder)
    {
        using var tree = Registry.CurrentUser.OpenSubKey(_basePath + @"\FoldersTree", writable: true);
        if (tree == null) return false;
        foreach (var name in tree.GetSubKeyNames())
        {
            using var k = tree.OpenSubKey(name, writable: true);
            if (k?.GetValue("ID") is int id && id == categoryId)
            {
                k.SetValue("pathW", System.Text.Encoding.Unicode.GetBytes(folder), RegistryValueKind.Binary);
                return true;
            }
        }
        return false;
    }

    private static long ParseSize(object? value) => value switch
    {
        byte[] b when b.Length >= 8 => BitConverter.ToInt64(b, 0),
        byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
        byte[] b when b.Length > 0 => b[0],
        int i => i,
        long l => l,
        _ => 0,
    };
}
