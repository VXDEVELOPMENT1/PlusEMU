using Plus.HabboHotel.Friends;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Incoming.FriendList;

internal sealed class GetMessengerHistoryEvent(IMessengerCommunicationService messenger) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        var chatId = packet.ReadInt();
        var beforeMessageId = packet.ReadString();

        return messenger.SendHistory(session, chatId, beforeMessageId);
    }
}
