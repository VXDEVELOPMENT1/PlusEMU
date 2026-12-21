using System.Globalization;
using Plus.HabboHotel.Friends;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.FriendList;

/// <summary>A console message in a chat. The sender gets their own message back with its confirmation id.</summary>
public sealed class NewConsoleMessageComposer(int chatId, ConsoleMessage message, int confirmationId = 0) : IServerPacket
{
    private const int TextContent = 0;
    private const int HabbiconContent = 1;

    public uint MessageId => ServerPacketHeader.NewConsoleMessageComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(chatId);
        WriteContent(packet, message.Content);
        packet.WriteInteger(message.SecondsAgo);
        packet.WriteString(WireId(message));
        packet.WriteInteger(confirmationId);
        packet.WriteInteger(message.SenderId);
        packet.WriteString(message.SenderName);
        packet.WriteString(message.SenderFigure);
    }

    // A message without a log row has no id the client can page from.
    internal static string WireId(ConsoleMessage message) => message.Id > 0 ? message.Id.ToString(CultureInfo.InvariantCulture) : string.Empty;

    internal static void WriteContent(IOutgoingPacket packet, ConsoleContent content)
    {
        if (content.IsHabbicon) {
            packet.WriteInteger(HabbiconContent);
            packet.WriteInteger(content.HabbiconId);

            return;
        }

        packet.WriteInteger(TextContent);
        packet.WriteString(content.Text);
    }
}
