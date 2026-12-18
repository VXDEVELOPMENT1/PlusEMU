using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Outgoing.Groups;

public sealed class GroupInvitationSentComposer(int groupId, int userId, GroupInvitationResult result) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.GroupInvitationSentComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(groupId);
        packet.WriteInteger(userId);
        packet.WriteInteger((int)result);
    }
}
