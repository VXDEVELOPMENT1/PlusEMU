using Plus.Communication.Flash;
using Plus.HabboHotel.Friends;

namespace Plus.Tests;

internal sealed class RecordingConsoleStore : IConsoleMessageStore
{
    public List<(int Sender, int Recipient, ConsoleContent Content, bool Offline)> Records { get; } = [];
    public List<(int User, int Friend, int BeforeId, int Limit)> HistoryCalls { get; } = [];
    public IReadOnlyList<ConsoleMessage> HistoryResult { get; set; } = [];
    public IReadOnlyList<ConsoleMessage> Offline { get; set; } = [];
    public Task NextRecord { get; set; } = Task.CompletedTask;
    public int NextId { get; set; } = 41;

    public async Task<int> Record(int senderId, int recipientId, ConsoleContent content, bool queueOffline)
    {
        Records.Add((senderId, recipientId, content, queueOffline));
        await NextRecord;

        return NextId++;
    }

    public Task<IReadOnlyList<ConsoleMessage>> History(int userId, int friendId, int beforeId, int limit)
    {
        HistoryCalls.Add((userId, friendId, beforeId, limit));

        return Task.FromResult(HistoryResult);
    }

    public Task<IReadOnlyList<ConsoleMessage>> TakeOffline(int userId) => Task.FromResult(Offline);
}

internal static class ConsolePayload
{
    // Reads a NewConsole body: chat id, content, seconds ago, message id, confirmation id and the sender.
    public static object[] NewConsole(byte[] payload)
    {
        var packet = new FlashIncomingPacket { Buffer = payload };
        var values = new List<object> { packet.ReadInt() };
        ReadContent(packet, values);
        values.AddRange(new object[] { packet.ReadInt(), packet.ReadString(), packet.ReadInt(), packet.ReadInt(), packet.ReadString(), packet.ReadString() });

        return values.ToArray();
    }

    // Reads a ConsoleMessageHistory body: chat id, then per message the sender, content, seconds ago and message id.
    public static (int ChatId, List<object[]> Messages) History(byte[] payload)
    {
        var packet = new FlashIncomingPacket { Buffer = payload };
        var chatId = packet.ReadInt();
        var count = packet.ReadInt();
        var messages = new List<object[]>();

        for (var i = 0; i < count; i++) {
            var values = new List<object> { packet.ReadInt(), packet.ReadString(), packet.ReadString() };
            ReadContent(packet, values);
            values.AddRange(new object[] { packet.ReadInt(), packet.ReadString() });
            messages.Add(values.ToArray());
        }

        return (chatId, messages);
    }

    private static void ReadContent(FlashIncomingPacket packet, List<object> values)
    {
        var type = packet.ReadInt();
        values.Add(type);
        values.Add(type == 1 ? packet.ReadInt() : packet.ReadString());
    }
}
