using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetCoreServer;
using Plus.Communication.Abstractions;

namespace Plus.HabboHotel.GameClients;

public class WsSessionProxy : WsSession
{
    internal const byte PongOpcode = WebSocket.WS_FIN | WebSocket.WS_PONG;
    internal const int MaxControlPayload = 125;

    private static readonly FieldInfo? WebSocketField = typeof(WsSession).GetField("WebSocket", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? SendLockField = typeof(WebSocket).GetField("WsSendLock", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? FrameBufferField = typeof(WebSocket).GetField("WsReceiveFrameBuffer", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? MessageBufferField = typeof(WebSocket).GetField("WsReceiveFinalBuffer", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly IDisposable Disconnected = new ClosedLease();

    private readonly GameClient _client;
    private readonly ILogger _logger;
    private readonly ConnectionAdmission? _admission;
    private readonly TimeProvider _clock;
    private readonly NetCoreServer.Buffer? _frameBuffer;
    private readonly NetCoreServer.Buffer? _messageBuffer;
    private IDisposable? _connectionSlot;
    private IPAddress? _peer;
    private bool _refused;

    public WsSessionProxy(WsServer server, GameClient client, ILogger? logger = null, ConnectionAdmission? admission = null, TimeProvider? clock = null) : base(server)
    {
        _client = client;
        _logger = logger ?? NullLogger.Instance;
        _admission = admission;
        _clock = clock ?? TimeProvider.System;
        SendLock = ResolveSendLock(this) ?? new object();
        var webSocket = WebSocketField?.GetValue(this);
        _frameBuffer = webSocket == null ? null : FrameBufferField?.GetValue(webSocket) as NetCoreServer.Buffer;
        _messageBuffer = webSocket == null ? null : MessageBufferField?.GetValue(webSocket) as NetCoreServer.Buffer;
        OptionReceiveBufferLimit = GameClient.ReceiveBufferLimit;
        OptionSendBufferLimit = GameClient.SendBufferLimit;
        _client.Id = Id;
        _client.SendCallback = args =>
        {
            if (!Socket.Connected) {
                return false;
            }

            var buffer = args.MemoryBuffer.ToArray();
            SendBinaryAsync(buffer, 0, buffer.Length);

            // The WebSocket queue owns a copy; no SocketAsyncEventArgs operation is pending.
            return false;
        };
        _client.DisconnectRequested = () => Disconnect();
    }

    /// <summary>The library's lock around its shared frame send buffer; every frame this session writes takes it.</summary>
    internal object SendLock { get; }

    /// <summary>A peer that is not a trusted proxy is the visitor, so it takes its slot here, before it sends anything.</summary>
    protected override void OnConnecting()
    {
        _peer = (Socket.RemoteEndPoint as IPEndPoint)?.Address;

        if (_admission != null && _peer != null && _admission.Resolve(_peer, []) is { IsVisitor: true } address) {
            _client.RemoteAddress = address;
            _connectionSlot = _admission.TryAdmit(address);
            _refused = _connectionSlot == null;
        }

        _client.StartLoginDeadline(_clock);
    }

    // The session can only close once it is connected, so the refusal waits until here.
    protected override void OnConnected()
    {
        if (_refused) {
            Disconnect();
        }
    }

    /// <summary>
    /// A trusted proxy names its visitor in the upgrade request. Over the per-IP limit the connection closes here,
    /// before the upgrade, so it never reaches a login.
    /// </summary>
    public override bool OnWsConnecting(HttpRequest request, HttpResponse response)
    {
        if (_refused) {
            Disconnect();

            return false;
        }

        if (_admission == null || Volatile.Read(ref _connectionSlot) != null) {
            return true;
        }

        if (Socket.RemoteEndPoint is not IPEndPoint peer) {
            Disconnect();

            return false;
        }

        var address = _admission.Resolve(peer.Address, Enumerable.Range(0, (int)request.Headers).Select(index => request.Header(index)));
        _client.RemoteAddress = address;

        if (_admission.TryAdmit(address) is not { } slot) {
            Disconnect();

            return false;
        }

        // A disconnect that ran first, or a second upgrade request, keeps the slot count unchanged.
        if (Interlocked.CompareExchange(ref _connectionSlot, slot, null) != null) {
            slot.Dispose();
        }

        return true;
    }

    protected override void OnDisconnected()
    {
        Interlocked.Exchange(ref _connectionSlot, Disconnected)?.Dispose();
        _client.OnTransportDisconnected();
    }

    /// <summary>
    /// Every WebSocket callback (frames, ping, pong, close) runs from here on a thread-pool thread, where an
    /// exception would end the process. A failing frame closes this session only.
    /// </summary>
    protected override void OnReceived(byte[] buffer, long offset, long size)
    {
        try {
            base.OnReceived(buffer, offset, size);

            // The library keeps an unfinished upgrade request, frame or message whatever its size.
            if (Request.Cache.Size + (_frameBuffer?.Size ?? 0) + (_messageBuffer?.Size ?? 0) > GameClient.ReceiveBufferLimit) {
                _client.CloseOverLimit("receive buffer", _peer);
            }
        }
        catch (Exception exception) {
            Fail(exception, "receive");
        }
    }

    /// <summary>
    /// The library drops a send over the send buffer limit and keeps the session; close it instead. A receive buffer
    /// over its limit reports the same error.
    /// </summary>
    protected override void OnError(SocketError error)
    {
        if (error == SocketError.NoBufferSpaceAvailable) {
            _client.CloseOverLimit("send or receive buffer", _peer);
        }
    }

    public override void OnWsReceived(byte[] buffer, long offset, long size)
    {
        try {
            _client.OnReceived(buffer, offset, size);
        }
        catch (Exception exception) {
            Fail(exception, "frame");
        }
    }

    /// <summary>
    /// NetCoreServer 7.0.0 frames a pong as if it were a close frame with a status code, which reads past the ping
    /// payload and throws for any non-empty ping. Build the pong here instead.
    /// </summary>
    public override void OnWsPing(byte[] buffer, long offset, long size)
    {
        try {
            if (size > MaxControlPayload) {
                // RFC 6455 5.5: control frame payloads are at most 125 bytes.
                Disconnect();

                return;
            }

            var frame = BuildPongFrame(buffer.AsSpan((int)offset, (int)size));

            lock (SendLock) {
                SendAsync(frame);
            }
        }
        catch (Exception exception) {
            Fail(exception, "ping");
        }
    }

    public override void OnWsClose(byte[] buffer, long offset, long size, int status = 1000)
    {
        try {
            base.OnWsClose(buffer, offset, size, status);
        }
        catch (Exception exception) {
            Fail(exception, "close");
        }
    }

    internal static byte[] BuildPongFrame(ReadOnlySpan<byte> payload)
    {
        if (payload.Length > MaxControlPayload) {
            throw new ArgumentOutOfRangeException(nameof(payload), payload.Length, "A control frame payload is at most 125 bytes.");
        }

        var frame = new byte[2 + payload.Length];
        frame[0] = PongOpcode;
        frame[1] = (byte)payload.Length;
        payload.CopyTo(frame.AsSpan(2));

        return frame;
    }

    internal static object? ResolveSendLock(WsSession session) =>
        WebSocketField?.GetValue(session) is { } webSocket ? SendLockField?.GetValue(webSocket) : null;

    private void Fail(Exception exception, string stage)
    {
        _logger.LogError(exception, "WebSocket {Stage} failed for session {SessionId}; closing it", stage, Id);

        try {
            Disconnect();
        }
        catch (Exception disconnectException) {
            _logger.LogError(disconnectException, "Failed to close WebSocket session {SessionId}", Id);
        }
    }

    private sealed class ClosedLease : IDisposable
    {
        public void Dispose() { }
    }
}
