using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Incoming.Groups;

internal sealed class RejectAllGroupInvitationsEvent(IGroupInvitationService invitations) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        invitations.RejectAll(session);

        return Task.CompletedTask;
    }
}
