using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Incoming.Navigator;

internal sealed class NavigatorSetSearchCodeViewModeEvent(INavigatorPreferenceService preferences) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        preferences.SetViewMode(session, packet.ReadString(), packet.ReadInt());

        return Task.CompletedTask;
    }
}
