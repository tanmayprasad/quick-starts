using System.Collections.Concurrent;

namespace QuickStarts.App;

/// <summary>Locks a client out for a while after too many bad secrets or tokens.</summary>
public sealed class Throttle(int maxFailures = 10, TimeSpan? lockout = null)
{
    private readonly TimeSpan _lockout = lockout ?? TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<string, (int Fails, DateTimeOffset Until)> _state = new();

    public bool IsLocked(string key) => _state.TryGetValue(key, out var s) && s.Until > DateTimeOffset.UtcNow;

    public void Fail(string key) => _state.AddOrUpdate(key,
        _ => (1, DateTimeOffset.MinValue),
        (_, s) =>
        {
            var n = s.Until > DateTimeOffset.MinValue && s.Until <= DateTimeOffset.UtcNow ? 1 : s.Fails + 1;
            return n >= maxFailures ? (0, DateTimeOffset.UtcNow + _lockout) : (n, DateTimeOffset.MinValue);
        });

    public void Success(string key) => _state.TryRemove(key, out _);
}
