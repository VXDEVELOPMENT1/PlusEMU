using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Outgoing.Groups;

/// <summary>An invitation was added (with its room, group and inviter) or removed.</summary>
public sealed class GroupInvitationChangedComposer : IServerPacket
{
    private readonly int _invitationId;
    private readonly int _groupId;
    private readonly int _pendingCount;
    private readonly (uint RoomId, GroupSummary Group, int InviterId, string InviterName)? _added;

    private GroupInvitationChangedComposer(int invitationId, int groupId, int pendingCount, (uint, GroupSummary, int, string)? added)
    {
        _invitationId = invitationId;
        _groupId = groupId;
        _pendingCount = pendingCount;
        _added = added;
    }

    public uint MessageId => ServerPacketHeader.GroupInvitationChangedComposer;

    public static GroupInvitationChangedComposer Added(int invitationId, int pendingCount, uint roomId, GroupSummary group, int inviterId, string inviterName) =>
        new(invitationId, group.Id, pendingCount, (roomId, group, inviterId, inviterName));

    public static GroupInvitationChangedComposer Removed(int invitationId, int groupId, int pendingCount) => new(invitationId, groupId, pendingCount, null);

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(_added == null ? 1 : 0);
        packet.WriteInteger(_invitationId);
        packet.WriteInteger(_groupId);
        packet.WriteInteger(_pendingCount);

        if (_added is { } added) {
            packet.WriteInteger((int)added.RoomId);
            GroupSummaryWire.Write(packet, added.Group);
            packet.WriteInteger(added.InviterId);
            packet.WriteString(added.InviterName);
        }
    }
}
