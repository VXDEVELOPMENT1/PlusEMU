using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Outgoing.Navigator.New;

public class NavigatorPreferencesComposer(NavigatorWindowPreferences window) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.NavigatorPreferencesComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(window.X);
        packet.WriteInteger(window.Y);
        packet.WriteInteger(window.Width);
        packet.WriteInteger(window.Height);
        packet.WriteBoolean(window.LeftPaneHidden);
        packet.WriteInteger(window.ResultsMode);
    }
}
