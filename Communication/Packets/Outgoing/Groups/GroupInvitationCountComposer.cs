using Plus.HabboHotel.GameClients;
namespace Plus.Communication.Packets.Outgoing.Groups;

public sealed class GroupInvitationCountComposer(int pendingCount) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.GroupInvitationCountComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteInteger(pendingCount);
}
