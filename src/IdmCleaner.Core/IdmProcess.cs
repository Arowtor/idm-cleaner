using System.Diagnostics;

namespace IdmCleaner.Core;

public static class IdmProcess
{
    public static bool IsRunning() => GetProcesses().Length > 0;

    public static bool TryCloseGracefully(int waitSeconds = 8)
    {
        foreach (var p in GetProcesses())
        {
            try { p.CloseMainWindow(); } catch { }
        }
        var deadline = DateTime.UtcNow.AddSeconds(waitSeconds);
        while (DateTime.UtcNow < deadline)
        {
            if (!IsRunning()) return true;
            Thread.Sleep(250);
        }
        return !IsRunning();
    }

    public static void Kill()
    {
        foreach (var p in GetProcesses())
        {
            try { p.Kill(); p.WaitForExit(5000); } catch { }
        }
    }

    public static void StartDefault(string? exePath = null)
    {
        exePath ??= new RegistryStore().GetIdmExePath();
        if (exePath == null || !File.Exists(exePath)) return;
        Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
    }

    private static Process[] GetProcesses()
    {
        var procs = Process.GetProcessesByName("IDMan");
        return procs;
    }
}
