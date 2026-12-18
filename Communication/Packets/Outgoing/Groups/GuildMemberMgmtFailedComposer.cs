using Plus.HabboHotel.GameClients;
namespace Plus.Communication.Packets.Outgoing.Groups;

public sealed class GuildMemberMgmtFailedComposer(int groupId, int reason) : IServerPacket
{
    public const int NotMember = 0;
    public const int AlreadyRejected = 1;
    public const int AlreadyAccepted = 2;

    public uint MessageId => ServerPacketHeader.GuildMemberMgmtFailedComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(groupId);
        packet.WriteInteger(reason);
    }
}
