using System.Collections.Concurrent;

namespace PhoneBox.Agent.Security;

/// <summary>
/// Sliding-window brute-force protector with temporary lockout per scope and client key.
/// </summary>
public sealed class BruteForceProtector
{
    private sealed class Bucket
    {
        public readonly List<DateTimeOffset> Failures = [];
        public DateTimeOffset? LockedUntil;
    }

    private readonly ConcurrentDictionary<string, Bucket> _buckets = new();

    public bool IsLockedOut(string scope, string key, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (!_buckets.TryGetValue($"{scope}:{key}", out var bucket)) return false;
        lock (bucket)
        {
            if (bucket.LockedUntil is { } until && until > DateTimeOffset.UtcNow)
            {
                remaining = until - DateTimeOffset.UtcNow;
                return true;
            }
            bucket.LockedUntil = null;
            return false;
        }
    }

    public bool RecordFailure(string scope, string key, int maxAttempts, TimeSpan window, TimeSpan lockoutDuration, out TimeSpan lockoutRemaining)
    {
        lockoutRemaining = TimeSpan.Zero;
        var bucket = _buckets.GetOrAdd($"{scope}:{key}", _ => new Bucket());
        var now = DateTimeOffset.UtcNow;
        lock (bucket)
        {
            bucket.Failures.RemoveAll(t => now - t > window);
            bucket.Failures.Add(now);
            if (bucket.Failures.Count >= maxAttempts)
            {
                bucket.LockedUntil = now + lockoutDuration;
                bucket.Failures.Clear();
                lockoutRemaining = lockoutDuration;
                return true;
            }
            return false;
        }
    }

    public void RecordSuccess(string scope, string key) =>
        _buckets.TryRemove($"{scope}:{key}", out _);
}
