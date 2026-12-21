using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Earnings;

/// <summary>Answers a claim. The category is the byte the client sent, 255 for "claim all".</summary>
public sealed class IncomeRewardClaimResponseComposer(byte category, bool result) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.IncomeRewardClaimResponseComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteByte(category);
        packet.WriteBoolean(result);
    }
}
