using Plus.HabboHotel.Friends;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.FriendList;

/// <summary>One page of older console messages, oldest first.</summary>
public sealed class ConsoleMessageHistoryComposer(int chatId, IReadOnlyList<ConsoleMessage> messages) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.ConsoleMessageHistoryComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(chatId);
        packet.WriteInteger(messages.Count);

        foreach (var message in messages) {
            packet.WriteInteger(message.SenderId);
            packet.WriteString(message.SenderName);
            packet.WriteString(message.SenderFigure);
            NewConsoleMessageComposer.WriteContent(packet, message.Content);
            packet.WriteInteger(message.SecondsAgo);
            packet.WriteString(NewConsoleMessageComposer.WireId(message));
        }
    }
}
