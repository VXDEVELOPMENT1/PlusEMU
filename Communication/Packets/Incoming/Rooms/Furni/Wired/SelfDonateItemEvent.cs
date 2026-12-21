using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users.Grants;

namespace Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;

internal class SelfDonateItemEvent(ISelfDonationService donations) : IPacketEvent
{
    public async Task Parse(GameClient session, IIncomingPacket packet)
    {
        var isWallItem = packet.ReadBool();
        var spriteId = packet.ReadInt();
        var posterId = packet.ReadString();
        var amount = packet.ReadInt();
        packet.ReadString();

        session.Send(new SelfDonationResultComposer(await donations.Donate(session, isWallItem, spriteId, posterId, amount)));
    }
}
