using Plus.HabboHotel.Earnings;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Earnings;

public sealed class IncomeRewardNotificationComposer(IncomeRewardCategory category) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.IncomeRewardNotificationComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteByte((byte)category);
}
