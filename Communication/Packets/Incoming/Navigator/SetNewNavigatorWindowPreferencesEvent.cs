using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;

namespace Plus.Communication.Packets.Incoming.Navigator;

internal sealed class SetNewNavigatorWindowPreferencesEvent(INavigatorPreferenceService preferences) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        var x = packet.ReadInt();
        var y = packet.ReadInt();
        var width = packet.ReadInt();
        var height = packet.ReadInt();
        var leftPaneHidden = packet.ReadBool();
        var resultsMode = packet.ReadInt();
        preferences.SaveWindow(session, new NavigatorWindowPreferences(x, y, width, height, leftPaneHidden, resultsMode));

        return Task.CompletedTask;
    }
}
