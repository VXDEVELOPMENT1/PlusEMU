using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Incoming.Navigator;

internal sealed class GetCategoriesWithUserCountEvent(INavigatorPresentationService presentation) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        presentation.ShowCategoriesWithUserCount(session);

        return Task.CompletedTask;
    }
}
