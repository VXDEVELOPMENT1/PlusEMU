using System.Collections.Immutable;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Outgoing.Navigator;

public sealed class CategoriesWithVisitorCountComposer(ImmutableArray<NavigatorCategoryUserCount> counts) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.CategoriesWithVisitorCountComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(counts.Length);

        foreach (var count in counts) {
            packet.WriteInteger(count.CategoryId);
            packet.WriteInteger(count.UsersNow);
            packet.WriteInteger(count.UsersMax);
        }
    }
}
