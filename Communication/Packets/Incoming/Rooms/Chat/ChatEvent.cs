using Plus.Communication.Packets.Outgoing.Rooms.Chat;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Rooms.Chat;

namespace Plus.Communication.Packets.Incoming.Rooms.Chat;

public sealed class ChatEvent(IRoomChatService chat) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet) =>
        chat.Chat(session, packet.ReadString(), packet.ReadInt(), packet.HasDataRemaining() ? packet.ReadInt() : RoomChatPacket.NoTrackingId);
}
