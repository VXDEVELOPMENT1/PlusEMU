using System.Buffers.Binary;
using System.Reflection;
using Plus.Communication.Packets.Incoming.Rooms.Engine;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms;
using Xunit;

namespace Plus.Tests;

// Control User Camera runs first in its firing, and the control blocks walking and furni use.
public partial class PlacedFurniRoomTests
{
    private const uint CineSwitch = 1138;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public async Task ControlCameraRunsBeforeTheOtherCinematicEffectsOfItsFiring(int seed)
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        typeof(WiredStackEngine).GetField("_effectOrderRandom", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(EngineOf(_room.GetWired()), new Random(seed));
        await CineStack(0, "all", ("wf_act_cine_zoom_camera", [2000, 300]), ("wf_act_cine_camera_fx", [4, 2000, 80, 0]),
            ("wf_act_cine_darkness", [0, 0, 70, -20, 0, 3, -20, 0, 1, 1, 1]), ("wf_act_cine_control_camera", [0, 1, 0, 150, 600, 0, 1, 1, 0, 0]));

        Say(visitor, "all");

        var ops = CinematicOps(visitorClient);
        Assert.Equal(4, ops.Length);
        Assert.StartsWith("76 ", ops[0]);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task AControlledUserWalksOnlyWhenTheControlAllowsWalking(int allowWalk, bool walks)
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [allowWalk, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        Say(visitor, "go");

        while (visitor.Movement.Commands.Read() != null) { }

        await new MoveAvatarEvent(new RoomAvatarActionService(TimeProvider.System, null!, null!)).Parse(visitorClient, ClientPacket(2, 3));

        Assert.Equal(walks, visitor.Movement.Commands.Read() != null);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(1, "1")]
    public async Task AControlledUserUsesFurniOnlyWhenTheControlAllowsIt(int allowUse, string state)
    {
        var (_, owner, _, _, _) = CinematicRoom();
        var item = Furni(CineSwitch, InteractionType.CameraDisabler, WiredBoxType.None);
        item.ExtraData = new Plus.HabboHotel.Items.DataFormat.LegacyDataFormat { Data = "0" };
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, item, 0, 3, 0, true, false, false));
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, allowUse, 0, 1, 0, 0]));
        Say(owner, "go");

        new FurnitureUseService(new FurnitureUseStore(_database), Proxy<IQuestManager>((_, _) => null)).Use(_room, _client, new(CineSwitch, 0));

        Assert.Equal(state, item.LegacyDataString);
    }

    [Theory]
    [InlineData("wf_act_cine_control_camera", new[] { 0, 0, 0, 200, 800, 0, 1, 0, 0, 0 }, 3051)]
    [InlineData("wf_cnd_cine_camera_controlled", new int[0], 3052)]
    [InlineData("wf_cnd_cine_no_camera_control", new int[0], 3052)]
    public async Task AnUnknownUserSourceIsReportedWithTheNumberOfItsSaveType(string name, int[] ints, int saveType)
    {
        CinematicRoom();
        PlaceSavedBox(CineBox, name, 0, 0, 1);

        await SaveCine(CineBox, name, ints, users: [5]);

        var report = Assert.Single(_client.Packets, packet => packet.Header == ServerPacketHeader.ErrorReportComposer);
        Assert.Equal((saveType, 1), (BinaryPrimitives.ReadInt32BigEndian(report.Body), BinaryPrimitives.ReadInt32BigEndian(report.Body.AsSpan(4))));
    }

    [Fact]
    public void OnlyTheSpeakerGetsTheTrackingIdOfAPublicChat()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();

        visitor.OnChat(0, "hello", false, 7);

        Assert.Equal((7, -1), (TrackingId(visitorClient), TrackingId(_client)));
    }

    private static int TrackingId(TestClient client)
    {
        var chat = Assert.Single(client.Packets, packet => packet.Header == ServerPacketHeader.ChatComposer);
        var text = 4 + 2 + BinaryPrimitives.ReadInt16BigEndian(chat.Body.AsSpan(4));

        return BinaryPrimitives.ReadInt32BigEndian(chat.Body.AsSpan(text + 12));
    }

    [Fact]
    public async Task ASpeechTextIsWordFilteredAtSave()
    {
        CinematicRoom();
        PlaceSavedBox(CineBox, "wf_act_cine_speech", 0, 0, 1);
        var filter = Proxy<Plus.HabboHotel.Rooms.Chat.Filter.IWordFilterManager>((_, arguments) => string.Join(' ', ((string)arguments![0]!).Split(' ').Select(word => word == "secret" ? "bobba" : word)));
        var service = new WiredConfigurationService(TestWiredConfigurationStore.Instance, null!, filter, TestLogging.For<WiredConfigurationService>(), new EverySaveInItsOwnSlot());

        Assert.Equal("saved", await SaveCine(CineBox, "wf_act_cine_speech", [1, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 3], "a secret\nplan", service: service));

        Assert.True(_room.GetWired().TryGet(CineBox, out var box));
        Assert.Equal("a bobba\nplan", ((IWiredConfiguredItem)box).Configuration.Text);
    }

    [Fact]
    public void AControlGivenDuringTheLeaveIsGoneWhenTheUserComesBack()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        _room.GetRoomUserManager().RemoveUserFromRoom(visitorClient, true, false);
        wired.ControlCamera(visitor, new(800, false, false, false, false));

        visitorClient.GetHabbo().CurrentRoom = _room;
        Assert.True(_room.GetRoomUserManager().AddAvatarToRoom(visitorClient));

        var returned = Assert.IsType<RoomUser>(_room.GetRoomUserManager().GetRoomUserByHabbo(visitorClient.GetHabbo().Id));
        Assert.False(wired.IsCameraControlled(returned));
        Assert.False(wired.ChatBlockedByCamera(returned));
        Assert.False(wired.WalkBlockedByCamera(returned));
        Assert.False(wired.FurniUseBlockedByCamera(returned));
    }

    [Theory]
    [InlineData(false, "0", "0", false)]
    [InlineData(true, "1", "1", true)]
    public void DiceAndGatesFollowTheFurniUseOfTheCameraControl(bool allowUse, string rolled, string turnedOff, bool walks)
    {
        var (wired, owner, _, _, _) = CinematicRoom();
        var dice = UsedFurni(CineSwitch, InteractionType.CameraDisabler, 0, 3);
        var off = UsedFurni(CineSwitch + 1, InteractionType.CameraDisabler, 1, 2);
        var gate = UsedFurni(CineSwitch + 2, InteractionType.OneWayGate, 2, 2);
        wired.ControlCamera(owner, new(800, false, true, true, allowUse));
        var use = new FurnitureUseService(new FurnitureUseStore(_database), Proxy<IQuestManager>((_, _) => null));

        use.RollDice(_room, _client, new(dice.Id, 0));
        use.TurnOffDice(_room, _client, off.Id);
        use.UseOneWayGate(_room, _client, gate.Id);

        Assert.Equal((rolled, turnedOff, walks), (dice.LegacyDataString, off.LegacyDataString, owner.Movement.Commands.Read() != null));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task SeedsAndMysteryBoxesFollowTheFurniUseOfTheCameraControl(bool allowUse, int uses)
    {
        var (wired, owner, _, _, _) = CinematicRoom();
        wired.ControlCamera(owner, new(800, false, true, true, allowUse));
        var (planted, opened) = (0, 0);
        var seeds = Proxy<Plus.HabboHotel.Rooms.AI.MonsterPlants.IMonsterPlantSeedService>((_, _) => { planted++; return false; });
        var boxes = Proxy<Plus.HabboHotel.Items.MysteryBoxes.IMysteryBoxService>((_, _) => { opened++; return true; });

        await new Plus.Communication.Packets.Incoming.Rooms.Engine.UseFurnitureEvent(null!, seeds, boxes)
            .Parse(_client, ClientPacket((int)CineSwitch, 0));

        Assert.Equal((uses, uses), (planted, opened));
    }

    private Item UsedFurni(uint id, InteractionType type, int x, int y)
    {
        var item = Furni(id, type, WiredBoxType.None);
        item.ExtraData = new Plus.HabboHotel.Items.DataFormat.LegacyDataFormat { Data = "0" };
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, item, x, y, 0, true, false, false));

        return item;
    }
}
