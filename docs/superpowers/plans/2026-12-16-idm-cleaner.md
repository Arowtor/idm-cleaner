# IDM Cleaner Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Standalone Windows app that reads IDM's completed-download list from the registry,
scans `D:\Downloads` (recursive) like Everything, classifies each entry
Found / NotFound / Suspicious, and deletes user-selected entries from the IDM list
with a mandatory `.reg` backup (IDM closed during deletion).

**Architecture:** `IdmCleaner.Core` (net8.0 library: models, candidate-name generation,
parallel file index, matcher, registry read/backup/delete behind a base-path parameter)
+ `IdmCleaner.App` (net8.0-windows WinForms UI) + console test runner (no external packages).

**Tech Stack:** C# / .NET 8, WinForms, Microsoft.Win32 registry API, `reg export` for backup.

**Spec:** `docs/superpowers/specs/2026-12-16-idm-cleaner-design.md`

## Global Constraints

- Only `Status=3` (completed) entries are scanned by default.
- Scan roots default `D:\Downloads`, recursive, all subfolders.
- Deletion NEVER happens without: user-selected ids + verified backup files on disk + IDM process closed.
- Tests must never touch the real `HKCU\Software\DownloadManager` base; deletion tests use
  `HKCU\Software\IDMCleanerTest`.
- No NuGet dependencies (offline-safe build: `dotnet build` with framework refs only).
- Files on disk are never modified/deleted; only IDM registry entries.

## Review Focus

- YouTube/grabber entries whose `FileName` is a URL with query string → query stripped, local-name
  candidates added; such entries may land in NotFound — UI shows raw name so user can untick. (Task 1 test)
- Same filename, different file (size differs) → Suspicious, never auto-Found. (Task 1 test)
- Persian/Unicode and URL-encoded (`%20`) names → decoded + case-insensitive match. (Task 1 test)
- IDM still running during deletion → IDM silently restores entries; deletion flow must close IDM first. (Task 3)
- Backup export fails silently → deletion must abort if any backup file missing/empty. (Task 2 test)

---

### Task 1: Core matching (candidates, index, classifier)

**Files:**
- Create: `src/IdmCleaner.Core/IdmCleaner.Core.csproj`, `Models.cs`, `NameCandidates.cs`, `FileIndex.cs`, `Matcher.cs`
- Test: `tests/IdmCleaner.Tests/Program.cs` (console runner, custom asserts, exit code)

**Interfaces:**
- Produces: `IdmEntry`, `NameCandidates.Build(string? fileNameRaw, string? localFileName) : List<string>`,
  `FileIndex.Build(IEnumerable<string> roots, IProgress<int>? progress = null) : FileIndex`,
  `FileIndex.Lookup(string name) : IReadOnlyList<FileHit>`, `Matcher.Classify(IdmEntry, FileIndex) : MatchResult`,
  `MatchCategory { Found, NotFound, Suspicious }`

- [ ] Write failing tests: decode `%20`+strip `?query`; size-match ⇒ Found; same-name wrong-size ⇒ Suspicious;
      absent ⇒ NotFound; Persian filename found case-insensitively.
- [ ] Run tests → FAIL (types missing).
- [ ] Implement models/candidates/index/matcher (parallel enumeration via `Parallel.ForEach` over
      `Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)` with inaccessible-skip options).
- [ ] Run tests → PASS.

### Task 2: Registry store (read, backup, delete)

**Files:**
- Create: `src/IdmCleaner.Core/RegistryStore.cs`, `IdmProcess.cs`
- Test: extend `tests/IdmCleaner.Tests/Program.cs`

**Interfaces:**
- Consumes: `IdmEntry`. Produces: `RegistryStore(string basePath = @"Software\DownloadManager")`,
  `ReadEntries(int? statusFilter) : List<IdmEntry>`,
  `ExportBackup(IReadOnlyList<string> ids, string folder) : List<string>` (throws if any export missing/empty),
  `DeleteEntries(IReadOnlyList<string> ids) : List<string>`,
  `IdmProcess.IsRunning() : bool`, `TryCloseGracefully() : bool`, `Kill()`, `StartDefault()`

- [ ] Write failing tests against `HKCU\Software\IDMCleanerTest`: create 2 fixture keys, read filters by
      Status, export backup (files exist non-empty), delete one, other remains; cleanup test key in `finally`.
- [ ] Run → FAIL. Implement (FileSize parsed from `byte[]` LE / int / long registry values).
- [ ] Run → PASS.

### Task 3: WinForms app

**Files:**
- Create: `src/IdmCleaner.App/IdmCleaner.App.csproj`, `Program.cs`, `MainForm.cs`

**Interfaces:**
- Consumes all Core APIs. UI: root textbox (default `D:\Downloads`) + Browse; Scan button (async,
  progress bar); grid (checkbox, ID, FileName, Category, MatchedPath, Size, DateAdded);
  filter combo (All/NotFound/Found/Suspicious); NotFound rows pre-checked; Export CSV;
  Delete-selected button → confirm dialog (count + backup folder) → backup → close IDMan
  (graceful, confirm-to-kill) → delete registry keys → optional relaunch → summary dialog.

- [ ] Build app (`dotnet build` PASS, no warnings-as-errors).
- [ ] Publish single-file exe to `F:\AI\IDM\dist\IdmCleaner.exe`.

### Task 4: Live read-only verification

- [ ] Run a small console scan against the real registry (read-only) + real `D:\Downloads`;
      print counts per category; manually verify ≥3 NotFound names by independent disk search
      (`Get-ChildItem -Recurse -Filter <name>`) and ≥3 Found paths exist.
- [ ] Report results to user; real deletion ONLY via the app with user present/confirming.
