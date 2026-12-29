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

// ---------- Task 7: full backup / restore / links / vault ----------

// Recreate fixture entries (earlier sections cleaned the test key up).
try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
using (var bk = Registry.CurrentUser.CreateSubKey(testBase))
{
    bk.SetValue("TempPath", @"D:\idm_temp", RegistryValueKind.String);
}
using (var k1 = Registry.CurrentUser.CreateSubKey($@"{testBase}\9001"))
{
    k1.SetValue("Status", 3, RegistryValueKind.DWord);
    k1.SetValue("FileName", "a%20b.mp3", RegistryValueKind.String);
    k1.SetValue("FileSize", BitConverter.GetBytes(12345L), RegistryValueKind.Binary);
    k1.SetValue("dateAdded", "Jan 01 12:00:00 2025", RegistryValueKind.String);
}
using (var k2 = Registry.CurrentUser.CreateSubKey($@"{testBase}\9002"))
{
    k2.SetValue("Status", 0, RegistryValueKind.DWord);
    k2.SetValue("FileName", "unfinished.bin", RegistryValueKind.String);
    k2.SetValue("FileSize", BitConverter.GetBytes(7L), RegistryValueKind.Binary);
}

string bkPass = "correct horse battery staple";
string blob = BackupCrypto.Encrypt("secret-payload-123", bkPass);
Check("backup crypto roundtrip", BackupCrypto.Decrypt(blob, bkPass) == "secret-payload-123");
bool wrongPassThrew = false;
try { BackupCrypto.Decrypt(blob, "wrong"); } catch (Exception) { wrongPassThrew = true; }
Check("backup crypto wrong passphrase throws", wrongPassThrew);

// Fixture: fake AppData\IDM + temp root, entries already exist in test registry (9002/9003/9004 remain)
string fakeAppData = Path.Combine(Path.GetTempPath(), "idmcleaner_appdata_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(fakeAppData, "Scheduler"));
File.WriteAllText(Path.Combine(fakeAppData, "sts_list.dat"), "fake-dat-content");
File.WriteAllText(Path.Combine(fakeAppData, "UrlHistory.txt"), "https://example.com/x");
using (var kx = Registry.CurrentUser.CreateSubKey($@"{testBase}\9001"))
{
    kx.SetValue("Url0", "https://files.example.com/a%20b.mp3?token=1", RegistryValueKind.String);
    kx.SetValue("Host", "files.example.com", RegistryValueKind.String);
    kx.SetValue("Referer", "https://example.com/page1", RegistryValueKind.String);
    kx.SetValue("categoryID", 2, RegistryValueKind.DWord);
}
try
{
    var bkOptions = new FullBackupOptions
    {
        RegistryBasePath = testBase,
        AppDataIdmFolderOverride = fakeAppData,
        Passphrase = bkPass,
    };
    string zipPath = Path.Combine(Path.GetTempPath(), "idmcleaner_backup_" + Guid.NewGuid().ToString("N") + ".idmbak");
    var info = FullBackupService.Create(zipPath, bkOptions, new[] { "archive-pass-1", "archive-pass-2" });
    Check("full backup creates zip and reports encrypted passwords",
        File.Exists(zipPath) && info.PasswordsEncrypted && info.EntryCount >= 2, info.EntryCount.ToString());

    var inspected = FullBackupService.Inspect(zipPath);
    Check("full backup inspect roundtrip", inspected.EntryCount == info.EntryCount);

    var manifest = FullBackupService.ReadManifest(zipPath);
    var m9001 = manifest.FirstOrDefault(m => m.Id == "9001");
    Check("manifest contains url/host/referer for entry",
        m9001 != null && m9001.Url != null && m9001.Url.Contains("files.example.com")
        && m9001.Host == "files.example.com" && m9001.Referer == "https://example.com/page1",
        m9001?.Url ?? "missing");
    Check("manifest sorted by file name",
        manifest.Select(m => m.FileName).SequenceEqual(manifest.Select(m => m.FileName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)));

    // Restore into a DIFFERENT fake appdata + same test registry after deleting one entry.
    string fakeAppData2 = Path.Combine(Path.GetTempPath(), "idmcleaner_appdata2_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(fakeAppData2);
    new RegistryStore(testBase).DeleteEntries(new[] { "9001" });
    var restored = RestoreService.Restore(zipPath,
        new RestoreOptions { RegistryBasePath = testBase, AppDataIdmFolderOverride = fakeAppData2, Passphrase = bkPass });
    Check("restore brings back deleted entry 9001",
        Registry.CurrentUser.OpenSubKey($@"{testBase}\9001") != null);
    Check("restore returns archive passwords from vault",
        restored.ArchivePasswords.SequenceEqual(new[] { "archive-pass-1", "archive-pass-2" }),
        string.Join(",", restored.ArchivePasswords));
    Check("restore copies data files", restored.DataFilesRestored >= 1
        && File.Exists(Path.Combine(fakeAppData2, "sts_list.dat"))
        && File.ReadAllText(Path.Combine(fakeAppData2, "sts_list.dat")) == "fake-dat-content");
    try { File.Delete(zipPath); Directory.Delete(fakeAppData2, recursive: true); } catch { }

    // Links file (separate .idmlinks) with passphrase
    var links = LinkParser.Extract("check https://user:secretpass@Files.Example.COM:8080/a%20b.mp3?x=1, and https://example.com/page. dup https://files.example.com:8080/a%20b.mp3?x=1");
    Check("link parser extracts and dedups urls", links.Count == 2, string.Join(";", links.Select(l => l.Url)));
    Check("link parser extracts url credentials",
        links.Any(l => l.User == "user" && l.Password == "secretpass" && l.Host == "files.example.com"), links.FirstOrDefault()?.User ?? "none");

    string linksPath = Path.Combine(Path.GetTempPath(), "idmcleaner_links_" + Guid.NewGuid().ToString("N") + ".idmlinks");
    LinksFileService.Create(linksPath, links, new[] { "archpw" }, bkPass);
    var loadedLinks = LinksFileService.Load(linksPath, bkPass);
    Check("links file roundtrip with passphrase",
        loadedLinks.Links.Count == 2 && loadedLinks.ArchivePasswords.SequenceEqual(new[] { "archpw" }));
    bool linksWrongThrew = false;
    try { LinksFileService.Load(linksPath, "nope"); } catch (Exception) { linksWrongThrew = true; }
    Check("links file wrong passphrase throws", linksWrongThrew);
    try { File.Delete(linksPath); } catch { }

    // DPAPI vault (local machine passwords)
    string vaultPath = Path.Combine(Path.GetTempPath(), "idmcleaner_vault_" + Guid.NewGuid().ToString("N") + ".dat");
    var vault = new VaultStore(vaultPath);
    vault.Save(new[] { "local-pw-1", "local-pw-2" });
    Check("dpapi vault roundtrip", vault.Load().SequenceEqual(new[] { "local-pw-1", "local-pw-2" }));
    try { File.Delete(vaultPath); } catch { }

    // CLI sender arguments (fallback transport to IDM)
    var cliArgs = IdmLinkSender.BuildCliArguments("https://example.com/f.zip", @"D:\Downloads", "f.zip", addOnly: true);
    Check("cli sender builds /d /p /f /a args",
        cliArgs.Contains("/d") && cliArgs.Contains("/p") && cliArgs.Contains("/f") && cliArgs.Contains("/a") && cliArgs.Contains("/n"),
        string.Join(" ", cliArgs));
}
finally
{
    try { Directory.Delete(fakeAppData, recursive: true); } catch { }
    try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
}

// ---------- Task 8: in-IDM categories + queue order (registry level) ----------

try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
using (var b8 = Registry.CurrentUser.CreateSubKey(testBase)) { b8.SetValue("TempPath", @"D:\idm_temp", RegistryValueKind.String); }
foreach (var (id8, st8) in new[] { ("9001", 3), ("9002", 0), ("9003", 3) })
{
    using var k8 = Registry.CurrentUser.CreateSubKey($@"{testBase}\{id8}");
    k8.SetValue("Status", st8, RegistryValueKind.DWord);
    k8.SetValue("FileName", $"f{id8}.bin", RegistryValueKind.String);
    k8.SetValue("queueID", 0, RegistryValueKind.DWord);
}
using (var qk = Registry.CurrentUser.CreateSubKey($@"{testBase}\Queue"))
{
    qk.SetValue("Queue", "9001 9002 9003", RegistryValueKind.String);
}
try
{
    var store8 = new RegistryStore(testBase);
    Check("queue order pure reorder (front ids first, duplicates of others kept)",
        QueueOrder.Reorder(new[] { 1, 2, 3, 2 }, new[] { 3, 1 }).SequenceEqual(new[] { 3, 1, 2, 2 }));

    Check("read queue order from registry string",
        store8.ReadQueueOrder().SequenceEqual(new[] { 9001, 9002, 9003 }));

    store8.MoveEntriesToQueueFront(new[] { "9003" });
    Check("move to queue front writes order and queueID=1",
        store8.ReadQueueOrder().SequenceEqual(new[] { 9003, 9001, 9002 })
        && Registry.CurrentUser.OpenSubKey($@"{testBase}\9003")!.GetValue("queueID") is int qid && qid == 1);

    store8.RemoveFromQueue(new[] { "9001" });
    Check("remove from queue writes order and queueID=0",
        store8.ReadQueueOrder().SequenceEqual(new[] { 9003, 9002 })
        && Registry.CurrentUser.OpenSubKey($@"{testBase}\9001")!.GetValue("queueID") is int qid0 && qid0 == 0);

    int newCatId = store8.CreateCategory("GamesTest", @"D:\Games\", "iso rar");
    var cats = store8.GetCategories();
    Check("create + list custom category",
        cats.Any(c => c.Id == newCatId && c.Name == "GamesTest" && c.FolderPath == @"D:\Games" && c.Mask == "iso rar"),
        string.Join(";", cats.Select(c => $"{c.Name}#{c.Id}")));
    store8.SetCategory("9001", newCatId);
    Check("set entry categoryID",
        Registry.CurrentUser.OpenSubKey($@"{testBase}\9001")!.GetValue("categoryID") is int cv && cv == newCatId);
}
finally
{
    try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
}

// ---------- Task 9: restore remaps backup paths onto CURRENT IDM paths ----------

try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
using (var b9 = Registry.CurrentUser.CreateSubKey(testBase))
{
    b9.SetValue("LocalPathW", System.Text.Encoding.Unicode.GetBytes(@"D:\OldDownloads\"), RegistryValueKind.Binary);
    b9.SetValue("TempPath", @"D:\OldTemp", RegistryValueKind.String);
}
using (var fc = Registry.CurrentUser.CreateSubKey($@"{testBase}\FoldersTree\Music"))
{
    fc.SetValue("ID", 2, RegistryValueKind.DWord);
    fc.SetValue("mask", "mp3", RegistryValueKind.String);
    fc.SetValue("pathW", System.Text.Encoding.Unicode.GetBytes(@"D:\OldDownloads\Music\"), RegistryValueKind.Binary);
}
using (var fc = Registry.CurrentUser.CreateSubKey($@"{testBase}\FoldersTree\Video"))
{
    fc.SetValue("ID", 3, RegistryValueKind.DWord);
    fc.SetValue("mask", "mkv", RegistryValueKind.String);
    fc.SetValue("pathW", System.Text.Encoding.Unicode.GetBytes(@"E:\OldVideos\"), RegistryValueKind.Binary);
}
void MakeEntry9(string id9, int cat9, string expected9, string tempDir9)
{
    using var k9 = Registry.CurrentUser.CreateSubKey($@"{testBase}\{id9}");
    k9.SetValue("Status", 3, RegistryValueKind.DWord);
    k9.SetValue("FileName", Path.GetFileName(expected9), RegistryValueKind.String);
    k9.SetValue("categoryID", cat9, RegistryValueKind.DWord);
    k9.SetValue("queueID", 0, RegistryValueKind.DWord);
    k9.SetValue("EncLNFSW", RegistryStore.EncodeExpectedPath(expected9), RegistryValueKind.Binary);
    k9.SetValue("LocalPath", tempDir9, RegistryValueKind.String);
    k9.SetValue("LocalFileName", tempDir9 + Path.GetFileName(expected9), RegistryValueKind.String);
    k9.SetValue("LogFileName", tempDir9 + $"log_{id9}.log", RegistryValueKind.String);
}
MakeEntry9("9101", 2, @"D:\OldDownloads\Music\song.mp3", @"D:\OldTemp\DwnlData\OldUser\song_9101\");
MakeEntry9("9102", 3, @"E:\OldVideos\movie.mkv", @"D:\OldTemp\DwnlData\OldUser\movie_9102\");

string fakeAppOld = Path.Combine(Path.GetTempPath(), "idmcleaner_appold_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(fakeAppOld);
File.WriteAllText(Path.Combine(fakeAppOld, "sts_list.dat"), "old-data");
try
{
    string zip9 = Path.Combine(Path.GetTempPath(), "idmcleaner_backup9_" + Guid.NewGuid().ToString("N") + ".idmbak");
    FullBackupService.Create(zip9, new FullBackupOptions
    {
        RegistryBasePath = testBase,
        AppDataIdmFolderOverride = fakeAppOld,
        Passphrase = null,
    }, Array.Empty<string>());

    // Simulate the TARGET machine's current IDM configuration (different layout).
    using (var bcur = Registry.CurrentUser.OpenSubKey(testBase, writable: true))
    {
        bcur!.SetValue("LocalPathW", System.Text.Encoding.Unicode.GetBytes(@"E:\CurrentDownloads\"), RegistryValueKind.Binary);
        bcur.SetValue("TempPath", @"E:\CurrentTemp", RegistryValueKind.String);
    }
    using (var fc = Registry.CurrentUser.OpenSubKey($@"{testBase}\FoldersTree\Music", writable: true))
        fc!.SetValue("pathW", System.Text.Encoding.Unicode.GetBytes(@"E:\CurrentMusic\"), RegistryValueKind.Binary);
    using (var fc = Registry.CurrentUser.OpenSubKey($@"{testBase}\FoldersTree\Video", writable: true))
        fc!.SetValue("pathW", System.Text.Encoding.Unicode.GetBytes(@"F:\CurrentVideos\"), RegistryValueKind.Binary);
    new RegistryStore(testBase).DeleteEntries(new[] { "9101" });

    string fakeAppNew = Path.Combine(Path.GetTempPath(), "idmcleaner_appnew_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(fakeAppNew);
    var res9 = RestoreService.Restore(zip9, new RestoreOptions
    {
        RegistryBasePath = testBase,
        AppDataIdmFolderOverride = fakeAppNew,
        Passphrase = null,
        RemapPathsToCurrent = true,
    });
    var store9 = new RegistryStore(testBase);
    var entries9 = store9.ReadEntries(statusFilter: null);
    Check("restore remaps main folder to current IDM folder",
        store9.GetDownloadFolder() == @"E:\CurrentDownloads", store9.GetDownloadFolder() ?? "null");
    Check("restore remaps temp path to current IDM temp",
        store9.GetTempPath() == @"E:\CurrentTemp", store9.GetTempPath() ?? "null");
    Check("restore remaps category folders to current IDM folders",
        store9.GetCategoryFolder(2) == @"E:\CurrentMusic" && store9.GetCategoryFolder(3) == @"F:\CurrentVideos",
        $"{store9.GetCategoryFolder(2)} / {store9.GetCategoryFolder(3)}");
    Check("restore remaps entry final paths onto current category folders",
        entries9.First(e => e.Id == "9101").ExpectedPath == @"E:\CurrentMusic\song.mp3"
        && entries9.First(e => e.Id == "9102").ExpectedPath == @"F:\CurrentVideos\movie.mkv",
        string.Join(";", entries9.Select(e => $"{e.Id}={e.ExpectedPath}")));
    using (var k9101 = Registry.CurrentUser.OpenSubKey($@"{testBase}\9101"))
    {
        string lp = k9101!.GetValue("LocalPath") as string ?? "";
        Check("restore remaps temp LocalPath to current temp + current user",
            lp.StartsWith($@"E:\CurrentTemp\DwnlData\{Environment.UserName}\song_9101\"), lp);
    }
    Check("restore reports remapped entry count", res9.PathsRemapped == 2, res9.PathsRemapped.ToString());
    Check("restore used current paths flag", res9.UsedCurrentPaths);

    // With remapping OFF, backup paths are preserved verbatim.
    var res9b = RestoreService.Restore(zip9, new RestoreOptions
    {
        RegistryBasePath = testBase,
        AppDataIdmFolderOverride = fakeAppNew,
        Passphrase = null,
        RemapPathsToCurrent = false,
    });
    Check("restore without remap preserves backup paths",
        new RegistryStore(testBase).GetDownloadFolder() == @"D:\OldDownloads"
        && !res9b.UsedCurrentPaths);

    try { File.Delete(zip9); Directory.Delete(fakeAppNew, recursive: true); } catch { }
}
finally
{
    try { Directory.Delete(fakeAppOld, recursive: true); } catch { }
    try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
}

// ---------- Task 10: auto-group by source host into IDM categories ----------

var groupEntries = new List<IdmEntry>
{
    new() { Id = "1", Host = "Files.Example.com", FileNameRaw = "a.mp3" },
    new() { Id = "2", Host = "files.example.com", FileNameRaw = "b.mp3" },
    new() { Id = "3", Host = "cdn.other.net", FileNameRaw = "c.mkv" },
    new() { Id = "4", Host = "cdn.other.net", FileNameRaw = "d.mkv" },
    new() { Id = "5", Host = "cdn.other.net", FileNameRaw = "e.mkv" },
    new() { Id = "6", Host = "single.example.org", FileNameRaw = "solo.zip" },
    new() { Id = "7", Host = null, Url = "https://manual.example.net/x.rar", FileNameRaw = "x.rar" },
    new() { Id = "8", Host = null, Url = "https://manual.example.net/y.rar", FileNameRaw = "y.rar" },
};
var sourceGroups = SourceGrouper.GroupByHost(groupEntries);
Check("auto-group merges hosts case-insensitively and skips singletons",
    sourceGroups.Count == 3
    && sourceGroups[0].Host == "cdn.other.net" && sourceGroups[0].EntryIds.Count == 3
    && sourceGroups.Any(g => g.Host == "files.example.com" && g.EntryIds.SequenceEqual(new[] { "1", "2" }))
    && sourceGroups.Any(g => g.Host == "manual.example.net" && g.EntryIds.Count == 2),
    string.Join(";", sourceGroups.Select(g => $"{g.Host}=[{string.Join(",", g.EntryIds)}]")));
Check("automation auto-group option defaults OFF (opt-in; avoids polluting IDM categories)", !new AutomationOptions().AutoGroupBySource);

try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
try
{
    var store10 = new RegistryStore(testBase);
    int first = store10.CreateOrGetCategoryByName("files.example.com", @"D:\Downloads\", "mp3");
    int again = store10.CreateOrGetCategoryByName("FILES.EXAMPLE.COM", @"D:\Other\", "zip");
    Check("create-or-get category is idempotent by name", first == again && first >= 100, $"{first}/{again}");
}
finally
{
    try { Registry.CurrentUser.DeleteSubKeyTree(testBase, throwOnMissingSubKey: false); } catch { }
}

Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
