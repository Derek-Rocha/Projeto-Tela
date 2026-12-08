using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;

namespace PhoneBox.Agent.Security;

/// <summary>
/// Manages optional admin login (BCrypt), session timeouts, trusted devices, and temporary PIN pairing.
/// </summary>
public sealed class AdminAuthService
{
    public const string SessionCookieName = "ProjetoTela.Session";

    private sealed class AdminSession
    {
        public required string Token { get; init; }
        public required string Username { get; init; }
        public required string Ip { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset LastActivityAt { get; set; }
    }

    private readonly string _configPath;
    private readonly object _cfgLock = new();
    private readonly ConcurrentDictionary<string, AdminSession> _sessions = new();
    private readonly ConcurrentDictionary<string, PinPairingSession> _activePins = new();
    private readonly BruteForceProtector _bruteForce;
    private readonly AuditLogger _audit;
    private SecurityConfig _config;

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public AdminAuthService(string configDir, BruteForceProtector bruteForce, AuditLogger audit)
    {
        Directory.CreateDirectory(configDir);
        _configPath = Path.Combine(configDir, "security.json");
        _bruteForce = bruteForce;
        _audit = audit;
        _config = LoadConfig();
    }

    public string ConfigPath => _configPath;

    public SecurityConfig GetConfigSnapshot()
    {
        lock (_cfgLock)
        {
            return new SecurityConfig
            {
                AdminLoginEnabled = _config.AdminLoginEnabled,
                AdminUsername = _config.AdminUsername,
                AdminPasswordHash = _config.AdminPasswordHash,
                SessionIdleTimeoutMinutes = _config.SessionIdleTimeoutMinutes,
                SessionAbsoluteTimeoutMinutes = _config.SessionAbsoluteTimeoutMinutes,
                BruteForceMaxAttempts = _config.BruteForceMaxAttempts,
                BruteForceWindowMinutes = _config.BruteForceWindowMinutes,
                BruteForceLockoutMinutes = _config.BruteForceLockoutMinutes,
                TrustedDevices = [.. _config.TrustedDevices]
            };
        }
    }

    public bool IsLoginEnabled
    {
        get { lock (_cfgLock) return _config.AdminLoginEnabled && !string.IsNullOrWhiteSpace(_config.AdminPasswordHash); }
    }

    public (bool Ok, string? Error) ConfigureAuth(SetupAuthRequest req, string actor)
    {
        lock (_cfgLock)
        {
            if (req.Enabled)
            {
                var username = string.IsNullOrWhiteSpace(req.Username) ? _config.AdminUsername : req.Username.Trim();
                if (string.IsNullOrWhiteSpace(req.Password) && string.IsNullOrWhiteSpace(_config.AdminPasswordHash))
                    return (false, "A password of at least 8 characters is required to enable login.");
                if (!string.IsNullOrWhiteSpace(req.Password))
                {
                    if (req.Password.Length < 8)
                        return (false, "Password must be at least 8 characters.");
                    _config.AdminPasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password, workFactor: 12);
                }
                _config.AdminUsername = username;
                _config.AdminLoginEnabled = true;
            }
            else
            {
                _config.AdminLoginEnabled = false;
                _sessions.Clear();
            }

            if (req.SessionIdleTimeoutMinutes is > 0 and <= 1440)
                _config.SessionIdleTimeoutMinutes = req.SessionIdleTimeoutMinutes.Value;
            if (req.SessionAbsoluteTimeoutMinutes is > 0 and <= 10080)
                _config.SessionAbsoluteTimeoutMinutes = req.SessionAbsoluteTimeoutMinutes.Value;

            SaveConfigLocked();
        }

        _audit.Log("auth", req.Enabled ? "enable_login" : "disable_login", actor, "admin_auth", true);
        return (true, null);
    }

    public (bool Ok, string? Token, string? Error, int StatusCode) Login(string username, string password, string ip)
    {
        var cfg = GetConfigSnapshot();
        if (!cfg.AdminLoginEnabled || string.IsNullOrWhiteSpace(cfg.AdminPasswordHash))
            return (false, null, "Admin login is not enabled.", 400);

        if (_bruteForce.IsLockedOut("login", ip, out var remaining))
        {
            _audit.Log("auth", "login_blocked", ip, username, false, details: $"lockout_remaining_s={(int)remaining.TotalSeconds}");
            return (false, null, $"Too many failed attempts. Try again in {(int)Math.Ceiling(remaining.TotalSeconds)}s.", 429);
        }

        var userMatch = string.Equals(username.Trim(), cfg.AdminUsername, StringComparison.OrdinalIgnoreCase);
        var passMatch = BCrypt.Net.BCrypt.Verify(password ?? "", cfg.AdminPasswordHash);

        if (!userMatch || !passMatch)
        {
            var locked = _bruteForce.RecordFailure(
                "login",
                ip,
                cfg.BruteForceMaxAttempts,
                TimeSpan.FromMinutes(cfg.BruteForceWindowMinutes),
                TimeSpan.FromMinutes(cfg.BruteForceLockoutMinutes),
                out var lockSpan);
            _audit.Log("auth", "login_failed", ip, username, false, details: locked ? $"locked_for_s={(int)lockSpan.TotalSeconds}" : null);
            return (false, null, locked
                ? $"Too many failed attempts. Locked for {(int)lockSpan.TotalMinutes} minutes."
                : "Invalid username or password.", locked ? 429 : 401);
        }

        _bruteForce.RecordSuccess("login", ip);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var now = DateTimeOffset.UtcNow;
        _sessions[token] = new AdminSession
        {
            Token = token,
            Username = cfg.AdminUsername,
            Ip = ip,
            CreatedAt = now,
            LastActivityAt = now
        };
        _audit.Log("auth", "login_success", ip, cfg.AdminUsername, true);
        return (true, token, null, 200);
    }

    public bool ValidateSession(string? token, out string? username)
    {
        username = null;
        if (string.IsNullOrWhiteSpace(token) || !_sessions.TryGetValue(token, out var session))
            return false;

        var cfg = GetConfigSnapshot();
        var now = DateTimeOffset.UtcNow;
        if (now - session.LastActivityAt > TimeSpan.FromMinutes(cfg.SessionIdleTimeoutMinutes) ||
            now - session.CreatedAt > TimeSpan.FromMinutes(cfg.SessionAbsoluteTimeoutMinutes))
        {
            _sessions.TryRemove(token, out _);
            _audit.Log("auth", "session_expired", session.Ip, session.Username, true);
            return false;
        }

        session.LastActivityAt = now;
        username = session.Username;
        return true;
    }

    public void Logout(string? token, string actor)
    {
        if (!string.IsNullOrWhiteSpace(token) && _sessions.TryRemove(token, out var session))
            _audit.Log("auth", "logout", actor, session.Username, true);
    }

    public TrustedDevice TrustDevice(string name, string? fingerprint, string ip, string actor)
    {
        var now = DateTimeOffset.UtcNow;
        var device = new TrustedDevice
        {
            Id = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant(),
            Name = string.IsNullOrWhiteSpace(name) ? "Unnamed Device" : name.Trim(),
            Fingerprint = string.IsNullOrWhiteSpace(fingerprint)
                ? Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant()
                : fingerprint.Trim(),
            LastIp = ip,
            CreatedAt = now,
            LastSeenAt = now,
            Revoked = false
        };

        lock (_cfgLock)
        {
            _config.TrustedDevices.Add(device);
            SaveConfigLocked();
        }

        _audit.Log("device", "trust", actor, device.Id, true, details: $"name={device.Name}");
        return device;
    }

    public bool RevokeDevice(string id, string actor)
    {
        lock (_cfgLock)
        {
            var dev = _config.TrustedDevices.FirstOrDefault(d => d.Id == id);
            if (dev is null) return false;
            dev.Revoked = true;
            SaveConfigLocked();
        }
        _audit.Log("device", "revoke", actor, id, true);
        return true;
    }

    public PinPairingSession CreateTemporaryPin(string? deviceName, int? ttlSeconds, string actor)
    {
        PruneExpiredPins();
        var pin = RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString();
        var now = DateTimeOffset.UtcNow;
        var ttl = Math.Clamp(ttlSeconds ?? 300, 30, 900);
        var session = new PinPairingSession(pin, string.IsNullOrWhiteSpace(deviceName) ? "Mobile Device" : deviceName.Trim(), now, now.AddSeconds(ttl));
        _activePins[pin] = session;
        _audit.Log("pairing", "pin_created", actor, session.DeviceName, true, details: $"ttl_s={ttl}");
        return session;
    }

    public (bool Ok, TrustedDevice? Device, string? Error, int StatusCode) VerifyTemporaryPin(string pin, string? deviceName, string? fingerprint, string ip)
    {
        var cfg = GetConfigSnapshot();
        if (_bruteForce.IsLockedOut("pin", ip, out var remaining))
        {
            _audit.Log("pairing", "pin_blocked", ip, null, false, details: $"lockout_remaining_s={(int)remaining.TotalSeconds}");
            return (false, null, $"Too many invalid PIN attempts. Try again in {(int)Math.Ceiling(remaining.TotalSeconds)}s.", 429);
        }

        PruneExpiredPins();
        if (string.IsNullOrWhiteSpace(pin) || !_activePins.TryRemove(pin.Trim(), out var session) || session.ExpiresAt < DateTimeOffset.UtcNow)
        {
            var locked = _bruteForce.RecordFailure(
                "pin",
                ip,
                cfg.BruteForceMaxAttempts,
                TimeSpan.FromMinutes(cfg.BruteForceWindowMinutes),
                TimeSpan.FromMinutes(cfg.BruteForceLockoutMinutes),
                out _);
            _audit.Log("pairing", "pin_failed", ip, null, false);
            return (false, null, locked ? "Too many invalid PIN attempts." : "Invalid or expired PIN.", locked ? 429 : 401);
        }

        _bruteForce.RecordSuccess("pin", ip);
        var device = TrustDevice(string.IsNullOrWhiteSpace(deviceName) ? session.DeviceName : deviceName, fingerprint, ip, ip);
        _audit.Log("pairing", "pin_verified", ip, device.Id, true, details: $"name={device.Name}");
        return (true, device, null, 200);
    }

    private void PruneExpiredPins()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var kv in _activePins)
            if (kv.Value.ExpiresAt < now) _activePins.TryRemove(kv.Key, out _);
    }

    private SecurityConfig LoadConfig()
    {
        if (!File.Exists(_configPath)) return new SecurityConfig();
        try
        {
            return JsonSerializer.Deserialize<SecurityConfig>(File.ReadAllText(_configPath), JsonOpts) ?? new SecurityConfig();
        }
        catch
        {
            return new SecurityConfig();
        }
    }

    private void SaveConfigLocked()
    {
        File.WriteAllText(_configPath, JsonSerializer.Serialize(_config, JsonOpts));
    }
}
