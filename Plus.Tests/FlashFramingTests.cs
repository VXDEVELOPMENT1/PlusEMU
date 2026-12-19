using System.Buffers.Binary;
using Microsoft.Extensions.Time.Testing;
using Plus.Communication.Flash;
using Plus.Communication.Revisions;
using Plus.HabboHotel.GameClients;
using Plus.Communication.Encryption.Crypto.Prng;
using Plus.Communication.Packets;
using Xunit;

namespace Plus.Tests;

public class FlashFramingTests
{
    [Fact]
    public void DeclaredLengthOneIsMalformed()
    {
        var client = new FlashGameClient(new FakeServer(), new FlashPacketFactory(), TestLogging.GameClient);
        var result = client.GetMessageIdAndPacketLength(new byte[] { 0, 0, 0, 1, 0, 1 });

        Assert.False(result.Complete);
        Assert.True(result.Malformed);
        Assert.True(result.Length >= 0);
    }

    [Fact]
    public void SplitFrameIsDeliveredOnce()
    {
        var server = new FakeServer();
        var client = Client(server, 1u);
        var frame = new byte[] { 0, 0, 0, 2, 0, 1 };

        client.OnReceived(frame, 0, 4);
        Assert.Equal(0, server.Count);

        client.OnReceived(frame, 4, 2);

        Assert.Equal(1, server.Count);
        Assert.Equal(new uint[] { 1 }, server.MessageIds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrameSentInManySmallPiecesIsDeliveredOnceWithTheNextFrame(bool encrypted)
    {
        var server = new FakeServer();
        var client = Client(server, 1u, 2u);
        var bodies = new List<byte[]>();
        server.Receive = (_, packet) => bodies.Add(packet.Buffer.ToArray());
        var body = Enumerable.Range(0, 200_000).Select(i => (byte)i).ToArray();
        var frames = new byte[6 + body.Length + 6];
        BinaryPrimitives.WriteInt32BigEndian(frames, body.Length + 2);
        frames[5] = 1;
        body.CopyTo(frames, 6);
        new byte[] { 0, 0, 0, 2, 0, 2 }.CopyTo(frames, 6 + body.Length);

        if (encrypted) {
            var key = new byte[] { 1, 2, 3, 4 };
            client.ActivateLegacyCrypto(key);
            new Arc4(key).Encrypt(ref frames);
        }

        for (var offset = 0; offset < frames.Length; offset += 1000) {
            client.OnReceived(frames, offset, Math.Min(1000, frames.Length - offset));
        }

        Assert.Equal(new uint[] { 1, 2 }, server.MessageIds);
        Assert.Equal(body, bodies[0]);
        Assert.Empty(bodies[1]);
    }

    [Fact]
    public void FramePlusPartialNextFrameIsNotReplayed()
    {
        var server = new FakeServer();
        var client = Client(server, 1u, 2u);
        var first = new byte[] { 0, 0, 0, 2, 0, 1, 0, 0 };
        var second = new byte[] { 0, 2, 0, 2 };

        client.OnReceived(first, 0, first.Length);
        client.OnReceived(second, 0, second.Length);

        Assert.Equal(new uint[] { 1, 2 }, server.MessageIds);
    }

    [Fact]
    public void MalformedFrameDisconnectsWithoutDelivery()
    {
        var server = new FakeServer();
        var client = Client(server, 1u);
        var disconnected = 0;
        client.DisconnectRequested = () => disconnected++;

        client.OnReceived(new byte[] { 0, 0, 0, 1, 0, 1 }, 0, 6);

        Assert.Equal(1, disconnected);
        Assert.Equal(0, server.Count);
    }

    [Fact]
    public void ABurstOverThePacketLimitClosesTheConnectionBeforeTheRest()
    {
        var server = new FakeServer();
        var client = Client(server, new FakeTimeProvider(), 1u);
        var disconnected = 0;
        client.DisconnectRequested = () => disconnected++;
        var frames = Frames(GameClient.PacketBurstLimit + 10);

        client.OnReceived(frames, 0, frames.Length);

        Assert.Equal(1, disconnected);
        Assert.Equal(GameClient.PacketBurstLimit, server.Count);
    }

    [Fact]
    public void ASteadyStreamBelowThePacketRateStaysOpen()
    {
        var clock = new FakeTimeProvider();
        var server = new FakeServer();
        var client = Client(server, clock, 1u);
        var disconnected = 0;
        client.DisconnectRequested = () => disconnected++;
        var perSecond = GameClient.PacketsPerSecond - 10;
        var frames = Frames(perSecond);
        var seconds = 2 * GameClient.PacketBurstLimit / perSecond;

        for (var second = 0; second < seconds; second++) {
            client.OnReceived(frames, 0, frames.Length);
            clock.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.Equal(0, disconnected);
        Assert.Equal(seconds * perSecond, server.Count);
    }

    [Fact]
    public async Task ReusedReceiveBufferIsSnapshottedBeforeYield()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = new FakeServer { Hold = release.Task };
        var client = Client(server, 1u, 2u);
        var disconnected = 0;
        client.DisconnectRequested = () => disconnected++;
        var shared = new byte[] { 0, 0, 0, 2, 0, 1 };

        client.OnReceived(shared, 0, shared.Length);
        shared[4] = 0;
        shared[5] = 2;
        client.OnReceived(shared, 0, shared.Length);
        Array.Clear(shared);
        release.TrySetResult();

        var deadline = DateTime.UtcNow.AddSeconds(2);

        while (server.Count < 2 && DateTime.UtcNow < deadline) {
            await Task.Delay(10);
        }

        Assert.Equal(0, disconnected);
        Assert.Equal(new uint[] { 1, 2 }, server.MessageIds);
    }

    [Fact]
    public void LegacyCryptoDecryptsIncomingFrames()
    {
        var server = new FakeServer();
        var client = Client(server, 1u);
        var key = new byte[] { 1, 2, 3, 4 };
        client.ActivateLegacyCrypto(key);
        var frame = new byte[] { 0, 0, 0, 2, 0, 1 };
        new Arc4(key).Encrypt(ref frame);

        client.OnReceived(frame, 0, frame.Length);

        Assert.Equal(new uint[] { 1 }, server.MessageIds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CiphertextStartingWithPolicyMarkerIsDelivered(bool afterHandshake)
    {
        var server = new FakeServer();
        var client = Client(server, 1u, 2u);
        var disconnected = 0;
        var sends = 0;
        client.DisconnectRequested = () => disconnected++;
        client.SendCallback = _ => { sends++; return false; };

        if (afterHandshake) {
            client.OnReceived(new byte[] { 0, 0, 0, 2, 0, 1 }, 0, 6);
        }

        var key = new byte[] { 64 };
        client.ActivateLegacyCrypto(key);
        var encrypted = new byte[] { 0, 0, 0, 2, 0, 2 };
        new Arc4(key).Encrypt(ref encrypted);
        Assert.Equal((byte)'<', encrypted[0]);

        client.OnReceived(encrypted, 0, 1);
        client.OnReceived(encrypted, 1, encrypted.Length - 1);

        Assert.Equal(afterHandshake ? new uint[] { 1, 2 } : new uint[] { 2 }, server.MessageIds);
        Assert.Equal(0, disconnected);
        Assert.Equal(0, sends);
    }

    [Fact]
    public void PlaintextPayloadFragmentStartingWithPolicyMarkerIsDelivered()
    {
        var server = new FakeServer();
        var client = Client(server, 1u);
        var disconnected = 0;
        var sends = 0;
        client.DisconnectRequested = () => disconnected++;
        client.SendCallback = _ => { sends++; return false; };
        var payloads = new List<byte>();
        server.Receive = (_, packet) => payloads.Add(packet.ReadByte());
        var frame = new byte[] { 0, 0, 0, 3, 0, 1, (byte)'<' };

        client.OnReceived(frame, 0, 6);
        client.OnReceived(frame, 6, 1);

        Assert.Equal(new byte[] { (byte)'<' }, payloads);
        Assert.Equal(0, disconnected);
        Assert.Equal(0, sends);
    }

    [Fact]
    public void InitialPolicyRequestAfterAnEmptyReceiveStillRespondsAndDisconnects()
    {
        var server = new FakeServer();
        var client = Client(server);
        var disconnected = 0;
        byte[]? policy = null;
        client.DisconnectRequested = () => disconnected++;
        client.SendCallback = args => { policy = args.MemoryBuffer.Span.Slice(args.Offset, args.Count).ToArray(); return false; };

        client.OnReceived(Array.Empty<byte>(), 0, 0);
        client.OnReceived(new byte[] { (byte)'<' }, 0, 1);

        Assert.StartsWith("<?xml version=\"1.0\"?>", System.Text.Encoding.UTF8.GetString(Assert.IsType<byte[]>(policy)));
        Assert.Equal(1, disconnected);
        Assert.Empty(server.MessageIds);
    }

    [Fact]
    public void LegacyCryptoEncryptsOutgoingFramesAfterInjection()
    {
        var server = new FakeServer { Modify = packet => packet.WriteByte(7) };
        var client = Client(server);
        Assert.IsType<Plus.Communication.Revisions.Revision>(client.Revision).InternalIdToOutgoingIdMapping = new Dictionary<uint, uint> { [10] = 20 };
        var key = new byte[] { 1, 2, 3, 4 };
        client.ActivateLegacyCrypto(key);
        byte[]? sent = null;
        client.SendCallback = args => { sent = args.MemoryBuffer.ToArray(); return false; };

        client.Send(new TestComposer());

        Assert.NotNull(sent);
        new Arc4(key).Decrypt(ref sent!);
        Assert.Equal(new byte[] { 0, 0, 0, 4, 0, 20, 5, 7 }, sent);
    }

    [Fact]
    public void RejectedEncryptedBroadcastDoesNotAdvanceCipher()
    {
        var server = new FakeServer();
        var client = Client(server);
        Assert.IsType<Plus.Communication.Revisions.Revision>(client.Revision).InternalIdToOutgoingIdMapping = new Dictionary<uint, uint> { [10] = 20 };
        var key = new byte[] { 1, 2, 3, 4 };
        client.ActivateLegacyCrypto(key);
        byte[]? sent = null;
        client.SendCallback = args => { sent = args.MemoryBuffer.ToArray(); return false; };
        var admitted = false;

        GameClient.SendBroadcast(new TestComposer(), new[] { client, client }, _ => admitted = !admitted);

        Assert.NotNull(sent);
        new Arc4(key).Decrypt(ref sent!);
        Assert.Equal(new byte[] { 0, 0, 0, 3, 0, 20, 5 }, sent);
    }

    [Fact]
    public void PacketReadsDoNotMutateRewoundPayload()
    {
        using var stream = PlusMemoryStream.GetStream(new byte[] { 1, 2, 3, 4 });
        var packet = new FlashIncomingPacket(stream);

        Assert.Equal(0x01020304, packet.ReadInt());
        packet.Stream.Position = 0;
        Assert.Equal(0x01020304, packet.ReadInt());
    }

    [Fact]
    public void TooLongStringIsCutAtACharacterAndTheNextFieldStaysReadable()
    {
        using var stream = PlusMemoryStream.GetStream();
        var packet = new FlashOutgoingPacket(stream);

        packet.WriteString(new string('é', 40_000));
        packet.WriteInt(7);

        var written = stream.ToArray()[6..];
        Assert.Equal(new byte[] { 0xFF, 0xFE }, written[..2]);
        var incoming = new FlashIncomingPacket { Buffer = written };
        Assert.Equal(new string('é', 32_767), incoming.ReadString());
        Assert.Equal(7, incoming.ReadInt());
    }

    [Fact]
    public void CryptoActivatedByHandshakeDecryptsCoalescedRemainder()
    {
        var key = new byte[] { 1, 2, 3, 4 };
        var server = new FakeServer();
        var client = Client(server, 1u, 2u);
        server.Receive = (messageId, _) =>
        {
            if (messageId == 1) {
                client.ActivateLegacyCrypto(key);
            }
        };
        var encrypted = new byte[] { 0, 0, 0, 2, 0, 2 };
        new Arc4(key).Encrypt(ref encrypted);
        var coalesced = new byte[] { 0, 0, 0, 2, 0, 1 }.Concat(encrypted).ToArray();

        client.OnReceived(coalesced, 0, coalesced.Length);

        Assert.Equal(new uint[] { 1, 2 }, server.MessageIds);
    }

    [Fact]
    public void BroadcastInjectorsReceiveIsolatedRecipientPayloads()
    {
        var firstServer = new FakeServer { Modify = packet => packet.WriteByte(7) };
        var secondServer = new FakeServer { Modify = packet => packet.WriteByte(8) };
        var first = Client(firstServer);
        var second = Client(secondServer);
        Assert.IsType<Plus.Communication.Revisions.Revision>(first.Revision).InternalIdToOutgoingIdMapping = new Dictionary<uint, uint> { [10] = 20 };
        Assert.IsType<Plus.Communication.Revisions.Revision>(second.Revision).InternalIdToOutgoingIdMapping = new Dictionary<uint, uint> { [10] = 20 };
        byte[]? firstBytes = null;
        byte[]? secondBytes = null;
        first.SendCallback = args => { firstBytes = args.MemoryBuffer.ToArray(); return false; };
        second.SendCallback = args => { secondBytes = args.MemoryBuffer.ToArray(); return false; };

        GameClient.SendBroadcast(new TestComposer(), new[] { first, second });

        Assert.Equal(new byte[] { 0, 0, 0, 4, 0, 20, 5, 7 }, firstBytes);
        Assert.Equal(new byte[] { 0, 0, 0, 4, 0, 20, 5, 8 }, secondBytes);
    }

    [Fact]
    public void BroadcastSkipsAClientWithoutARevisionAndStillReachesTheOthers()
    {
        var server = new FakeServer();
        var unready = Client(server);
        unready.Revision = null;
        var ready = Client(server);
        Assert.IsType<Plus.Communication.Revisions.Revision>(ready.Revision).InternalIdToOutgoingIdMapping = new Dictionary<uint, uint> { [10] = 20 };
        var unreadySends = 0;
        byte[]? readyBytes = null;
        unready.SendCallback = _ => { unreadySends++; return false; };
        ready.SendCallback = args => { readyBytes = args.MemoryBuffer.ToArray(); return false; };

        GameClient.SendBroadcast(new TestComposer(), new[] { unready, ready });

        Assert.Equal(0, unreadySends);
        Assert.Equal(new byte[] { 0, 0, 0, 3, 0, 20, 5 }, readyBytes);
    }

    [Fact]
    public void SendWithoutAnAttachedTransportIsDroppedInsteadOfThrowing()
    {
        var client = Client(new FakeServer());
        Assert.IsType<Plus.Communication.Revisions.Revision>(client.Revision).InternalIdToOutgoingIdMapping = new Dictionary<uint, uint> { [10] = 20 };
        client.SendCallback = null;

        client.Send(new TestComposer());

        Assert.Null(client.SendCallback);
    }

    [Fact]
    public void IncomingFramesHaveIsolatedRecyclableStreams()
    {
        var server = new FakeServer();
        var client = Client(server, 1u, 2u);
        var payloads = new List<byte>();
        server.Receive = (_, packet) =>
        {
            payloads.Add(packet.ReadByte());
            packet.Stream.GetBuffer()[0] = 99;
        };
        var frames = new byte[] { 0, 0, 0, 3, 0, 1, 7, 0, 0, 0, 3, 0, 2, 8 };

        client.OnReceived(frames, 0, frames.Length);

        Assert.Equal(new byte[] { 7, 8 }, payloads);
    }

    [Fact]
    public void RejectedOutgoingInjectionDoesNotTransmitPartialPacket()
    {
        var server = new FakeServer { Modify = packet => packet.WriteByte(7), RejectModification = true };
        var client = Client(server);
        Assert.IsType<Plus.Communication.Revisions.Revision>(client.Revision).InternalIdToOutgoingIdMapping = new Dictionary<uint, uint> { [10] = 20 };
        var sends = 0;
        client.SendCallback = _ => { sends++; return false; };

        client.Send(new TestComposer());

        Assert.Equal(0, sends);
    }

    private static FlashGameClient Client(FakeServer server, params uint[] messageIds) => Client(server, TimeProvider.System, messageIds);

    private static FlashGameClient Client(FakeServer server, TimeProvider clock, params uint[] messageIds)
    {
        var client = new FlashGameClient(server, new FlashPacketFactory(), TestLogging.GameClient)
        {
            Revision = new Revision
            {
                IncomingIdToInternalIdMapping = messageIds.ToDictionary(id => id, id => id)
            },
            DisconnectRequested = () => { },
            Clock = clock
        };

        return client;
    }

    private static byte[] Frames(int count) => Enumerable.Repeat(new byte[] { 0, 0, 0, 2, 0, 1 }, count).SelectMany(frame => frame).ToArray();

    private sealed class FakeServer : IGameServer
    {
        public Task? Hold { get; init; }
        public int Count => MessageIds.Count;
        public List<uint> MessageIds { get; } = new();
        public Action<IOutgoingPacket>? Modify { get; init; }
        public Action<uint, IIncomingPacket>? Receive { get; set; }
        public bool RejectModification { get; init; }

        public bool Start() => true;
        public bool Stop() => true;

        public Task PacketReceived(GameClient client, uint messageId, IIncomingPacket packet)
        {
            MessageIds.Add(messageId);
            Receive?.Invoke(messageId, packet);

            return Hold ?? Task.CompletedTask;
        }

        public bool ModifyOutgoingPacket(GameClient client, IOutgoingPacket packet)
        {
            Modify?.Invoke(packet);

            return !RejectModification;
        }
        public bool HasOutgoingPacketInjectors(uint messageId) => Modify != null;
    }


    private sealed class TestComposer : IServerPacket
    {
        public uint MessageId => 10;
        public void Compose(IOutgoingPacket packet) => packet.WriteByte(5);
    }
}
