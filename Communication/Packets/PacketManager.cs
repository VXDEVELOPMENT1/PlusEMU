using Microsoft.Extensions.Logging;
using Plus.Communication.Abstractions;
using Plus.Communication.Attributes;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Camera;
using Plus.Communication.Packets.Incoming.Handshake;
using Plus.HabboHotel.GameClients;
using System.Diagnostics;
using System.Net;
using System.Reflection;

namespace Plus.Communication.Packets;

public sealed class PacketManager : IPacketManager, IDisposable
{
    private readonly ILogger<PacketManager> _logger;
    private readonly TimeProvider _clock;
    private readonly AddressLogThrottle _malformedWarnings;
    private readonly AddressLogThrottle _loginWarnings;

    private readonly Dictionary<uint, IPacketEvent> _incomingPackets = new();
    private readonly HashSet<Type> _handshakePackets = new();
    private readonly Dictionary<uint, IReadOnlyList<string>> _requiredPermissions = new();
    private readonly Dictionary<uint, string> _packetNames = new();

    private readonly bool _debuggerAttached = Debugger.IsAttached;
    private readonly CancellationTokenSource _cancellationTokenSource = new();

    public PacketManager(IEnumerable<IPacketEvent> incomingPackets, ILogger<PacketManager> logger, TimeProvider? clock = null)
    {
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
        _malformedWarnings = new(_clock);
        _loginWarnings = new(_clock);

        foreach (var packet in incomingPackets) {
            var field = typeof(ClientPacketHeader).GetField(packet.GetType().Name, BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);

            if (field == null) {
                _logger.LogWarning("No incoming header defined for {packet}", packet.GetType().Name);
                continue;
            }

            var header = field.GetRawConstantValue() is uint id ? id : throw new InvalidOperationException($"{nameof(ClientPacketHeader)}.{field.Name} is not a packet ID constant.");
            _incomingPackets.Add(header, packet);
            _packetNames.Add(header, packet.GetType().Name);

            if (packet.GetType().GetCustomAttribute<RequiresPermissionAttribute>() is { } requirement) {
                _requiredPermissions.Add(header, requirement.Permissions);
            }

            if (packet.GetType().GetCustomAttribute<NoAuthenticationRequiredAttribute>() != null) {
                _handshakePackets.Add(packet.GetType());
            }
        }
    }

    internal bool IsRegistered(uint header) => _incomingPackets.ContainsKey(header);

    public async Task TryExecutePacket(GameClient session, uint messageId, IIncomingPacket packet)
    {
        if (!_incomingPackets.TryGetValue(messageId, out var pak)) {
            if (Debugger.IsAttached) {
                _logger.LogDebug("Unhandled Packet: " + messageId);
            }

            return;
        }

        if (Debugger.IsAttached) {
            if (_packetNames.ContainsKey(messageId)) {
                _logger.LogDebug("Handled Packet: [" + messageId + "] " + _packetNames[messageId]);
            }
            else {
                _logger.LogDebug("Handled Packet: [" + messageId + "] UnnamedPacketEvent");
            }
        }

        if (!_handshakePackets.Contains(pak.GetType()) && session.GetHabbo() == null) {
            if (_loginWarnings.ShouldLog(session.RemoteAddress?.Address ?? IPAddress.None)) {
                _logger.LogDebug("Session {Session} tried execute packet {MessageId} but didn't handshake yet.", session.Id, messageId);
            }

            return;
        }

        if (_requiredPermissions.TryGetValue(messageId, out var required) &&
            (session.GetHabbo() is not { } habbo || required.Any(key => !habbo.Access.Can(key)))) {
            return;
        }

        await ExecutePacketAsync(session, packet, pak);
    }

    private async Task ExecutePacketAsync(GameClient session, IIncomingPacket packet, IPacketEvent pak)
    {
        if (_cancellationTokenSource.IsCancellationRequested) {
            return;
        }

        Task task;

        try {
            task = pak.Parse(session, packet);
        }
        // The packet reader throws these when a packet ends before the fields a handler reads.
        // Only a connection that has not logged in is closed for it.
        catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException or EndOfStreamException) {
            if (_malformedWarnings.ShouldLog(session.RemoteAddress?.Address ?? IPAddress.None)) {
                _logger.LogWarning("Malformed packet {packetId} for session {session} @ Habbo {username} from {address}: {message}",
                    pak.GetType().Name, session.Id, session.GetHabbo()?.Username ?? string.Empty, session.RemoteAddress?.Address, e.Message);
                _logger.LogDebug(e, "Malformed packet {packetId} for session {session}", pak.GetType().Name, session.Id);
            }

            if (session.GetHabbo() == null) {
                session.Disconnect();
            }

            return;
        }

        var timeout = pak switch
        {
            RenderRoomEvent or RenderRoomThumbnailEvent => TimeSpan.FromSeconds(30),
            _ when _debuggerAttached => TimeSpan.FromMinutes(30),
            SSOTicketEvent => TimeSpan.FromSeconds(10),
            _ => TimeSpan.FromSeconds(5)
        };
        await task.WaitAsync(timeout, _clock, _cancellationTokenSource.Token).ContinueWith(t =>
        {
            if (t.IsFaulted && t.Exception != null) {
                foreach (var e in t.Exception.Flatten().InnerExceptions) {
                    _logger.LogError("Error handling packet {packetId} for session {session} @ Habbo  {username}: {message} {stacktrace}", pak.GetType().Name, session.Id, session.GetHabbo()?.Username ?? string.Empty, e.Message, e.StackTrace);
                    session.Disconnect();
                }
            }
        });
    }

    public void Dispose()
    {
        _cancellationTokenSource.Cancel();
        _incomingPackets.Clear();
        _handshakePackets.Clear();
        _packetNames.Clear();
        _requiredPermissions.Clear();
    }
}
