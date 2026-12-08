using System.Security.Cryptography;
using System.Text;

namespace PhoneBox.Agent.Security;

/// <summary>
/// AES-256-GCM encryption for stored tokens/credentials and PBKDF2+AES-256-GCM encrypted config backups.
/// </summary>
public sealed class SecretVault
{
    private const string Prefix = "enc:v1:";
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int SaltSize = 16;
    private const int Pbkdf2Iterations = 100_000;

    private readonly byte[] _masterKey;
    public string KeyPath { get; }

    public SecretVault(string configDir)
    {
        Directory.CreateDirectory(configDir);
        KeyPath = Path.Combine(configDir, ".vault.key");
        _masterKey = LoadOrCreateKey(KeyPath);
    }

    private static byte[] LoadOrCreateKey(string path)
    {
        if (File.Exists(path))
        {
            var raw = Convert.FromBase64String(File.ReadAllText(path).Trim());
            if (raw.Length == KeySize) return raw;
        }

        var key = RandomNumberGenerator.GetBytes(KeySize);
        File.WriteAllText(path, Convert.ToBase64String(key));
        if (!OperatingSystem.IsWindows())
        {
            try { File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); }
            catch { /* best effort on filesystems without POSIX perms */ }
        }
        return key;
    }

    public bool IsEncrypted(string? value) =>
        !string.IsNullOrEmpty(value) && value.StartsWith(Prefix, StringComparison.Ordinal);

    public string EncryptSecret(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext) || IsEncrypted(plaintext)) return plaintext;
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(_masterKey, TagSize);
        aes.Encrypt(nonce, plainBytes, cipher, tag);

        var combined = new byte[NonceSize + TagSize + cipher.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, combined, NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, combined, NonceSize + TagSize, cipher.Length);
        return Prefix + Convert.ToBase64String(combined);
    }

    public string DecryptSecret(string value)
    {
        if (!IsEncrypted(value)) return value;
        var combined = Convert.FromBase64String(value[Prefix.Length..]);
        if (combined.Length < NonceSize + TagSize)
            throw new CryptographicException("Invalid encrypted secret payload.");

        var nonce = combined.AsSpan(0, NonceSize);
        var tag = combined.AsSpan(NonceSize, TagSize);
        var cipher = combined.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(_masterKey, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }

    public string CreateEncryptedBackup(string configJson, string passphrase)
    {
        if (string.IsNullOrWhiteSpace(passphrase) || passphrase.Length < 8)
            throw new ArgumentException("Passphrase must be at least 8 characters.");

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, KeySize);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plain = Encoding.UTF8.GetBytes(configJson);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);

        var payload = new byte[SaltSize + NonceSize + TagSize + cipher.Length];
        Buffer.BlockCopy(salt, 0, payload, 0, SaltSize);
        Buffer.BlockCopy(nonce, 0, payload, SaltSize, NonceSize);
        Buffer.BlockCopy(tag, 0, payload, SaltSize + NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, payload, SaltSize + NonceSize + TagSize, cipher.Length);
        return "backup:v1:" + Convert.ToBase64String(payload);
    }

    public string RestoreEncryptedBackup(string encryptedPayload, string passphrase)
    {
        const string backupPrefix = "backup:v1:";
        if (!encryptedPayload.StartsWith(backupPrefix, StringComparison.Ordinal))
            throw new CryptographicException("Invalid backup format.");

        var payload = Convert.FromBase64String(encryptedPayload[backupPrefix.Length..]);
        if (payload.Length < SaltSize + NonceSize + TagSize)
            throw new CryptographicException("Corrupted backup payload.");

        var salt = payload.AsSpan(0, SaltSize).ToArray();
        var nonce = payload.AsSpan(SaltSize, NonceSize);
        var tag = payload.AsSpan(SaltSize + NonceSize, TagSize);
        var cipher = payload.AsSpan(SaltSize + NonceSize + TagSize);

        var key = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, KeySize);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}
