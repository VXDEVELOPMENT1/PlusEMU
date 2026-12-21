using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users.Grants;

namespace Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;

public class SelfDonationResultComposer(SelfDonationResult result) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.SelfDonationResultComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteInteger((int)result);
}
