using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Incoming.Groups;

internal sealed class SetGroupInvitationSettingsEvent(IGroupInvitationService invitations) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        invitations.SaveSettings(session, packet.ReadInt());

        return Task.CompletedTask;
    }
}
