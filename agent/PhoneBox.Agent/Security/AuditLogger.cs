using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PhoneBox.Agent.Security;

/// <summary>
/// Thread-safe JSONL audit and execution logger for accesses, widgets, commands, pairing, and security events.
/// </summary>
public sealed class AuditLogger
{
    private readonly string _logPath;
    private readonly object _lock = new();
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public AuditLogger(string configDir)
    {
        var logsDir = Path.Combine(configDir, "logs");
        Directory.CreateDirectory(logsDir);
        _logPath = Path.Combine(logsDir, "audit.jsonl");
    }

    public void Log(string category, string action, string actor, string? target, bool success, double? durationMs = null, string? details = null)
    {
        var entry = new AuditEntry(DateTimeOffset.UtcNow, category, action, actor, target, success, durationMs, details);
        var line = JsonSerializer.Serialize(entry, JsonOpts);
        lock (_lock)
        {
            File.AppendAllText(_logPath, line + Environment.NewLine, Encoding.UTF8);
        }
    }

    public void LogAccess(string method, string path, string actor, int statusCode, double durationMs) =>
        Log("access", $"{method} {path}", actor, path, statusCode < 400, Math.Round(durationMs, 2), $"status={statusCode}");

    public void LogWidgetExecution(string widgetId, string actor, bool success, double? durationMs = null, string? details = null) =>
        Log("widget", "execute", actor, widgetId, success, durationMs, details);

    public void LogCommandExecution(string widgetOrShortcutId, string commandSummary, bool success, double durationMs, string? details = null) =>
        Log("command", "run", "agent", widgetOrShortcutId, success, Math.Round(durationMs, 2),
            string.IsNullOrWhiteSpace(details) ? commandSummary : $"{commandSummary} | {details}");

    public List<AuditEntry> Query(string? category = null, int limit = 500)
    {
        limit = Math.Clamp(limit, 1, 10_000);
        string[] lines;
        lock (_lock)
        {
            if (!File.Exists(_logPath)) return [];
            lines = File.ReadAllLines(_logPath, Encoding.UTF8);
        }

        var result = new List<AuditEntry>();
        for (var i = lines.Length - 1; i >= 0 && result.Count < limit; i--)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            try
            {
                var entry = JsonSerializer.Deserialize<AuditEntry>(lines[i], JsonOpts);
                if (entry is null) continue;
                if (!string.IsNullOrWhiteSpace(category) &&
                    !entry.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
                    continue;
                result.Add(entry);
            }
            catch { /* skip malformed lines */ }
        }
        return result;
    }

    public string ExportJson(string? category = null, int limit = 5000) =>
        JsonSerializer.Serialize(Query(category, limit), new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });

    public string ExportCsv(string? category = null, int limit = 5000)
    {
        var entries = Query(category, limit);
        var sb = new StringBuilder();
        sb.AppendLine("timestamp,category,action,actor,target,success,duration_ms,details");
        foreach (var e in entries)
        {
            sb.Append(Csv(e.Timestamp.ToString("O", CultureInfo.InvariantCulture))).Append(',')
              .Append(Csv(e.Category)).Append(',')
              .Append(Csv(e.Action)).Append(',')
              .Append(Csv(e.Actor)).Append(',')
              .Append(Csv(e.Target ?? "")).Append(',')
              .Append(e.Success ? "true" : "false").Append(',')
              .Append(e.DurationMs?.ToString(CultureInfo.InvariantCulture) ?? "").Append(',')
              .AppendLine(Csv(e.Details ?? ""));
        }
        return sb.ToString();
    }

    private static string Csv(string v) =>
        $"\"{v.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ")}\"";
}
