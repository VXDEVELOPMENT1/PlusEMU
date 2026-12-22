using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Incoming.Navigator;

internal sealed class NavigatorAddCollapsedCategoryEvent(INavigatorPreferenceService preferences) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        preferences.AddCollapsedCategory(session, packet.ReadString());

        return Task.CompletedTask;
    }
}
