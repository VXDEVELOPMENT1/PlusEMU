using Plus.HabboHotel.Friends;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Incoming.FriendList;

internal sealed class SendHabbiconEvent(IMessengerCommunicationService messenger) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        int friendId = packet.ReadInt(), habbiconId = packet.ReadInt(), confirmationId = packet.ReadInt();

        return messenger.SendHabbicon(session, friendId, habbiconId, confirmationId);
    }
}
