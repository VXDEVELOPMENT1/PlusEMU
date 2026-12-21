using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Notifications;

public class LoginFailedHotelClosedComposer(int openHour, int openMinute) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.LoginFailedHotelClosedComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(openHour);
        packet.WriteInteger(openMinute);
    }
}
