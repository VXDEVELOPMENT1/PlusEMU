using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;

namespace Plus.Communication.Abstractions;

/// <summary>
/// Finds the visitor address of a game connection and limits the open connections per address.
/// </summary>
public sealed class ConnectionAdmission
{
    private static readonly IPAddress[] LoopbackProxies = [IPAddress.Loopback, IPAddress.IPv6Loopback];

    private readonly HashSet<IPAddress> _trustedProxies;
    private readonly int _maxConnectionsPerAddress;
    private readonly ILogger _logger;
    private readonly object _lock = new();
    private readonly Dictionary<IPAddress, int> _connections = new();
    private readonly AddressLogThrottle _refusalLog;

    public ConnectionAdmission(IGameServerOptions options, TimeProvider clock, ILogger logger)
    {
        _refusalLog = new(clock);
        _logger = logger;
        _maxConnectionsPerAddress = options.MaxConnectionsPerIp;
        _trustedProxies = new(options.TrustedProxies == null ? LoopbackProxies : ParseTrustedProxies(options.TrustedProxies));
    }

    /// <summary>
    /// A trusted proxy names its visitor in X-Real-IP, or appends it as the last X-Forwarded-For entry. Earlier entries
    /// come from the client and are never used. Headers from any other peer are ignored.
    /// </summary>
    public ClientAddress Resolve(IPAddress peer, IEnumerable<(string Name, string Value)> headers)
    {
        peer = Normalize(peer);

        if (!_trustedProxies.Contains(peer)) {
            return new(peer, true);
        }

        string? realIp = null;
        string? forwardedFor = null;

        foreach (var (name, value) in headers) {
            if (name.Equals("X-Real-IP", StringComparison.OrdinalIgnoreCase)) {
                realIp = value;
            }
            else if (name.Equals("X-Forwarded-For", StringComparison.OrdinalIgnoreCase)) {
                forwardedFor = value;
            }
        }

        var visitor = ParseVisitor(realIp) ?? ParseVisitor(forwardedFor?[(forwardedFor.LastIndexOf(',') + 1)..]);

        return visitor == null ? new(peer, false) : new(visitor, true);
    }

    /// <summary>A lease to dispose when the connection closes, or null when the address already has its limit.</summary>
    public IDisposable? TryAdmit(ClientAddress address)
    {
        if (!address.IsVisitor || _maxConnectionsPerAddress <= 0) {
            return NoLease.Instance;
        }

        var key = LimitKey(address.Address);

        lock (_lock) {
            var open = _connections.GetValueOrDefault(key);

            if (open < _maxConnectionsPerAddress) {
                _connections[key] = open + 1;

                return new Lease(this, key);
            }

            if (!_refusalLog.ShouldLog(key)) {
                return null;
            }
        }

        _logger.LogWarning("Refused a game connection from {Address}: it already has {Limit} open connections", address.Address, _maxConnectionsPerAddress);

        return null;
    }

    private void Release(IPAddress address)
    {
        lock (_lock) {
            var open = _connections.GetValueOrDefault(address) - 1;

            if (open > 0) {
                _connections[address] = open;
            }
            else {
                _connections.Remove(address);
            }
        }
    }

    private IEnumerable<IPAddress> ParseTrustedProxies(IEnumerable<string> configured)
    {
        foreach (var entry in configured) {
            if (IPAddress.TryParse(entry.Trim(), out var address)) {
                yield return Normalize(address);
            }
            else {
                _logger.LogError("Ignored trusted proxy {Entry}: it is not an IP address", entry);
            }
        }
    }

    /// <summary>
    /// Accepts an address with an optional port, as "203.0.113.7:80" or "[2001:db8::5]:443". A loopback or unspecified
    /// address names another local hop, not a visitor.
    /// </summary>
    private static IPAddress? ParseVisitor(string? value)
    {
        var text = value.AsSpan().Trim();

        if (text.StartsWith("[")) {
            var end = text.IndexOf(']');

            if (end < 0) {
                return null;
            }

            text = text[1..end];
        }
        else if (text.Count(':') == 1) {
            text = text[..text.IndexOf(':')];
        }

        var address = ParseAddress(text);

        return address == null || IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) ? null : address;
    }

    /// <summary>Parses a plain address as one value, so every way of writing it, IPv4-mapped included, gives the same value.</summary>
    internal static IPAddress? ParseAddress(ReadOnlySpan<char> text)
    {
        if (!IPAddress.TryParse(text, out var address)) {
            return null;
        }

        // IPAddress also parses shorthands such as "1234" or "127.1", and reads "010" as octal. No proxy or ban writes either.
        if (address.AddressFamily == AddressFamily.InterNetwork && (text.Count('.') != 3 || text.ToString().Split('.').Any(part => part is ['0', _, ..]))) {
            return null;
        }

        return Normalize(address);
    }

    private static IPAddress Normalize(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) {
            return address.MapToIPv4();
        }

        // A scope id would make one address count as many.
        return address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0 ? new IPAddress(address.GetAddressBytes()) : address;
    }

    /// <summary>
    /// The key that per-address limits count by. An IPv6 client usually gets a whole /64 network and can pick a new
    /// address in it for each connection, so an IPv6 address counts as its /64. An IPv4 address counts as itself.
    /// </summary>
    internal static IPAddress LimitKey(IPAddress address)
    {
        address = Normalize(address);

        if (address.AddressFamily != AddressFamily.InterNetworkV6) {
            return address;
        }

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();

        return new IPAddress(bytes);
    }

    private sealed class Lease(ConnectionAdmission admission, IPAddress address) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0) {
                admission.Release(address);
            }
        }
    }

    private sealed class NoLease : IDisposable
    {
        public static NoLease Instance { get; } = new();

        public void Dispose() { }
    }
}
