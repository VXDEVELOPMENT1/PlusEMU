using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Notifications;

public class InfoHotelClosingComposer(int minutesUntilClosing) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.InfoHotelClosingComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteInteger(minutesUntilClosing);
}
