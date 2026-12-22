using Plus.Communication.Packets.Outgoing.Earnings;
using Plus.HabboHotel.Earnings;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Incoming.Earnings;

internal sealed class IncomeRewardClaimEvent(IIncomeRewardService rewards) : IPacketEvent
{
    private const byte ClaimAll = 255;

    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        var wire = packet.ReadByte();
        var paid = wire == ClaimAll ? rewards.Claim(session.GetHabbo(), null)
            : Enum.IsDefined((IncomeRewardCategory)wire) && rewards.Claim(session.GetHabbo(), (IncomeRewardCategory)wire);
        session.Send(new IncomeRewardClaimResponseComposer(wire, paid));

        return Task.CompletedTask;
    }
}
