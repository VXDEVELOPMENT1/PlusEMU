using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Notifications;

public class InfoHotelClosedComposer(int openHour, int openMinute, bool userThrownOutAtClose) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.InfoHotelClosedComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(openHour);
        packet.WriteInteger(openMinute);
        packet.WriteBoolean(userThrownOutAtClose);
    }
}
