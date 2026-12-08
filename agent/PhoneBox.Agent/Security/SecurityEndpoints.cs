using System.Diagnostics;
using System.Text;

namespace PhoneBox.Agent.Security;

public static class SecurityEndpoints
{
    public static void UseProjetoTelaSecurity(this WebApplication app)
    {
        var auth = app.Services.GetRequiredService<AdminAuthService>();
        var audit = app.Services.GetRequiredService<AuditLogger>();

        app.Use(async (ctx, next) =>
        {
            var sw = Stopwatch.StartNew();
            var path = ctx.Request.Path.Value ?? "/";
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var isPhoneApp = ctx.Request.Headers.ContainsKey("X-PhoneBox-App");

            // Optional admin login gate (only active when AdminLoginEnabled == true)
            if (auth.IsLoginEnabled && !isPhoneApp && !IsPublicPath(path))
            {
                var cookie = ctx.Request.Cookies[AdminAuthService.SessionCookieName];
                if (!auth.ValidateSession(cookie, out _))
                {
                    sw.Stop();
                    audit.LogAccess(ctx.Request.Method, path, ip, 401, sw.Elapsed.TotalMilliseconds);
                    if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
                    {
                        ctx.Response.StatusCode = 401;
                        await ctx.Response.WriteAsJsonAsync(new { error = "Authentication required." });
                        return;
                    }
                    ctx.Response.Redirect("/login");
                    return;
                }
            }

            await next();
            sw.Stop();

            if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                audit.LogAccess(ctx.Request.Method, path, isPhoneApp ? $"phone:{ip}" : ip, ctx.Response.StatusCode, sw.Elapsed.TotalMilliseconds);
                if (path.StartsWith("/api/command/", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("/api/widget", StringComparison.OrdinalIgnoreCase))
                {
                    audit.LogWidgetExecution(path, isPhoneApp ? $"phone:{ip}" : ip, ctx.Response.StatusCode < 400, sw.Elapsed.TotalMilliseconds);
                }
            }
        });
    }

    public static void MapProjetoTelaSecurityEndpoints(this WebApplication app, string configDir)
    {
        var configFilePath = Path.Combine(configDir, "config.json");

        app.MapGet("/login", () => Results.Content(LoginPageHtml, "text/html; charset=utf-8"));

        app.MapGet("/api/security/auth/status", (HttpContext ctx, AdminAuthService auth) =>
        {
            var cfg = auth.GetConfigSnapshot();
            var authenticated = !auth.IsLoginEnabled || auth.ValidateSession(ctx.Request.Cookies[AdminAuthService.SessionCookieName], out _);
            return Results.Json(new
            {
                loginEnabled = auth.IsLoginEnabled,
                authenticated,
                username = cfg.AdminUsername,
                sessionIdleTimeoutMinutes = cfg.SessionIdleTimeoutMinutes,
                sessionAbsoluteTimeoutMinutes = cfg.SessionAbsoluteTimeoutMinutes
            });
        });

        app.MapPost("/api/security/auth/setup", (SetupAuthRequest req, HttpContext ctx, AdminAuthService auth) =>
        {
            var actor = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            var (ok, err) = auth.ConfigureAuth(req, actor);
            return ok ? Results.Json(new { ok = true }) : Results.BadRequest(new { error = err });
        });

        app.MapPost("/api/security/auth/login", (LoginRequest req, HttpContext ctx, AdminAuthService auth) =>
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            var (ok, token, err, status) = auth.Login(req.Username, req.Password, ip);
            if (!ok || token is null) return Results.Json(new { error = err }, statusCode: status);

            ctx.Response.Cookies.Append(AdminAuthService.SessionCookieName, token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = ctx.Request.IsHttps,
                Path = "/"
            });
            return Results.Json(new { ok = true });
        });

        app.MapPost("/api/security/auth/logout", (HttpContext ctx, AdminAuthService auth) =>
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            auth.Logout(ctx.Request.Cookies[AdminAuthService.SessionCookieName], ip);
            ctx.Response.Cookies.Delete(AdminAuthService.SessionCookieName);
            return Results.Json(new { ok = true });
        });

        // Trusted Devices
        app.MapGet("/api/security/devices", (AdminAuthService auth) =>
            Results.Json(auth.GetConfigSnapshot().TrustedDevices));

        app.MapPost("/api/security/devices/trust", (TrustDeviceRequest req, HttpContext ctx, AdminAuthService auth) =>
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            var dev = auth.TrustDevice(req.Name, req.Fingerprint, ip, ip);
            return Results.Json(dev);
        });

        app.MapPost("/api/security/devices/{id}/revoke", (string id, HttpContext ctx, AdminAuthService auth) =>
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            return auth.RevokeDevice(id, ip) ? Results.Json(new { ok = true }) : Results.NotFound(new { error = "Device not found." });
        });

        // Temporary PIN Pairing
        app.MapPost("/api/security/pairing/pin", (CreatePinRequest? req, HttpContext ctx, AdminAuthService auth) =>
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            var session = auth.CreateTemporaryPin(req?.DeviceName, req?.TtlSeconds, ip);
            return Results.Json(session);
        });

        app.MapPost("/api/security/pairing/verify", (VerifyPinRequest req, HttpContext ctx, AdminAuthService auth) =>
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            var (ok, device, err, status) = auth.VerifyTemporaryPin(req.Pin, req.DeviceName, req.Fingerprint, ip);
            return ok ? Results.Json(new { ok = true, device }) : Results.Json(new { error = err }, statusCode: status);
        });

        // Audit & Execution Logs + Export
        app.MapGet("/api/security/logs", (string? category, int? limit, AuditLogger audit) =>
            Results.Json(audit.Query(category, limit ?? 200)));

        app.MapGet("/api/security/logs/export", (string? format, string? category, int? limit, AuditLogger audit) =>
        {
            if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
            {
                var csv = audit.ExportCsv(category, limit ?? 5000);
                return Results.File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", "projeto-tela-audit-logs.csv");
            }
            var json = audit.ExportJson(category, limit ?? 5000);
            return Results.File(Encoding.UTF8.GetBytes(json), "application/json; charset=utf-8", "projeto-tela-audit-logs.json");
        });

        // Encrypted Config Backup & Restore
        app.MapPost("/api/security/backup/export", (BackupPassphraseRequest req, HttpContext ctx, SecretVault vault, AuditLogger audit) =>
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            if (!File.Exists(configFilePath))
                return Results.NotFound(new { error = "config.json not found." });
            try
            {
                var raw = File.ReadAllText(configFilePath, Encoding.UTF8);
                var encrypted = vault.CreateEncryptedBackup(raw, req.Passphrase);
                audit.Log("backup", "export", ip, configFilePath, true);
                return Results.Json(new { encryptedPayload = encrypted, createdAt = DateTimeOffset.UtcNow });
            }
            catch (Exception ex)
            {
                audit.Log("backup", "export", ip, configFilePath, false, details: ex.Message);
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        app.MapPost("/api/security/backup/restore", (RestoreBackupRequest req, HttpContext ctx, SecretVault vault, AuditLogger audit) =>
        {
            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "local";
            try
            {
                var restoredJson = vault.RestoreEncryptedBackup(req.EncryptedPayload, req.Passphrase);
                File.WriteAllText(configFilePath, restoredJson, Encoding.UTF8);
                audit.Log("backup", "restore", ip, configFilePath, true);
                return Results.Json(new { ok = true, message = "Configuration restored. Restart the agent to apply." });
            }
            catch (Exception ex)
            {
                audit.Log("backup", "restore", ip, configFilePath, false, details: ex.Message);
                return Results.BadRequest(new { error = "Failed to decrypt or restore backup: " + ex.Message });
            }
        });

        // Token/Credential Encryption Vault Helper
        app.MapPost("/api/security/vault/encrypt", (VaultEncryptRequest req, SecretVault vault) =>
            Results.Json(new { encrypted = vault.EncryptSecret(req.Plaintext) }));

        // Critical Files Integrity Check
        app.MapGet("/api/security/integrity", (HttpContext ctx, IntegrityChecker integrity) =>
            Results.Json(integrity.Verify(ctx.Connection.RemoteIpAddress?.ToString() ?? "local")));

        app.MapPost("/api/security/integrity/refresh", (HttpContext ctx, IntegrityChecker integrity) =>
            Results.Json(integrity.RefreshManifest(ctx.Connection.RemoteIpAddress?.ToString() ?? "local")));
    }

    private static bool IsPublicPath(string path) =>
        path.Equals("/login", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/api/security/auth/login", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/api/security/auth/status", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/api/security/pairing/verify", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/panel/", StringComparison.OrdinalIgnoreCase);

    private const string LoginPageHtml = """
        <!doctype html>
        <html lang="pt-BR">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width,initial-scale=1">
          <title>Projeto-Tela — Login Administrativo</title>
          <style>
            body { font-family: system-ui, sans-serif; background: #0f172a; color: #f8fafc; display: grid; place-items: center; min-height: 100vh; margin: 0; }
            .card { background: #1e293b; padding: 2rem; border-radius: 12px; width: 100%; max-width: 360px; box-shadow: 0 10px 30px rgba(0,0,0,.4); }
            h1 { margin: 0 0 1rem; font-size: 1.35rem; }
            label { display: block; font-size: .85rem; margin: .75rem 0 .25rem; color: #cbd5e1; }
            input { width: 100%; padding: .65rem; border-radius: 8px; border: 1px solid #334155; background: #0f172a; color: #fff; box-sizing: border-box; }
            button { margin-top: 1.25rem; width: 100%; padding: .75rem; border: 0; border-radius: 8px; background: #3b82f6; color: #fff; font-weight: 600; cursor: pointer; }
            #err { color: #f87171; font-size: .85rem; margin-top: .75rem; min-height: 1.2em; }
          </style>
        </head>
        <body>
          <form class="card" id="f">
            <h1>Projeto-Tela — Admin</h1>
            <label for="u">Usuário</label>
            <input id="u" autocomplete="username" required value="admin">
            <label for="p">Senha</label>
            <input id="p" type="password" autocomplete="current-password" required>
            <button type="submit">Entrar</button>
            <div id="err"></div>
          </form>
          <script>
            document.getElementById('f').addEventListener('submit', async (e) => {
              e.preventDefault();
              const err = document.getElementById('err');
              err.textContent = '';
              const res = await fetch('/api/security/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: document.getElementById('u').value, password: document.getElementById('p').value })
              });
              if (res.ok) { location.href = '/'; return; }
              const data = await res.json().catch(() => ({}));
              err.textContent = data.error || 'Falha na autenticação.';
            });
          </script>
        </body>
        </html>
        """;
}
