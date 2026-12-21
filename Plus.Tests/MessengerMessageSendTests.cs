using System.Buffers.Binary;
using System.Reflection;
using Plus.Communication.Flash;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.FriendList;
using Plus.Communication.Revisions;
using Plus.HabboHotel.Friends;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms.Chat.Filter;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Authentication;
using Plus.HabboHotel.Users.Messenger;
using Xunit;

namespace Plus.Tests;

/// <summary>Console messages through the real communication, messenger and output code; only the console log is faked.</summary>
public sealed class MessengerMessageSendTests
{
    [Fact]
    public async Task OnlineFriendReceivesTheMessageAndTheSenderGetsItsConfirmation()
    {
        var f = new Fixture();
        f.Online(f.Target);
        await f.LogIn();

        await f.Communication.SendMessage(f.Sender.Client, f.Target.Habbo.Id, "hello", 7);

        Assert.Equal((1, 2, new ConsoleContent("hello"), false), Assert.Single(f.Store.Records));
        Assert.Equal(new object[] { 1, 0, "hello", 0, "41", 0, 1, "Alice", "alice-look" }, ConsolePayload.NewConsole(f.Target.Only(ServerPacketHeader.NewConsoleMessageComposer)));
        Assert.Equal(new object[] { 2, 0, "hello", 0, "41", 7, 1, "Alice", "alice-look" }, ConsolePayload.NewConsole(f.Sender.Only(ServerPacketHeader.NewConsoleMessageComposer)));
        Assert.Equal(new[] { $"Progress {RewardTrackActions.SendMessengerMessage}" }, f.Rewards);
    }

    [Fact]
    public async Task OfflineFriendGetsTheMessageQueuedAndTheSenderStillGetsItsConfirmation()
    {
        var f = new Fixture();
        await f.LogIn();

        await f.Communication.SendMessage(f.Sender.Client, f.Target.Habbo.Id, "later", 8);

        Assert.Equal((1, 2, new ConsoleContent("later"), true), Assert.Single(f.Store.Records));
        Assert.Empty(f.Target.Sent);
        Assert.Equal(new object[] { 2, 0, "later", 0, "41", 8, 1, "Alice", "alice-look" }, ConsolePayload.NewConsole(f.Sender.Only(ServerPacketHeader.NewConsoleMessageComposer)));
        Assert.Equal(new[] { $"Progress {RewardTrackActions.SendMessengerMessage}" }, f.Rewards);
    }

    [Fact]
    public async Task SendWaitsForTheLogBeforeDelivering()
    {
        var f = new Fixture();
        f.Online(f.Target);
        var pending = new TaskCompletionSource();
        f.Store.NextRecord = pending.Task;
        await f.LogIn();

        var send = f.Communication.SendMessage(f.Sender.Client, f.Target.Habbo.Id, "hello", 1);
        Assert.False(send.IsCompleted);
        Assert.Empty(f.Target.Sent);
        Assert.Empty(f.Sender.Sent);

        pending.SetResult();
        await send;
        Assert.Single(f.Target.Sent);
        Assert.Single(f.Sender.Sent);
    }

    [Fact]
    public async Task LogFailureFailsTheAwaitedSendWithoutDeliveryOrReward()
    {
        var f = new Fixture();
        f.Online(f.Target);
        f.Store.NextRecord = Task.FromException(new InvalidOperationException("Injected log failure"));
        await f.LogIn();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => f.Communication.SendMessage(f.Sender.Client, f.Target.Habbo.Id, "hello", 1));

        Assert.Equal("Injected log failure", exception.Message);
        Assert.Empty(f.Target.Sent);
        Assert.Empty(f.Sender.Sent);
        Assert.Empty(f.Rewards);
    }

    [Fact]
    public async Task MutedOrBusyFriendsRejectTheMessageWithTheirErrorAndNothingIsLogged()
    {
        var f = new Fixture();
        f.Online(f.Target);
        await f.LogIn();

        f.Target.Habbo.TimeMuted = 60;
        await f.Communication.SendMessage(f.Sender.Client, f.Target.Habbo.Id, "muted", 1);
        f.Target.Habbo.TimeMuted = 0;
        f.Target.Habbo.AllowConsoleMessages = false;
        await f.Communication.SendMessage(f.Sender.Client, f.Target.Habbo.Id, "busy", 2);

        Assert.Empty(f.Store.Records);
        Assert.Empty(f.Target.Sent);
        Assert.Equal(new uint[] { ServerPacketHeader.InstantMessageErrorComposer, ServerPacketHeader.InstantMessageErrorComposer }, f.Sender.Sent.Select(packet => packet.Header));
        Assert.Equal(new[] { MessengerMessageErrorsUtility.GetMessageErrorPacketNum(MessengerMessageErrors.FriendMuted), MessengerMessageErrorsUtility.GetMessageErrorPacketNum(MessengerMessageErrors.FriendBusy) },
            f.Sender.Sent.Select(packet => BinaryPrimitives.ReadInt32BigEndian(packet.Payload.AsSpan(0, 4))));
    }

    [Fact]
    public async Task OwnedHabbiconReachesTheFriendAsAHabbiconAndCountsAsRecentlyUsed()
    {
        var f = new Fixture();
        f.Online(f.Target);
        await f.LogIn();

        await f.Communication.SendHabbicon(f.Sender.Client, f.Target.Habbo.Id, 61, 9);

        Assert.Equal((1, 2, new ConsoleContent(":toast_toast:", 61), false), Assert.Single(f.Store.Records));
        Assert.Equal(new object[] { 1, 1, 61, 0, "41", 0, 1, "Alice", "alice-look" }, ConsolePayload.NewConsole(f.Target.Only(ServerPacketHeader.NewConsoleMessageComposer)));
        Assert.Equal(new object[] { 2, 1, 61, 0, "41", 9, 1, "Alice", "alice-look" }, ConsolePayload.NewConsole(f.Sender.Only(ServerPacketHeader.NewConsoleMessageComposer)));
        Assert.Equal(new[] { 61 }, f.Habbicons.Used);
        Assert.Contains(f.Sender.Sent, packet => packet.Header == ServerPacketHeader.UserHabbiconsComposer);
        Assert.Empty(f.Rewards);
    }

    [Fact]
    public async Task HabbiconForAnOfflineFriendIsQueued()
    {
        var f = new Fixture();
        await f.LogIn();

        await f.Communication.SendHabbicon(f.Sender.Client, f.Target.Habbo.Id, 61, 9);

        Assert.Equal((1, 2, new ConsoleContent(":toast_toast:", 61), true), Assert.Single(f.Store.Records));
        Assert.Empty(f.Target.Sent);
        Assert.Equal(new object[] { 2, 1, 61, 0, "41", 9, 1, "Alice", "alice-look" }, ConsolePayload.NewConsole(f.Sender.Only(ServerPacketHeader.NewConsoleMessageComposer)));
    }

    [Theory]
    [InlineData(62)] // Not owned.
    [InlineData(71)] // Only claimable.
    [InlineData(999)] // Unknown.
    [InlineData(0)]
    public async Task AHabbiconTheSenderDoesNotOwnIsNeitherSentNorLogged(int habbiconId)
    {
        var f = new Fixture();
        f.Online(f.Target);
        await f.LogIn();

        await f.Communication.SendHabbicon(f.Sender.Client, f.Target.Habbo.Id, habbiconId, 9);

        Assert.Empty(f.Store.Records);
        Assert.Empty(f.Target.Sent);
        Assert.Empty(f.Sender.Sent);
        Assert.Empty(f.Habbicons.Used);
    }

    [Fact]
    public async Task AHabbiconForSomeoneWhoIsNotAFriendGetsTheNotFriendError()
    {
        var f = new Fixture();
        await f.LogIn();

        await f.Communication.SendHabbicon(f.Sender.Client, 99, 61, 9);

        Assert.Empty(f.Store.Records);
        Assert.Equal(ServerPacketHeader.InstantMessageErrorComposer, Assert.Single(f.Sender.Sent).Header);
        Assert.Equal(MessengerMessageErrorsUtility.GetMessageErrorPacketNum(MessengerMessageErrors.NotFriends), BinaryPrimitives.ReadInt32BigEndian(f.Sender.Sent[0].Payload.AsSpan(0, 4)));
    }

    [Fact]
    public async Task HistoryWithoutAMessageIdReturnsTheNewestPage()
    {
        var f = new Fixture();
        await f.LogIn();
        f.Store.HistoryResult = [
            new ConsoleMessage(10, 2, "Bob", "bob-look", new ConsoleContent("first"), 120),
            new ConsoleMessage(11, 1, "Alice", "alice-look", new ConsoleContent(":toast_toast:", 61), 60),
        ];

        await f.Communication.SendHistory(f.Sender.Client, 2, "");

        Assert.Equal((1, 2, 0, 50), Assert.Single(f.Store.HistoryCalls));
        var (chatId, messages) = ConsolePayload.History(f.Sender.Only(ServerPacketHeader.ConsoleMessageHistoryComposer));
        Assert.Equal(2, chatId);
        Assert.Equal(new[]
        {
            new object[] { 2, "Bob", "bob-look", 0, "first", 120, "10" },
            new object[] { 1, "Alice", "alice-look", 1, 61, 60, "11" },
        }, messages);
    }

    [Fact]
    public async Task HistoryWithAMessageIdPagesOlderMessages()
    {
        var f = new Fixture();
        await f.LogIn();

        await f.Communication.SendHistory(f.Sender.Client, 2, "41");

        Assert.Equal((1, 2, 41, 50), Assert.Single(f.Store.HistoryCalls));
        var (chatId, messages) = ConsolePayload.History(f.Sender.Only(ServerPacketHeader.ConsoleMessageHistoryComposer));
        Assert.Equal(2, chatId);
        Assert.Empty(messages);
    }

    [Theory]
    [InlineData(2, "abc")]
    [InlineData(2, "0")]
    [InlineData(2, "-5")]
    [InlineData(99, "")] // Not a friend.
    public async Task HistoryForAnInvalidMessageIdOrANonFriendIsEmptyWithoutReadingTheLog(int chatId, string messageId)
    {
        var f = new Fixture();
        await f.LogIn();

        await f.Communication.SendHistory(f.Sender.Client, chatId, messageId);

        Assert.Empty(f.Store.HistoryCalls);
        var (pageChatId, messages) = ConsolePayload.History(f.Sender.Only(ServerPacketHeader.ConsoleMessageHistoryComposer));
        Assert.Equal(chatId, pageChatId);
        Assert.Empty(messages);
    }

    private sealed class Fixture
    {
        public readonly GameClientManager Clients = new(null!, null!);
        public readonly Participant Sender = new(1, "Alice", 2, "Bob");
        public readonly Participant Target = new(2, "Bob", 1, "Alice");
        public readonly RecordingConsoleStore Store = new();
        public readonly HabbiconTestSupport.Service Habbicons = new();
        public readonly List<string> Rewards = [];
        public readonly MessengerCommunicationService Communication;

        public Fixture()
        {
            var loader = Fake<IMessengerDataLoader>((method, _) => throw new NotSupportedException(method.Name));
            var filter = Fake<IWordFilterManager>((method, args) => method.Name == nameof(IWordFilterManager.CheckMessage) ? args![0] : throw new NotSupportedException(method.Name));
            var rewards = Fake<IRewardTrackManager>((method, args) =>
            {
                Rewards.Add($"{method.Name} {args![1]}");

                return null;
            });
            Communication = new MessengerCommunicationService(
                filter,
                loader,
                Store,
                Habbicons,
                Fake<IQuestManager>((method, _) => throw new NotSupportedException(method.Name)),
                rewards,
                new MessengerCommunicationOutput(),
                new MessengerFriendMutationService(loader, new AccountSessionGate(), Clients),
                Clients);
            Clients.RegisterClient(Sender.Client, Sender.Habbo.Id, Sender.Habbo.Username);
        }

        public void Online(Participant participant) => Clients.RegisterClient(participant.Client, participant.Habbo.Id, participant.Habbo.Username);

        public async Task LogIn()
        {
            var synchronizer = new MessengerEventSynchronizer(Clients);
            await synchronizer.UserLoggedIn(Sender.Habbo);
            await synchronizer.UserLoggedIn(Target.Habbo);
            Sender.Sent.Clear();
            Target.Sent.Clear();
        }
    }

    private static T Fake<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, MessengerCommunicationServiceTests.ServiceProxy>();
        ((MessengerCommunicationServiceTests.ServiceProxy)(object)proxy).Handler = handler;

        return proxy;
    }

    private sealed class Participant
    {
        public Participant(int id, string username, int friendId, string friendName)
        {
            Messenger = new HabboMessenger(new() { [friendId] = new MessengerBuddy { Id = friendId, Username = friendName } }, [], [], TimeProvider.System);
            Client = new FlashGameClient(TestGameServer.Instance, new FlashPacketFactory(), TestLogging.GameClient)
            {
                Revision = new Revision
                {
                    InternalIdToOutgoingIdMapping = typeof(ServerPacketHeader).GetFields(BindingFlags.Public | BindingFlags.Static)
                    .Where(field => field.FieldType == typeof(uint)).Select(field => (uint)field.GetValue(null)!).Where(headerId => headerId > 0).Distinct().ToDictionary(headerId => headerId, headerId => headerId)
                },
                SendCallback = args =>
                {
                    var bytes = args.MemoryBuffer.Span.Slice(args.Offset, args.Count).ToArray();
                    Sent.Add((BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(4, 2)), bytes[6..]));

                    return true;
                }
            };
            Habbo = new Habbo { Id = id, Username = username, Look = username.ToLowerInvariant() + "-look", Messenger = Messenger, Client = Client, AllowConsoleMessages = true };
            Client.SetHabbo(Habbo);
        }

        public FlashGameClient Client { get; }
        public Habbo Habbo { get; }
        public HabboMessenger Messenger { get; }
        public List<(uint Header, byte[] Payload)> Sent { get; } = [];

        public byte[] Only(uint header) => Assert.Single(Sent, packet => packet.Header == header).Payload;
    }
}
