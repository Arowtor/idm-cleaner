using System.Diagnostics;
using IdmCleaner.Core;

if (args.Contains("comtest"))
{
    var store0 = new RegistryStore();
    var before = store0.ReadEntries(statusFilter: null).Select(e => e.Id).ToHashSet();
    Console.WriteLine($"entries before: {before.Count}");
    var sender = new IdmLinkSender();
    var link = new CollectedLink("https://example.com/idm-cleaner-spike.txt");
    var result = sender.Send(link, @"D:\Downloads\Programs", "idm-cleaner-spike.txt", addOnly: true);
    Console.WriteLine($"send success={result.Success} usedCom={result.UsedCom} error={result.Error} comError={sender.LastComError}");
    string? foundId = null;
    for (int i = 0; i < 15 && foundId == null; i++)
    {
        await Task.Delay(1000);
        var now = store0.ReadEntries(statusFilter: null);
        var hit = now.Where(e => !before.Contains(e.Id)).OrderByDescending(e => long.Parse(e.Id)).FirstOrDefault()
            ?? now.FirstOrDefault(e => (e.LocalFileName ?? "").Contains("idm-cleaner-spike", StringComparison.OrdinalIgnoreCase));
        if (hit != null) foundId = hit.Id;
    }
    Console.WriteLine(foundId != null
        ? $"SPIKE RESULT: COM/CLI accepted the link, new entry id={foundId} (cleanup needed)"
        : "SPIKE RESULT: link was NOT added to IDM list within 15s");
    return;
}

var store = new RegistryStore();
var folders = store.GetScanFolders();
Console.WriteLine($"IDM folders ({folders.Count}):");
foreach (var f in folders) Console.WriteLine($"  {f}  exists={Directory.Exists(f)}");

string? es = EverythingEs.FindEsExe();
Console.WriteLine($"Everything es.exe: {es ?? "(not found - using parallel scan)"}");

var sw = Stopwatch.StartNew();
var entries = store.ReadEntries(statusFilter: 3);
Console.WriteLine($"Completed entries (Status=3): {entries.Count}");

var index = EverythingEs.TryBuild(folders) ?? FileIndex.Build(folders);
sw.Stop();
Console.WriteLine($"Index built in {sw.Elapsed.TotalSeconds:0.0}s: {index.TotalFiles} files, viaEverything={index.UsedEverythingIndex}");

var results = entries.Select(e => (Entry: e, Result: Matcher.Classify(e, index))).ToList();
foreach (var cat in new[] { MatchCategory.Found, MatchCategory.FoundMoved, MatchCategory.NotFound, MatchCategory.Suspicious })
{
    Console.WriteLine($"{cat}: {results.Count(r => r.Result.Category == cat)}");
}

Console.WriteLine("\n--- sample FOUND MOVED (fixable path in IDM) ---");
foreach (var r in results.Where(r => r.Result.Category == MatchCategory.FoundMoved).Take(8))
    Console.WriteLine($"  id={r.Entry.Id} {r.Entry.DisplayName}\n      IDM expects: {r.Entry.ExpectedPath}\n      actually at: {r.Result.MatchedPath}");

Console.WriteLine("\n--- sample FOUND ---");
foreach (var r in results.Where(r => r.Result.Category == MatchCategory.Found).Take(5))
    Console.WriteLine($"  id={r.Entry.Id} {r.Entry.DisplayName} -> {r.Result.MatchedPath}");

Console.WriteLine("\n--- sample NOT FOUND (verify these are really missing) ---");
foreach (var r in results.Where(r => r.Result.Category == MatchCategory.NotFound).Take(12))
    Console.WriteLine($"  id={r.Entry.Id} name=[{r.Entry.DisplayName}] local=[{Path.GetFileName(r.Entry.LocalFileName)}] size={r.Entry.FileSizeBytes}");

string? tempRoot = store.GetTempPath();
if (tempRoot != null && Directory.Exists(Path.Combine(tempRoot, "DwnlData")))
{
    var allEntries = store.ReadEntries(statusFilter: null);
    var statuses = allEntries.ToDictionary(e => e.Id, e => e.Status);
    var sw2 = Stopwatch.StartNew();
    var temps = TempScanner.Scan(tempRoot, statuses);
    Console.WriteLine($"\n--- IDM temp folders (DwnlData) scanned in {sw2.Elapsed.TotalSeconds:0.0}s ---");
    foreach (var cat in new[] { TempCategory.Orphan, TempCategory.CompletedLeftover, TempCategory.Incomplete })
    {
        var list = temps.Where(t => t.Category == cat).ToList();
        Console.WriteLine($"  {cat}: {list.Count} folders, {list.Sum(t => t.SizeBytes) / 1024d / 1024d / 1024d:0.00} GB");
    }
}

Console.WriteLine("\n--- sample SUSPICIOUS ---");
foreach (var r in results.Where(r => r.Result.Category == MatchCategory.Suspicious).Take(5))
    Console.WriteLine($"  id={r.Entry.Id} {r.Entry.DisplayName} entrySize={r.Entry.FileSizeBytes} diskSize={r.Result.MatchedSize} -> {r.Result.MatchedPath}");
