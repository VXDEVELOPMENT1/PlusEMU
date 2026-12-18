using Plus.Communication.Packets.Incoming.Rooms.Engine;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Polls;
using Plus.HabboHotel.Users;
using Plus.Plugins;
using Plus.Tests.Plugins;
using Xunit;

namespace Plus.Tests;

// The places in the game that tell plugins what happens in a room and ask them first.
public partial class PlacedFurniRoomTests
{
    private (GamePlugins Plugins, RecordingPluginEvents Events) PluginsInTheRoom()
    {
        var events = new RecordingPluginEvents();
        var plugins = new GamePlugins();
        plugins.Attach(events);
        Set("_plugins", plugins);
        _room.Name = "Lobby";

        return (plugins, events);
    }

    [Fact]
    public void AVisitorWhoEntersAndLeavesIsToldToThePlugins()
    {
        PrepareSpeech(new SpeechClock());
        var (plugins, events) = PluginsInTheRoom();
        var visitorClient = new TestClient();
        visitorClient.SetHabbo(new Habbo { Id = 8, Username = "guest", Look = "look-8", Gender = "F", Motto = "hi", CurrentRoom = _room, Access = UserAccess.Empty });
        visitorClient.GetHabbo().IgnoresComponent = new([]);
        visitorClient.GetHabbo().HabboStats = new(0, 0, 0, 0, 0, 0, 0, 0, 0, "");
        typeof(RoomUserManager).GetField("_rewards", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(_room.GetRoomUserManager(), new TestRewardProgress());
        var quests = Proxy<IQuestManager>((method, _) => throw new InvalidOperationException(method));
        var polls = Proxy<IRoomPollService>((method, _) => method == nameof(IRoomPollService.Offer) ? null : throw new InvalidOperationException(method));
        var knewTheRoom = false;
        plugins.PlayerLoggedIn(visitorClient.GetHabbo());
        events.Told = line => knewTheRoom |= line.StartsWith("enter") && visitorClient.Sent.Contains(ServerPacketHeader.RoomEntryInfoComposer);

        new RoomEntryService(quests, TimeProvider.System, polls, EntryWordQuiz).Enter(visitorClient);

        Assert.Equal(["login 8 guest look-8 F hi room 0", "enter 8 room 42 Lobby owner 7 owner"], events.Seen);
        Assert.True(knewTheRoom);

        _room.GetRoomUserManager().RemoveUserFromRoom(visitorClient, true, false);

        Assert.Equal(["login 8 guest look-8 F hi room 0", "enter 8 room 42 Lobby owner 7 owner", "leave 8 room 42"], events.Seen);
    }

    [Fact]
    public async Task APluginIsAskedBeforeAPlayerWalksAndCanStopTheWalk()
    {
        var (clock, manager) = GridRoom();
        var actor = ExecutorActor(2, 1);
        var (plugins, events) = PluginsInTheRoom();
        events.Walk = (x, y) => new((x, y) == (3, 3), "");
        var move = new MoveAvatarEvent(new RoomAvatarActionService(TimeProvider.System, null!, null!, plugins));

        await move.Parse(_client, ClientPacket(3, 3));
        RunRoom(manager, clock, clock.Ms + 2000, period: 25);

        Assert.Equal((2, 1), (actor.X, actor.Y));

        await move.Parse(_client, ClientPacket(0, 1));
        RunRoom(manager, clock, clock.Ms + 2000, period: 25);

        Assert.Equal((0, 1), (actor.X, actor.Y));
        Assert.Equal(["walk 7 room 42 2,1 to 3,3", "walk 7 room 42 2,1 to 0,1"], events.Seen);
    }

    [Fact]
    public async Task APlayerWhoseWalkAPluginStopsGetsTheReason()
    {
        GridRoom();
        ExecutorActor(2, 1);
        var (plugins, events) = PluginsInTheRoom();
        events.Walk = (_, _) => new(true, "Wait for the game to start.");
        _client.GetHabbo().Client = _client;
        _client.Packets.Clear();

        await new MoveAvatarEvent(new RoomAvatarActionService(TimeProvider.System, null!, null!, plugins)).Parse(_client, ClientPacket(3, 3));

        Assert.Equal(["Wait for the game to start."], ChatTexts(_client, ServerPacketHeader.WhisperComposer));
    }

    [Fact]
    public async Task AReasonThatIsTooLongIsCutBeforeThePlayerGetsIt()
    {
        GridRoom();
        ExecutorActor(2, 1);
        var (plugins, events) = PluginsInTheRoom();
        events.Walk = (_, _) => new(true, new string('r', 5000));
        _client.GetHabbo().Client = _client;
        _client.Packets.Clear();

        await new MoveAvatarEvent(new RoomAvatarActionService(TimeProvider.System, null!, null!, plugins)).Parse(_client, ClientPacket(3, 3));

        Assert.Equal(512, Assert.Single(ChatTexts(_client, ServerPacketHeader.WhisperComposer)).Length);
    }

    [Fact]
    public async Task AWalkThatStartsWithAClickOnAFurniAlsoAsksPlugins()
    {
        var (clock, manager) = GridRoom();
        var actor = ExecutorActor(2, 3);
        var vending = VendingMachine();
        var (_, events) = PluginsInTheRoom();
        events.Walk = (_, _) => new(true, "");
        var use = new UseFurnitureEvent(new FurnitureUseService(new FurnitureUseStore(_database), Proxy<IQuestManager>((_, _) => null)));

        await use.Parse(_room, _client, ClientPacket((int)vending.Id, 0));
        RunRoom(manager, clock, clock.Ms + 2000, period: 25);

        Assert.Equal((2, 3), (actor.X, actor.Y));
        Assert.Equal(["walk 7 room 42 2,3 to 2,1"], events.Seen);
    }

    [Fact]
    public async Task AClickThatStartsNoWalkDoesNotAskPlugins()
    {
        GridRoom();
        var actor = ExecutorActor(2, 1);
        var (plugins, events) = PluginsInTheRoom();
        var move = new MoveAvatarEvent(new RoomAvatarActionService(TimeProvider.System, null!, null!, plugins));

        await move.Parse(_client, ClientPacket(2, 1));
        await move.Parse(_client, ClientPacket(50, 50));
        actor.CanWalk = false;
        await move.Parse(_client, ClientPacket(3, 3));

        Assert.Empty(events.Seen);
    }
}
