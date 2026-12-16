using IdmCleaner.Core;
using Microsoft.Win32;

int passed = 0, failed = 0;
void Check(string name, bool condition, string detail = "")
{
    if (condition) { passed++; Console.WriteLine($"PASS: {name}"); }
    else { failed++; Console.WriteLine($"FAIL: {name} {detail}"); }
}

// ---------- Task 1: candidates / index / matcher ----------

var c1 = NameCandidates.Build("01%20Gharibeh%20Ashena.mp3", @"D:\temp\01-20Gharibeh-20Ashe_1000\01-20Gharibeh-20Ashe.mp3");
Check("candidates decode %20", c1.Any(x => x.Equals("01 Gharibeh Ashena.mp3", StringComparison.OrdinalIgnoreCase)), string.Join(" | ", c1));

var c2 = NameCandidates.Build("videoplayback?expire=123&ei=abc", @"D:\temp\x\my song.mp3");
Check("candidates drop extensionless junk names from URL/temp (videoplayback false hits)",
    !c2.Any(x => x.Equals("videoplayback", StringComparison.OrdinalIgnoreCase)), string.Join(" | ", c2));
Check("candidates include local name", c2.Any(x => x.Equals("my song.mp3", StringComparison.OrdinalIgnoreCase)), string.Join(" | ", c2));

string root = Path.Combine(Path.GetTempPath(), "idmcleaner_tests_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(root, "sub"));
File.WriteAllBytes(Path.Combine(root, "sub", "song one.mp3"), new byte[100]);
File.WriteAllBytes(Path.Combine(root, "SongTwo.MP3"), new byte[50]);
File.WriteAllBytes(Path.Combine(root, "sub", "آهنگ.mp3"), new byte[10]);
try
{
    var index = FileIndex.Build(new[] { root });

    var e1 = new IdmEntry { Id = "1", FileNameRaw = "song%20one.mp3", FileSizeBytes = 100 };
    var m1 = Matcher.Classify(e1, index);
    Check("matcher found by size in subfolder", m1.Category == MatchCategory.Found && m1.MatchedPath != null && m1.MatchedPath.EndsWith("song one.mp3"), m1.Category.ToString());

    var e2 = new IdmEntry { Id = "2", FileNameRaw = "song one.mp3", FileSizeBytes = 999 };
    var m2 = Matcher.Classify(e2, index);
    Check("matcher suspicious on size mismatch", m2.Category == MatchCategory.Suspicious, m2.Category.ToString());
    Check("suspicious reason includes disk creation date for verification",
        (m2.DiskNote ?? "").Contains(DateTime.Now.Year.ToString()), m2.DiskNote ?? m2.Reason);

    var e3 = new IdmEntry { Id = "3", FileNameRaw = "does-not-exist.bin", FileSizeBytes = 123 };
    var m3 = Matcher.Classify(e3, index);
    Check("matcher notfound when absent", m3.Category == MatchCategory.NotFound, m3.Category.ToString());

    var e4 = new IdmEntry { Id = "4", FileNameRaw = "songtwo.mp3", FileSizeBytes = 0 };
    var m4 = Matcher.Classify(e4, index);
    Check("matcher found by name case-insensitive when size unknown", m4.Category == MatchCategory.Found, m4.Category.ToString());

    var e5 = new IdmEntry { Id = "5", FileNameRaw = "آهنگ.mp3", FileSizeBytes = 10 };
    var m5 = Matcher.Classify(e5, index);
    Check("matcher found Persian filename", m5.Category == MatchCategory.Found, m5.Category.ToString());

    // ExpectedPath is IDM's stored final path (EncLNFSW). File moved elsewhere => FoundMoved.
    File.WriteAllBytes(Path.Combine(root, "sub", "gone.zip"), new byte[42]);
    var index2 = FileIndex.Build(new[] { root });
    var e6 = new IdmEntry
    {
        Id = "6",
        FileNameRaw = "gone.zip",
        FileSizeBytes = 42,
        ExpectedPath = Path.Combine(root, "expected", "gone.zip"),
    };
    var m6 = Matcher.Classify(e6, index2);
    Check("matcher found-moved when stored path missing but file exists elsewhere",
        m6.Category == MatchCategory.FoundMoved && m6.MatchedPath != null && m6.MatchedPath.EndsWith("gone.zip"), m6.Category.ToString());

    var e7 = new IdmEntry
    {
        Id = "7",
        FileNameRaw = "gone.zip",
        FileSizeBytes = 42,
        ExpectedPath = Path.Combine(root, "sub", "gone.zip"),
    };
    var m7 = Matcher.Classify(e7, index2);
    Check("matcher found-exact when stored path exists", m7.Category == MatchCategory.Found, m7.Category.ToString());

    // Same-size file under a DIFFERENT name than IDM's stored name must never be
    // treated as fixable (wouldpoint IDM at the wrong file).
    File.WriteAllBytes(Path.Combine(root, "sub", "other2.bin"), new byte[43]);
    var index3 = FileIndex.Build(new[] { root });
    var e8 = new IdmEntry
    {
        Id = "8",
        FileNameRaw = "other2.bin",
        FileSizeBytes = 43,
        ExpectedPath = Path.Combine(root, "expected", "onlyexpected.bin"),
    };
    var m8 = Matcher.Classify(e8, index3);
    Check("matcher suspicious (not fixable) when same-size hit has different name than stored",
        m8.Category == MatchCategory.Suspicious, m8.Category.ToString());

    // Duplicate-download suffix variant (_2) with same size: same file, fixable.
    File.WriteAllBytes(Path.Combine(root, "sub", "track.mp3"), new byte[44]);
    var index4 = FileIndex.Build(new[] { root });
    var e9 = new IdmEntry
    {
        Id = "9",
        FileNameRaw = "track_2.mp3",
        FileSizeBytes = 44,
        ExpectedPath = Path.Combine(root, "expected", "track_2.mp3"),
    };
    var m9 = Matcher.Classify(e9, index4);
    Check("matcher found-moved for duplicate-suffix variant with same size",
        m9.Category == MatchCategory.FoundMoved, m9.Category.ToString());
}
finally
{
    try { Directory.Delete(root, recursive: true); } catch { }
}

// ---------- Task 2: registry store (test key only, never real IDM key) ----------

const string testBase = @"Software\IDMCleanerTest";
try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
try
{
    using (var baseKey = Registry.CurrentUser.CreateSubKey(testBase))
    {
        baseKey.SetValue("LocalPathW", System.Text.Encoding.Unicode.GetBytes(@"D:\Downloads\"), RegistryValueKind.Binary);
        baseKey.SetValue("TempPath", @"D:\idm_temp", RegistryValueKind.String);
    }
    void MakeEntry(string id, int status, string fileName, byte[]? size)
    {
        using var k = Registry.CurrentUser.CreateSubKey($@"{testBase}\{id}");
        k.SetValue("Status", status, RegistryValueKind.DWord);
        k.SetValue("FileName", fileName, RegistryValueKind.String);
        k.SetValue("dateAdded", "Jan 01 12:00:00 2025", RegistryValueKind.String);
        if (size != null) k.SetValue("FileSize", size, RegistryValueKind.Binary);
    }
    void MakeCategory(string catName, int catId, string path)
    {
        using var k = Registry.CurrentUser.CreateSubKey($@"{testBase}\FoldersTree\{catName}");
        k.SetValue("ID", catId, RegistryValueKind.DWord);
        k.SetValue("pathW", System.Text.Encoding.Unicode.GetBytes(path), RegistryValueKind.Binary);
    }
    MakeCategory("Music", 2, @"D:\MyMusic\");
    MakeCategory("Video", 3, @"D:\Downloads\Video");
    MakeCategory("MusicCopy", 2, @"D:\MyMusic"); // duplicate path, must be deduped
    MakeEntry("9001", 3, "a%20b.mp3", BitConverter.GetBytes(12345));
    MakeEntry("9002", 0, "unfinished.bin", BitConverter.GetBytes(7));
    MakeEntry("9003", 3, "c.bin", null);
    // 9004: EncLNFSW = real vector from a live IDM entry (XOR-15 UTF-16LE + NUL).
    // Plaintext is D:\Downloads\Programs\tailscale-setup-1.84.2.exe
    using (var k4 = Registry.CurrentUser.CreateSubKey($@"{testBase}\9004"))
    {
        k4.SetValue("Status", 3, RegistryValueKind.DWord);
        k4.SetValue("FileName", "whatever.exe", RegistryValueKind.String);
        k4.SetValue("EncLNFSW", Convert.FromBase64String(
            "SwA1AFMASwBgAHgAYQBjAGAAbgBrAHwAUwBfAH0AYABoAH0AbgBiAHwAUwB7AG4AZgBjAHwAbABuAGMAagAiAHwAagB7AHoAfwAiAD4AIQA3ADsAIQA9ACEAagB3AGoAAAA="),
            RegistryValueKind.Binary);
    }

    var store = new RegistryStore(testBase);

    Check("registry download folder from LocalPathW", store.GetDownloadFolder() == @"D:\Downloads", store.GetDownloadFolder() ?? "null");
    Check("registry temp path from TempPath", store.GetTempPath() == @"D:\idm_temp", store.GetTempPath() ?? "null");

    var completed = store.ReadEntries(statusFilter: 3);
    Check("readEntries filters Status=3", completed.Count == 3 && completed.Any(e => e.Id == "9001") && completed.Any(e => e.Id == "9003") && completed.Any(e => e.Id == "9004"), string.Join(",", completed.Select(e => e.Id)));
    Check("readEntries parses binary FileSize", completed.First(e => e.Id == "9001").FileSizeBytes == 12345);

    var scanFolders = store.GetScanFolders();
    Check("getScanFolders includes main + all category folders deduped",
        scanFolders.Contains(@"D:\Downloads") && scanFolders.Contains(@"D:\MyMusic") && scanFolders.Contains(@"D:\Downloads\Video")
        && scanFolders.Count(s => s.Equals(@"D:\MyMusic", StringComparison.OrdinalIgnoreCase)) == 1,
        string.Join(";", scanFolders));
    Check("getCategoryFolder by ID", store.GetCategoryFolder(2) == @"D:\MyMusic", store.GetCategoryFolder(2) ?? "null");

    string backupDir = Path.Combine(Path.GetTempPath(), "idmcleaner_backup_" + Guid.NewGuid().ToString("N"));
    var backups = store.ExportBackup(new[] { "9001", "9002" }, backupDir);
    Check("exportBackup creates non-empty .reg files", backups.Count == 2 && backups.All(f => File.Exists(f) && new FileInfo(f).Length > 0));

    bool threw = false;
    try { store.ExportBackup(new[] { "999999" }, backupDir); } catch (Exception) { threw = true; }
    Check("exportBackup throws for missing id (abort deletion)", threw);

    var withExpected = store.ReadEntries(statusFilter: null).First(e => e.Id == "9004");
    Check("readEntries decodes EncLNFSW expected path",
        withExpected.ExpectedPath == @"D:\Downloads\Programs\tailscale-setup-1.84.2.exe",
        withExpected.ExpectedPath ?? "null");

    store.FixPath("9004", @"E:\New Folder\file.exe");
    using (var k4 = Registry.CurrentUser.OpenSubKey($@"{testBase}\9004"))
    {
        var raw = (byte[])k4!.GetValue("EncLNFSW")!;
        var obf = System.Text.Encoding.Unicode.GetString(raw);
        var plain = new string(obf.Select(c => c == '\0' ? '\0' : (char)(c ^ 15)).ToArray()).TrimEnd('\0');
        Check("fixPath writes XOR-15 EncLNFSW with NUL terminator",
            plain == @"E:\New Folder\file.exe" && raw.Length == 2 * (@"E:\New Folder\file.exe".Length + 1),
            plain);
    }

    store.FixSuspicious("9004", @"E:\New Folder\file.exe", 777001);
    var afterSuspiciousFix = store.ReadEntries(statusFilter: null).First(e => e.Id == "9004");
    Check("fixSuspicious writes path and new size (manual verification)",
        afterSuspiciousFix.ExpectedPath == @"E:\New Folder\file.exe" && afterSuspiciousFix.FileSizeBytes == 777001,
        $"{afterSuspiciousFix.ExpectedPath} size={afterSuspiciousFix.FileSizeBytes}");

    var deleted = store.DeleteEntries(new[] { "9001" });
    Check("deleteEntries removes only selected", deleted.Count == 1
        && Registry.CurrentUser.OpenSubKey($@"{testBase}\9001") == null
        && Registry.CurrentUser.OpenSubKey($@"{testBase}\9003") != null, string.Join(",", deleted));

    try { Directory.Delete(backupDir, recursive: true); } catch { }
}
finally
{
    try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
}

// ---------- Task 2b: Everything es.exe optional accelerator ----------

Check("everything es bogus path returns null (fallback to parallel scan)",
    EverythingEs.TryBuild(new[] { root }, @"C:\nonexistent\es.exe") == null);
Check("everything finder does not crash", EverythingEs.FindEsExe() is null || File.Exists(EverythingEs.FindEsExe()));

// ---------- Task 2c: overlapping roots are scanned once ----------

string dedupRoot = Path.Combine(Path.GetTempPath(), "idmcleaner_dedup_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(dedupRoot, "sub"));
File.WriteAllBytes(Path.Combine(dedupRoot, "a.txt"), new byte[1]);
File.WriteAllBytes(Path.Combine(dedupRoot, "sub", "b.txt"), new byte[1]);
try
{
    var dedupIndex = FileIndex.Build(new[] { dedupRoot, Path.Combine(dedupRoot, "sub") });
    Check("fileIndex dedups overlapping roots", dedupIndex.TotalFiles == 2 && dedupIndex.Lookup("b.txt").Count == 1,
        $"total={dedupIndex.TotalFiles}");
}
finally { try { Directory.Delete(dedupRoot, recursive: true); } catch { } }

// ---------- Task 2d: all fixed drives (for files moved anywhere) ----------

var driveRoots = FileIndex.AllFixedDriveRoots();
Check("allFixedDriveRoots returns existing fixed drive roots",
    driveRoots.Count >= 1 && driveRoots.All(r => r.EndsWith(":\\") && Directory.Exists(r)),
    string.Join(";", driveRoots));

// ---------- Task 5: IDM temp (DwnlData) folder scanner ----------

string tempFixture = Path.Combine(Path.GetTempPath(), "idmcleaner_temp_" + Guid.NewGuid().ToString("N"));
string userFixture = Path.Combine(tempFixture, "DwnlData", "TestUser");
Directory.CreateDirectory(Path.Combine(userFixture, "orphan_999"));
Directory.CreateDirectory(Path.Combine(userFixture, "done_5"));
Directory.CreateDirectory(Path.Combine(userFixture, "paused_7"));
Directory.CreateDirectory(Path.Combine(userFixture, "plainfolder"));
File.WriteAllBytes(Path.Combine(userFixture, "orphan_999", "part0"), new byte[100]);
File.WriteAllBytes(Path.Combine(userFixture, "done_5", "part0"), new byte[50]);
File.WriteAllBytes(Path.Combine(userFixture, "paused_7", "a.bin"), new byte[30]);
File.WriteAllBytes(Path.Combine(userFixture, "paused_7", "b.bin"), new byte[40]);
File.WriteAllBytes(Path.Combine(userFixture, "plainfolder", "x.bin"), new byte[10]);
try
{
    var statuses = new Dictionary<string, int?> { ["5"] = 3, ["7"] = 0 };
    var scanned = TempScanner.Scan(tempFixture, statuses);
    TempFolderInfo? Find(string name) => scanned.FirstOrDefault(t => t.FolderName == name);
    Check("temp scanner orphan (entry gone)", Find("orphan_999")?.Category == TempCategory.Orphan && Find("orphan_999")?.EntryId == "999");
    Check("temp scanner completed leftover", Find("done_5")?.Category == TempCategory.CompletedLeftover);
    Check("temp scanner incomplete keeps entry", Find("paused_7")?.Category == TempCategory.Incomplete && Find("paused_7")?.SizeBytes == 70 && Find("paused_7")?.FileCount == 2);
    Check("temp scanner no-id folder is orphan", Find("plainfolder")?.Category == TempCategory.Orphan);
}
finally { try { Directory.Delete(tempFixture, recursive: true); } catch { } }

// ---------- Task 6: automation planner + settings ----------

MatchResult Res(MatchCategory c) => new(c, @"D:\x\file.bin", 123, 1, "test");
var classified = new List<(string, MatchResult)>
{
    ("10", Res(MatchCategory.Found)),
    ("11", Res(MatchCategory.FoundMoved)),
    ("12", Res(MatchCategory.NotFound)),
    ("13", Res(MatchCategory.Suspicious)),
};
var tempList = new List<TempFolderInfo>
{
    new(@"D:\t\DwnlData\u\orphan_99", "orphan_99", "99", TempCategory.Orphan, 100, 1, DateTime.Now),
    new(@"D:\t\DwnlData\u\done_5", "done_5", "5", TempCategory.CompletedLeftover, 200, 1, DateTime.Now),
    new(@"D:\t\DwnlData\u\paused_7", "paused_7", "7", TempCategory.Incomplete, 300, 1, DateTime.Now),
};

var defaultPlan = AutomationPlanner.Build(classified, tempList, new AutomationOptions());
Check("automation default: fixes moved, cleans safe temp, keeps notfound+suspicious manual",
    defaultPlan.FixEntryIds.SequenceEqual(new[] { "11" })
    && defaultPlan.DeleteEntryIds.Count == 0
    && defaultPlan.TempFoldersToDelete.Count == 2
    && defaultPlan.TempFoldersToDelete.All(t => t.Category != TempCategory.Incomplete),
    $"fix=[{string.Join(",", defaultPlan.FixEntryIds)}] del=[{string.Join(",", defaultPlan.DeleteEntryIds)}] temp={defaultPlan.TempFoldersToDelete.Count}");

var aggressivePlan = AutomationPlanner.Build(classified, tempList, new AutomationOptions { DeleteNotFoundEntries = true });
Check("automation opt-in: deletes notfound but NEVER suspicious automatically",
    aggressivePlan.DeleteEntryIds.SequenceEqual(new[] { "12" }), string.Join(",", aggressivePlan.DeleteEntryIds));

var offPlan = AutomationPlanner.Build(classified, tempList,
    new AutomationOptions { FixMovedPaths = false, CleanSafeTemp = false });
Check("automation options can disable fix and temp cleanup",
    offPlan.FixEntryIds.Count == 0 && offPlan.TempFoldersToDelete.Count == 0);

string settingsPath = Path.Combine(Path.GetTempPath(), "idmcleaner_settings_" + Guid.NewGuid().ToString("N") + ".json");
try
{
    var store2 = new SettingsStore(settingsPath);
    var loadedDefaults = store2.Load();
    Check("settings defaults when file missing", loadedDefaults.AutoScanOnStart && !loadedDefaults.Automation.DeleteNotFoundEntries);
    Check("settings default language is English", loadedDefaults.Language == "en", loadedDefaults.Language);
    store2.Save(new AppSettings
    {
        AutoScanOnStart = false,
        IncludeAllDrives = true,
        Language = "fa",
        Automation = new AutomationOptions { DeleteNotFoundEntries = true },
    });
    var reloaded = store2.Load();
    Check("settings roundtrip", !reloaded.AutoScanOnStart && reloaded.IncludeAllDrives && reloaded.Automation.DeleteNotFoundEntries);
    Check("settings language roundtrip", reloaded.Language == "fa", reloaded.Language);
}
finally { try { File.Delete(settingsPath); } catch { } }

Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
