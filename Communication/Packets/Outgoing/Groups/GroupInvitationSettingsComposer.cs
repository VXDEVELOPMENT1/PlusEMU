using Plus.HabboHotel.GameClients;
namespace Plus.Communication.Packets.Outgoing.Groups;

public sealed class GroupInvitationSettingsComposer(int resultCode, int mode) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.GroupInvitationSettingsComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(resultCode);
        packet.WriteInteger(mode);
    }
}
