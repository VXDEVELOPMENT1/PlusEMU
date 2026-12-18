using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Outgoing.Groups;

public sealed class GroupInvitationActionResultComposer(int invitationId, int groupId, GroupInvitationAction action, GroupInvitationResult result,
    bool keepInvitation, int? pendingCount, GroupSummary? group) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.GroupInvitationActionResultComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(invitationId);
        packet.WriteInteger(groupId);
        packet.WriteInteger((int)action);
        packet.WriteInteger((int)result);
        packet.WriteBoolean(keepInvitation);
        packet.WriteBoolean(pendingCount.HasValue);

        if (pendingCount is { } count) {
            packet.WriteInteger(count);
        }

        packet.WriteBoolean(group != null);

        if (group != null) {
            GroupSummaryWire.Write(packet, group);
        }
    }
}
