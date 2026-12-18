using Plus.HabboHotel.GameClients;
namespace Plus.Communication.Packets.Outgoing.Groups;

/// <summary>Reasons: 0 full, 1 membership limit, 2 closed group, 3 requests closed, 4 HC needed.</summary>
public sealed class HabboGroupJoinFailedComposer(int reason) : IServerPacket
{
    public const int MembershipLimit = 1;
    public const int Closed = 2;

    public uint MessageId => ServerPacketHeader.HabboGroupJoinFailedComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteInteger(reason);
}
