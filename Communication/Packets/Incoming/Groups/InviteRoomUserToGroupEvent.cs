using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Incoming.Groups;

internal sealed class InviteRoomUserToGroupEvent(IGroupInvitationService invitations) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        invitations.InviteRoomUser(session, packet.ReadInt());

        return Task.CompletedTask;
    }
}
