using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Incoming.Groups;

internal sealed class InviteUserToGroupEvent(IGroupInvitationService invitations) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        invitations.InviteFriend(session, packet.ReadInt(), packet.ReadInt());

        return Task.CompletedTask;
    }
}
