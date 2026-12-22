using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Incoming.Navigator;

internal sealed class NavigatorRemoveCollapsedCategoryEvent(INavigatorPreferenceService preferences) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        preferences.RemoveCollapsedCategory(session, packet.ReadString());

        return Task.CompletedTask;
    }
}
