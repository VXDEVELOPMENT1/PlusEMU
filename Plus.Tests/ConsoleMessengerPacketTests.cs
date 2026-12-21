using Plus.Communication.Packets.Incoming.FriendList;
using Plus.Communication.Packets.Outgoing.FriendList;
using Plus.HabboHotel.Friends;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public sealed class ConsoleMessengerPacketTests
{
    [Fact]
    public void NewConsoleWritesTextContentInTheOfficialOrder()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new NewConsoleMessageComposer(2, new ConsoleMessage(41, 1, "Alice", "alice-look", new ConsoleContent("hello"), 30), 7).Compose(packet);

        Assert.Equal(new object[] { 2, 0, "hello", 30, "41", 7, 1, "Alice", "alice-look" }, packet.Writes);
    }

    [Fact]
    public void NewConsoleWritesAHabbiconAsItsIdWithoutText()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new NewConsoleMessageComposer(1, new ConsoleMessage(42, 1, "Alice", "alice-look", new ConsoleContent(":toast_toast:", 61), 0)).Compose(packet);

        Assert.Equal(new object[] { 1, 1, 61, 0, "42", 0, 1, "Alice", "alice-look" }, packet.Writes);
    }

    [Fact]
    public void NewConsoleWritesAnEmptyMessageIdForAMessageWithoutALogRow()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new NewConsoleMessageComposer(3, new ConsoleMessage(0, 3, "Bob", "bob-look", new ConsoleContent("old"), 90)).Compose(packet);

        Assert.Equal(new object[] { 3, 0, "old", 90, "", 0, 3, "Bob", "bob-look" }, packet.Writes);
    }

    [Fact]
    public void HistoryWritesTheChatThenEveryMessageInTheOfficialOrder()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new ConsoleMessageHistoryComposer(2, [
            new ConsoleMessage(10, 2, "Bob", "bob-look", new ConsoleContent("first"), 120),
            new ConsoleMessage(11, 1, "Alice", "alice-look", new ConsoleContent(":toast_toast:", 61), 60),
        ]).Compose(packet);

        Assert.Equal(new object[]
        {
            2, 2,
            2, "Bob", "bob-look", 0, "first", 120, "10",
            1, "Alice", "alice-look", 1, 61, 60, "11",
        }, packet.Writes);
    }

    [Fact]
    public void EmptyHistoryWritesOnlyTheChatAndZero()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new ConsoleMessageHistoryComposer(5, []).Compose(packet);

        Assert.Equal(new object[] { 5, 0 }, packet.Writes);
    }

    [Fact]
    public async Task SendMsgDecodesFriendTextAndConfirmation()
    {
        var service = new RecordingCommunication();

        await new SendMsgEvent(service).Parse(Session(), HabbiconTestSupport.Incoming(7, "hi", 3));

        Assert.Equal(new[] { "send 7 hi 3" }, service.Calls);
    }

    [Fact]
    public async Task SendHabbiconDecodesFriendIconAndConfirmation()
    {
        var service = new RecordingCommunication();

        await new SendHabbiconEvent(service).Parse(Session(), HabbiconTestSupport.Incoming(7, 61, 4));

        Assert.Equal(new[] { "habbicon 7 61 4" }, service.Calls);
    }

    [Fact]
    public async Task GetMessengerHistoryDecodesChatAndMessageId()
    {
        var service = new RecordingCommunication();

        await new GetMessengerHistoryEvent(service).Parse(Session(), HabbiconTestSupport.Incoming(7, "41"));

        Assert.Equal(new[] { "history 7 41" }, service.Calls);
    }

    [Fact]
    public void TheConsoleUsesOnlyOfficialHeadersAndNoCustomMessengerRange()
    {
        var ids = new[] { typeof(Plus.Communication.Packets.Incoming.ClientPacketHeader), typeof(Plus.Communication.Packets.Outgoing.ServerPacketHeader) }
            .SelectMany(type => type.GetFields()).Select(field => (uint)field.GetRawConstantValue()!);

        Assert.DoesNotContain(ids, id => id is >= 4900 and <= 4999);
        Assert.DoesNotContain(Plus.Communication.Packets.CustomPacketRanges.All, range => range.Feature == "messenger");
        Assert.Equal((2883u, 3668u, 1163u), (Plus.Communication.Packets.Incoming.ClientPacketHeader.SendMsgEvent, Plus.Communication.Packets.Incoming.ClientPacketHeader.SendHabbiconEvent,
            Plus.Communication.Packets.Incoming.ClientPacketHeader.GetMessengerHistoryEvent));
        Assert.Equal((2057u, 285u), (Plus.Communication.Packets.Outgoing.ServerPacketHeader.NewConsoleMessageComposer, Plus.Communication.Packets.Outgoing.ServerPacketHeader.ConsoleMessageHistoryComposer));
    }

    private static GameClient Session() => HabbiconTestSupport.Client(new Habbo { Id = 1, Username = "Alice" }).Client;

    private sealed class RecordingCommunication : IMessengerCommunicationService
    {
        public List<string> Calls { get; } = [];
        public Task SendMessage(GameClient session, int friendId, string text, int confirmationId) => Record($"send {friendId} {text} {confirmationId}");
        public Task SendHabbicon(GameClient session, int friendId, int habbiconId, int confirmationId) => Record($"habbicon {friendId} {habbiconId} {confirmationId}");
        public Task SendHistory(GameClient session, int friendId, string beforeMessageId) => Record($"history {friendId} {beforeMessageId}");
        public Task RequestFriend(GameClient session, string username) => Record($"request {username}");

        private Task Record(string call)
        {
            Calls.Add(call);

            return Task.CompletedTask;
        }
    }
}
