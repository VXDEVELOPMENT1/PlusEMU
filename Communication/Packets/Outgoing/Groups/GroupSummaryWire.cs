using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Outgoing.Groups;

internal static class GroupSummaryWire
{
    public static void Write(IOutgoingPacket packet, GroupSummary group)
    {
        packet.WriteInteger(group.Id);
        packet.WriteString(group.Name);
        packet.WriteString(group.Description);
        packet.WriteString(group.Badge);
        packet.WriteInteger(group.MemberCount);
        packet.WriteInteger(group.Role);
        packet.WriteInteger((int)group.RoomId);
    }
}
