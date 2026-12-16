using System.Security.Cryptography;
using System.Text;

namespace IdmCleaner.Core;

/// <summary>
/// Optional backup encryption (AES-GCM, PBKDF2-SHA256). The passphrase is
/// optional: backups without one store the vault payload in plain form inside
/// the archive (flagged in meta), backups with one are encrypted so they stay
/// portable across machines (unlike DPAPI, which is machine/user-bound).
/// Blob format: v1:&lt;salt&gt;:&lt;nonce&gt;:&lt;tag&gt;:&lt;cipher&gt; (base64 parts).
/// </summary>
public static class BackupCrypto
{
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 100_000;

    public static string Encrypt(string plaintext, string passphrase)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] key = DeriveKey(passphrase, salt);
        byte[] plainBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] cipher = new byte[plainBytes.Length];
        byte[] tag = new byte[TagSize];
        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Encrypt(nonce, plainBytes, cipher, tag);
        }
        CryptographicOperations.ZeroMemory(key);
        return string.Join(":", "v1",
            Convert.ToBase64String(salt),
            Convert.ToBase64String(nonce),
            Convert.ToBase64String(tag),
            Convert.ToBase64String(cipher));
    }

    public static string Decrypt(string blob, string passphrase)
    {
        var parts = blob.Split(':');
        if (parts.Length != 5 || parts[0] != "v1")
            throw new InvalidOperationException("Invalid encrypted payload format.");
        byte[] salt = Convert.FromBase64String(parts[1]);
        byte[] nonce = Convert.FromBase64String(parts[2]);
        byte[] tag = Convert.FromBase64String(parts[3]);
        byte[] cipher = Convert.FromBase64String(parts[4]);
        byte[] key = DeriveKey(passphrase, salt);
        byte[] plainBytes = new byte[cipher.Length];
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plainBytes); // throws on wrong passphrase
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
        return Encoding.UTF8.GetString(plainBytes);
    }

    /// <summary>Wraps a JSON payload: encrypted when a passphrase is given, plain otherwise.</summary>
    public static (string Encryption, string Data) Wrap(string payloadJson, string? passphrase)
    {
        if (string.IsNullOrEmpty(passphrase)) return ("none", payloadJson);
        return ("aesgcm", Encrypt(payloadJson, passphrase));
    }

    public static string Unwrap(string encryption, string data, string? passphrase)
    {
        if (encryption == "none") return data;
        if (string.IsNullOrEmpty(passphrase))
            throw new InvalidOperationException("This backup is password-protected; enter the backup passphrase.");
        return Decrypt(data, passphrase);
    }

    private static byte[] DeriveKey(string passphrase, byte[] salt)
    {
        using var pbkdf2 = new Rfc2898DeriveBytes(passphrase, salt, Iterations, HashAlgorithmName.SHA256);
        return pbkdf2.GetBytes(KeySize);
    }
}
