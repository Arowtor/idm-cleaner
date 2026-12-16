using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace IdmCleaner.Core;

/// <summary>
/// Machine-local password vault (archive passwords). Protected with Windows
/// DPAPI (current user) — convenient on this machine, intentionally NOT used
/// for backup files (those use the optional backup passphrase instead, so
/// they restore on any machine).
/// </summary>
public sealed class VaultStore
{
    private readonly string _path;
    public VaultStore(string path) => _path = path;

    public void Save(IReadOnlyList<string> passwords)
    {
        byte[] plain = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(passwords));
        byte[] encrypted = Protect(plain);
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(_path, encrypted);
    }

    public List<string> Load()
    {
        try
        {
            if (!File.Exists(_path)) return new List<string>();
            byte[] plain = Unprotect(File.ReadAllBytes(_path));
            return JsonSerializer.Deserialize<List<string>>(Encoding.UTF8.GetString(plain))
                   ?? new List<string>();
        }
        catch { return new List<string>(); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn, string? szDataDescr, IntPtr pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn, IntPtr ppszDataDescr, IntPtr pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    private static byte[] Protect(byte[] plain)
    {
        var inBlob = MakeBlob(plain);
        try
        {
            if (!CryptProtectData(ref inBlob, "IdmCleaner vault", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var outBlob))
                throw new InvalidOperationException("DPAPI protect failed.");
            try { return CopyBlob(outBlob); }
            finally { LocalFree(outBlob.pbData); }
        }
        finally { Marshal.FreeHGlobal(inBlob.pbData); }
    }

    private static byte[] Unprotect(byte[] encrypted)
    {
        var inBlob = MakeBlob(encrypted);
        try
        {
            if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var outBlob))
                throw new InvalidOperationException("DPAPI unprotect failed.");
            try { return CopyBlob(outBlob); }
            finally { LocalFree(outBlob.pbData); }
        }
        finally { Marshal.FreeHGlobal(inBlob.pbData); }
    }

    private static DataBlob MakeBlob(byte[] data)
    {
        var blob = new DataBlob { cbData = data.Length, pbData = Marshal.AllocHGlobal(data.Length) };
        Marshal.Copy(data, 0, blob.pbData, data.Length);
        return blob;
    }

    private static byte[] CopyBlob(DataBlob blob)
    {
        var result = new byte[blob.cbData];
        Marshal.Copy(blob.pbData, result, 0, blob.cbData);
        return result;
    }
}
