using System.Diagnostics;
using System.Reflection;

namespace IdmCleaner.Core;

public sealed record SendResult(bool Success, bool UsedCom, string? Error);

/// <summary>
/// Sends links to IDM. Primary transport is IDM's COM API
/// (ICIDMLinkTransmitter2.SendLinkToIDM2 — supports referrer, cookies,
/// user/password, save path/name and queue-only mode); fallback is the
/// official IDMan.exe command line (/d /p /f /a /n).
/// </summary>
public sealed class IdmLinkSender
{
    private readonly string? _idmExe;

    public IdmLinkSender(string? idmExePath = null)
    {
        _idmExe = idmExePath ?? new RegistryStore().GetIdmExePath();
    }

    public static string[] BuildCliArguments(string url, string? savePath, string? fileName, bool addOnly)
    {
        var args = new List<string> { "/n", "/d", url };
        if (!string.IsNullOrWhiteSpace(savePath)) { args.Add("/p"); args.Add(savePath); }
        if (!string.IsNullOrWhiteSpace(fileName)) { args.Add("/f"); args.Add(fileName); }
        if (addOnly) args.Add("/a");
        return args.ToArray();
    }

    /// <summary>Last COM transport error (diagnostics; CLI may still have succeeded).</summary>
    public string? LastComError { get; private set; }

    public SendResult Send(CollectedLink link, string? savePath, string? fileName, bool addOnly)
    {
        string? comError = TrySendCom(link, savePath, fileName, addOnly, out bool comOk);
        LastComError = comError;
        if (comOk) return new SendResult(true, true, null);

        string? cliError = TrySendCli(link, savePath, fileName, addOnly, out bool cliOk);
        if (cliOk) return new SendResult(true, false, null);

        return new SendResult(false, false, $"COM: {comError} | CLI: {cliError}");
    }

    private string? TrySendCom(CollectedLink link, string? savePath, string? fileName, bool addOnly, out bool ok)
    {
        ok = false;
        object? com = null;
        try
        {
            Type? progType = Type.GetTypeFromProgID("IDMan.CIDMLinkTransmitter");
            if (progType == null) return "COM ProgID not registered";
            com = Activator.CreateInstance(progType);
            if (com == null) return "COM activation returned null";

            int flags = addOnly ? 3 : 1; // 1 = silent, 2 = add to queue only
            string cleanUrl = link.Url;
            if (Uri.TryCreate(link.Url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.UserInfo))
            {
                var builder = new UriBuilder(uri) { UserName = "", Password = "" };
                cleanUrl = builder.Uri.ToString();
            }
            var transmitter = (IDManLib.ICIDMLinkTransmitter2)com;
            transmitter.SendLinkToIDM2(
                cleanUrl,
                link.Referer ?? "",
                "",
                "",
                link.User ?? "",
                link.Password ?? "",
                savePath ?? "",
                fileName ?? "",
                flags,
                "",
                "");
            ok = true;
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
        finally
        {
            if (com != null && System.Runtime.InteropServices.Marshal.IsComObject(com))
            {
                try { System.Runtime.InteropServices.Marshal.ReleaseComObject(com); } catch { }
            }
        }
    }

    private string? TrySendCli(CollectedLink link, string? savePath, string? fileName, bool addOnly, out bool ok)
    {
        ok = false;
        try
        {
            if (_idmExe == null || !File.Exists(_idmExe)) return "IDMan.exe not found";
            var psi = new ProcessStartInfo(_idmExe) { UseShellExecute = false };
            foreach (string arg in BuildCliArguments(link.Url, savePath, fileName, addOnly))
                psi.ArgumentList.Add(arg);
            using var proc = Process.Start(psi);
            ok = proc != null;
            return ok ? null : "failed to start IDMan.exe";
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    /// <summary>Credentials embedded in the URL (user:pass@host) are already in the link record.</summary>
    private static CollectedLink StripCredentials(CollectedLink link) => link;
}
