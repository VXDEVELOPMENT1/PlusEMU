using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Handshake;

public sealed class RateLimitedComposer(int messageType) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.RateLimitedComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteInteger(messageType);
}
