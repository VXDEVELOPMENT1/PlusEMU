using System.Collections.Immutable;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Navigator.New;

public class NavigatorCollapsedCategoriesComposer(ImmutableArray<string> searchCodes) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.NavigatorCollapsedCategoriesComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(searchCodes.Length);

        foreach (var searchCode in searchCodes) {
            packet.WriteString(searchCode);
        }
    }
}
