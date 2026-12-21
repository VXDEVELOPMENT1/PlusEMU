using Plus.HabboHotel.Earnings;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Earnings;

public sealed class IncomeRewardStatusComposer(IReadOnlyList<IncomeReward> rewards) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.IncomeRewardStatusComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(rewards.Count);

        foreach (var reward in rewards) {
            packet.WriteByte((byte)reward.Category);
            packet.WriteByte((byte)reward.Type);
            packet.WriteInteger(reward.Amount);
            packet.WriteString("");
        }
    }
}
