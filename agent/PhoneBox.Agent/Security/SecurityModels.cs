using System.Text.Json.Serialization;

namespace PhoneBox.Agent.Security;

public sealed class SecurityConfig
{
    public bool AdminLoginEnabled { get; set; }
    public string AdminUsername { get; set; } = "admin";
    public string? AdminPasswordHash { get; set; }
    public int SessionIdleTimeoutMinutes { get; set; } = 30;
    public int SessionAbsoluteTimeoutMinutes { get; set; } = 480;
    public int BruteForceMaxAttempts { get; set; } = 5;
    public int BruteForceWindowMinutes { get; set; } = 10;
    public int BruteForceLockoutMinutes { get; set; } = 15;
    public List<TrustedDevice> TrustedDevices { get; set; } = [];
}

public sealed class TrustedDevice
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string LastIp { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public bool Revoked { get; set; }
}

public sealed record PinPairingSession(
    string Pin,
    string DeviceName,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt);

public sealed record AuditEntry(
    DateTimeOffset Timestamp,
    string Category,
    string Action,
    string Actor,
    string? Target,
    bool Success,
    double? DurationMs = null,
    string? Details = null);

public sealed record IntegrityFileResult(
    string Path,
    string Status,
    string? ExpectedSha256,
    string? ActualSha256);

public sealed record IntegrityReport(
    DateTimeOffset CheckedAt,
    bool AllValid,
    List<IntegrityFileResult> Files);

public sealed record SetupAuthRequest(
    bool Enabled,
    string? Username,
    string? Password,
    int? SessionIdleTimeoutMinutes,
    int? SessionAbsoluteTimeoutMinutes);

public sealed record LoginRequest(string Username, string Password);

public sealed record TrustDeviceRequest(string Name, string? Fingerprint);

public sealed record CreatePinRequest(string? DeviceName, int? TtlSeconds);

public sealed record VerifyPinRequest(string Pin, string? DeviceName, string? Fingerprint);

public sealed record BackupPassphraseRequest(string Passphrase);

public sealed record RestoreBackupRequest(string Passphrase, string EncryptedPayload);

public sealed record VaultEncryptRequest(string Plaintext);
