using System.Collections.Immutable;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Outgoing.Navigator.New;

public sealed class NavigatorSavedSearchesComposer(ImmutableArray<NavigatorSavedSearch> searches) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.NavigatorSavedSearchesComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(searches.Length);

        foreach (var search in searches) {
            packet.WriteInteger(search.Id);
            packet.WriteString(search.SearchCode);
            packet.WriteString(search.Filter);
            packet.WriteString("");
        }
    }
}
