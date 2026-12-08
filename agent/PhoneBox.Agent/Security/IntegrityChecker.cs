using System.Security.Cryptography;
using System.Text.Json;

namespace PhoneBox.Agent.Security;

/// <summary>
/// Computes and verifies SHA-256 integrity hashes for critical agent and configuration files.
/// </summary>
public sealed class IntegrityChecker
{
    private readonly string _manifestPath;
    private readonly string[] _criticalFiles;
    private readonly AuditLogger _audit;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public IntegrityChecker(string configDir, string[] criticalFiles, AuditLogger audit)
    {
        _manifestPath = Path.Combine(configDir, "integrity.manifest.json");
        _criticalFiles = criticalFiles;
        _audit = audit;
    }

    public IntegrityReport RefreshManifest(string actor = "system")
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var results = new List<IntegrityFileResult>();

        foreach (var path in _criticalFiles)
        {
            if (!File.Exists(path))
            {
                results.Add(new IntegrityFileResult(path, "missing", null, null));
                continue;
            }
            var hash = ComputeSha256(path);
            map[path] = hash;
            results.Add(new IntegrityFileResult(path, "recorded", hash, hash));
        }

        File.WriteAllText(_manifestPath, JsonSerializer.Serialize(map, JsonOpts));
        _audit.Log("integrity", "manifest_refreshed", actor, _manifestPath, true, details: $"files={map.Count}");
        return new IntegrityReport(DateTimeOffset.UtcNow, true, results);
    }

    public IntegrityReport Verify(string actor = "system")
    {
        if (!File.Exists(_manifestPath))
            return RefreshManifest(actor);

        Dictionary<string, string>? expected;
        try
        {
            expected = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_manifestPath), JsonOpts);
        }
        catch
        {
            expected = null;
        }

        if (expected is null)
            return RefreshManifest(actor);

        var results = new List<IntegrityFileResult>();
        var allValid = true;

        foreach (var path in _criticalFiles)
        {
            expected.TryGetValue(path, out var expHash);
            if (!File.Exists(path))
            {
                if (expHash is not null) allValid = false;
                results.Add(new IntegrityFileResult(path, expHash is null ? "absent" : "missing", expHash, null));
                continue;
            }

            var actual = ComputeSha256(path);
            if (expHash is null)
            {
                results.Add(new IntegrityFileResult(path, "untracked", null, actual));
            }
            else if (string.Equals(expHash, actual, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new IntegrityFileResult(path, "ok", expHash, actual));
            }
            else
            {
                allValid = false;
                results.Add(new IntegrityFileResult(path, "modified", expHash, actual));
            }
        }

        _audit.Log("integrity", "verify", actor, _manifestPath, allValid, details: $"all_valid={allValid}");
        return new IntegrityReport(DateTimeOffset.UtcNow, allValid, results);
    }

    private static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
