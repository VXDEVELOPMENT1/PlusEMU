using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Incoming.Navigator;

internal sealed class NavigatorAddSavedSearchEvent(INavigatorPreferenceService preferences) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        preferences.AddSavedSearch(session, packet.ReadString(), packet.ReadString());

        return Task.CompletedTask;
    }
}
