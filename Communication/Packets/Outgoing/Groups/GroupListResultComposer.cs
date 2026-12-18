using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Outgoing.Groups;

public sealed class GroupListResultComposer(GroupListRequest request, int resultCode, string query, GroupListPage page) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.GroupListResultComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(request.RequestId);
        packet.WriteInteger(resultCode);
        packet.WriteInteger(request.ListType);
        packet.WriteInteger(request.ChunkIndex);
        packet.WriteInteger(request.PageSize);
        packet.WriteString(query);
        packet.WriteInteger(page.Total);
        packet.WriteInteger(page.Entries.Length);

        foreach (var entry in page.Entries) {
            GroupSummaryWire.Write(packet, entry.Group);

            switch (request.ListType) {
                case GroupListRequest.Invitations:
                    packet.WriteInteger(entry.InvitationId);
                    packet.WriteInteger(entry.InviterId);
                    packet.WriteString(entry.InviterName);
                    break;
                case GroupListRequest.Trending:
                    packet.WriteInteger(entry.TrendingScore);
                    break;
                case GroupListRequest.New:
                    packet.WriteString(entry.CreatedOn);
                    break;
            }
        }
    }
}
