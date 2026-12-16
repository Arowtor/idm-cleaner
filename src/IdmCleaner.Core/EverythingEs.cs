using System.Diagnostics;

namespace IdmCleaner.Core;

/// <summary>
/// Optional accelerator: if voidtools Everything is installed, its command-line
/// tool (es.exe) dumps the already-built Everything index (backed by the NTFS
/// MFT) in one call — near-instant. Any failure returns null and the caller
/// falls back to the parallel directory scan. Never required.
/// </summary>
public static class EverythingEs
{
    public static string? FindEsExe()
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (var dir in pathEnv.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                string candidate = Path.Combine(dir.Trim(), "es.exe");
                if (File.Exists(candidate)) return candidate;
            }
        }
        foreach (var candidate in new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Everything", "es.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Everything", "es.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Everything", "es.exe"),
        })
        {
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    /// <summary>Returns null on any failure (caller falls back to parallel scan).</summary>
    public static FileIndex? TryBuild(IEnumerable<string> roots, string? esExe = null, IProgress<int>? progress = null)
    {
        esExe ??= FindEsExe();
        if (esExe == null || !File.Exists(esExe)) return null;

        var index = new FileIndex { UsedEverythingIndex = true };
        try
        {
            foreach (var root in roots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
                var psi = new ProcessStartInfo(esExe,
                    $"-path \"{root.TrimEnd('\\', '/')}\" -type f")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                using var proc = Process.Start(psi);
                if (proc == null) return null;
                string output = proc.StandardOutput.ReadToEnd();
                if (!proc.WaitForExit(120_000))
                {
                    try { proc.Kill(); } catch { }
                    return null;
                }
                if (proc.ExitCode != 0) return null;

                var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                int added = 0;
                foreach (var line in lines)
                {
                    string path = line.Trim();
                    try
                    {
                        if (path.Length == 0 || !File.Exists(path)) continue;
                        index.Add(new FileHit(path, Path.GetFileName(path), -1));
                        added++;
                    }
                    catch { /* skip bad line */ }
                }
                if (added == 0) return null; // suspicious: root exists but nothing returned
                progress?.Report(index.TotalFiles);
            }
        }
        catch
        {
            return null;
        }
        return index.TotalFiles > 0 ? index : null;
    }
}
