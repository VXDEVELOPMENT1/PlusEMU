using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plus.Communication.Abstractions;

namespace Plus.HabboHotel.Users.Authentication;

/// <summary>Failed game logins allowed per visitor address within the window before it is blocked. 0 turns a value off.</summary>
public class LoginThrottleConfiguration
{
    public int MaxFailuresPerIp { get; set; } = 10;
    public int WindowMinutes { get; set; } = 5;
    public int BlockMinutes { get; set; } = 10;
}

/// <summary>Counts failed game logins per visitor address and blocks an address that fails too often.</summary>
public interface ILoginThrottle
{
    bool IsBlocked(ClientAddress? address);

    void RecordFailure(ClientAddress? address);
}

internal sealed class LoginThrottle : ILoginThrottle
{
    internal const int DefaultCapacity = 10_000;

    private readonly int _maxFailures;
    private readonly TimeSpan _window;
    private readonly TimeSpan _block;
    private readonly int _capacity;
    private readonly string _logins;
    private readonly TimeProvider _clock;
    private readonly ILogger<LoginThrottle> _logger;
    private readonly object _lock = new();
    private readonly Dictionary<IPAddress, Entry> _entries = new();

    public LoginThrottle(IOptions<LoginThrottleConfiguration> options, TimeProvider clock, ILogger<LoginThrottle> logger) : this(options, clock, logger, DefaultCapacity) { }

    /// <param name="logins">Names the blocked logins in the log.</param>
    internal LoginThrottle(IOptions<LoginThrottleConfiguration> options, TimeProvider clock, ILogger<LoginThrottle> logger, int capacity,
        string logins = "game logins")
    {
        _maxFailures = options.Value.MaxFailuresPerIp;
        _window = TimeSpan.FromMinutes(options.Value.WindowMinutes);
        _block = TimeSpan.FromMinutes(options.Value.BlockMinutes);
        _capacity = capacity;
        _logins = logins;
        _clock = clock;
        _logger = logger;
    }

    internal int TrackedAddresses
    {
        get
        {
            lock (_lock) {
                return _entries.Count;
            }
        }
    }

    private bool Enabled => _maxFailures > 0 && _window > TimeSpan.Zero && _block > TimeSpan.Zero;

    public bool IsBlocked(ClientAddress? address)
    {
        if (!Enabled || address is not { IsVisitor: true } visitor) {
            return false;
        }

        lock (_lock) {
            return _entries.TryGetValue(ConnectionAdmission.LimitKey(visitor.Address), out var entry) && entry.BlockedUntil > _clock.GetUtcNow();
        }
    }

    public void RecordFailure(ClientAddress? address)
    {
        if (!Enabled || address is not { IsVisitor: true } visitor) {
            return;
        }

        var now = _clock.GetUtcNow();
        var key = ConnectionAdmission.LimitKey(visitor.Address);

        lock (_lock) {
            if (!_entries.TryGetValue(key, out var entry)) {
                if (_entries.Count >= _capacity) {
                    RemoveExpired(now);
                }

                // A table full of live entries leaves new addresses uncounted rather than growing without bound.
                if (_entries.Count >= _capacity) {
                    return;
                }

                entry = new();
                _entries[key] = entry;
            }

            if (entry.BlockedUntil > now) {
                return;
            }

            entry.Failures.Enqueue(now);

            while (entry.Failures.Peek() <= now - _window) {
                entry.Failures.Dequeue();
            }

            if (entry.Failures.Count < _maxFailures) {
                return;
            }

            entry.Failures.Clear();
            entry.BlockedUntil = now + _block;
        }

        _logger.LogWarning("Blocked {Logins} from {Address} for {BlockMinutes} minutes after {Failures} failed logins", _logins, visitor.Address, _block.TotalMinutes, _maxFailures);
    }

    private void RemoveExpired(DateTimeOffset now)
    {
        foreach (var expired in _entries.Where(pair => pair.Value.BlockedUntil <= now && (pair.Value.Failures.Count == 0 || pair.Value.Failures.Last() <= now - _window))
                     .Select(pair => pair.Key).ToList()) {
            _entries.Remove(expired);
        }
    }

    private sealed class Entry
    {
        public Queue<DateTimeOffset> Failures { get; } = new();
        public DateTimeOffset BlockedUntil { get; set; } = DateTimeOffset.MinValue;
    }
}
