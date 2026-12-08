using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// Provedor nativo de cotas do Gemini CLI / conta Google.
/// Lê somente fontes locais oficiais do Gemini CLI (~/.gemini/usage.json).
/// Nunca inventa números: se não houver dados oficiais disponíveis, retorna "sem dados".
/// </summary>
public sealed partial class QuotaMonitor
{
    private volatile QuotaProvider? _gemini;

    internal bool IsGeminiEnabled() => config is null || config.Get().ShowGeminiQuota();
    internal bool IsMuseEnabled() => config is not null && config.Get().ShowMuseQuota();

    internal QuotaProvider? GeminiSnapshot(long now, QuotaProvider? external)
    {
        var selected = CodexBar.Select(_gemini, external, now);
        if (selected is not null) return selected;
        if (!IsGeminiEnabled()) return null;

        return new QuotaProvider(
            Id: "gemini",
            Name: "Gemini",
            Plan: "Gemini CLI",
            Limits: [],
            Extra: null,
            UpdatedAt: now,
            Error: "sem dados — faça login no Gemini CLI ou conecte o provedor oficial",
            Source: "gemini-local");
    }

    internal QuotaProvider? MuseSnapshot(long now)
    {
        if (!IsMuseEnabled()) return null;
        return new QuotaProvider(
            Id: "muse",
            Name: "Muse",
            Plan: "manual / sem API oficial",
            Limits: [],
            Extra: "manual / sem API oficial",
            UpdatedAt: now,
            Error: "sem dados — Muse não possui API oficial de cota/uso",
            Source: "manual");
    }

    internal async Task<bool> RefreshGemini(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        try
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var usagePath = Path.Combine(home, ".gemini", "usage.json");
            if (File.Exists(usagePath))
            {
                var json = await File.ReadAllTextAsync(usagePath, ct);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var limits = new List<QuotaLimit>();

                if (root.TryGetProperty("dailyPercent", out var daily) && daily.TryGetDouble(out var dPct))
                    limits.Add(new QuotaLimit("Diário (5h/dia)", Math.Clamp(dPct, 0, 100), null, 18000, dPct >= 90 ? "critical" : dPct >= 75 ? "warn" : "normal"));
                if (root.TryGetProperty("weeklyPercent", out var weekly) && weekly.TryGetDouble(out var wPct))
                    limits.Add(new QuotaLimit("Semanal", Math.Clamp(wPct, 0, 100), null, 604800, wPct >= 90 ? "critical" : wPct >= 75 ? "warn" : "normal"));

                if (limits.Count > 0)
                {
                    var plan = root.TryGetProperty("plan", out var p) ? p.GetString() ?? "Gemini CLI" : "Gemini CLI";
                    _gemini = new QuotaProvider("gemini", "Gemini", plan, limits, null, now, null, Source: "gemini-cli");
                    return true;
                }
            }

            var todayReqs = CountTodayGeminiLogs(Path.Combine(home, ".gemini", "tmp"));
            var extra = todayReqs > 0 ? $"{todayReqs} reqs hoje (logs.json)" : null;

            _gemini = new QuotaProvider(
                Id: "gemini",
                Name: "Gemini",
                Plan: "Gemini CLI",
                Limits: [],
                Extra: extra,
                UpdatedAt: now,
                Error: "sem dados — Gemini CLI não exporta cota em disco",
                Source: "gemini-local");
            return false;
        }
        catch (Exception ex)
        {
            log.LogDebug("gemini quota: {Msg}", ex.Message);
            return false;
        }
    }

    private static int CountTodayGeminiLogs(string tmpDir)
    {
        if (!Directory.Exists(tmpDir)) return 0;
        var todayUtc = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(tmpDir, "logs.json", SearchOption.AllDirectories))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                if (doc.RootElement.ValueKind != JsonValueKind.Array) continue;
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    if (item.TryGetProperty("timestamp", out var ts) &&
                        ts.GetString()?.StartsWith(todayUtc, StringComparison.Ordinal) == true)
                    {
                        count++;
                    }
                }
            }
            catch { /* ignora arquivo malformado */ }
        }
        return count;
    }
}
