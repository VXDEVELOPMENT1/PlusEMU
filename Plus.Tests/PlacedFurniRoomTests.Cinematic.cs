using Plus.Communication.Flash;
using Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Cinematic;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Variables;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Instance;
using Plus.HabboHotel.Users.Effects;
using Xunit;

namespace Plus.Tests;

// The cinematic boxes send camera operations to their affected users, the user effect boxes and conditions work on the avatar
// effect, Play Trax Sound sends a sample id and Set Speech Visibility limits who sees the triggering speech.
public partial class PlacedFurniRoomTests
{
    private const uint CineSay = 1100, CineBox = 1110, CineFurni = 1130, CineFurni2 = 1131, CinePad = 1132, CineText = 1140;

    [Fact]
    public async Task ControlCameraSendsItsSavedFlagsOnlyToTheAffectedUser()
    {
        var (wired, owner, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [1, 0, 1, 300, 500, 0, 1, 1, 0, 0]));

        Say(visitor, "go");

        Assert.Equal(["76 1,0,1,300,500,0,1,1,0,0"], CinematicOps(visitorClient));
        Assert.Empty(CinematicOps(_client));
        Assert.True(wired.IsCameraControlled(visitor));
        Assert.False(wired.IsCameraControlled(owner));
    }

    [Fact]
    public async Task StopCameraReleasesTheControl()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await CineStack(1, "stop", ("wf_act_cine_stop_camera", [400, 1]));
        Say(visitor, "go");
        visitorClient.Packets.Clear();

        Say(visitor, "stop");

        Assert.Equal(["70 400,1"], CinematicOps(visitorClient));
        Assert.False(wired.IsCameraControlled(visitor));
    }

    [Fact]
    public async Task CameraOnlyOperationsNeedTheCameraControl()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "shake", ("wf_act_cine_camera_shake", [1000, 8]), ("wf_act_cine_zoom_camera", [300, 400]));
        await CineStack(1, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));

        Say(visitor, "shake");
        Assert.Empty(CinematicOps(visitorClient));
        Assert.Equal(1, ErrorCount(wired, "CAMERA_NOT_CONTROLLED"));

        Say(visitor, "go");
        visitorClient.Packets.Clear();
        Say(visitor, "shake");
        Assert.Equal(["71 1000,8", "74 300,400"], CinematicOps(visitorClient).Order());
        Assert.Equal(1, ErrorCount(wired, "CAMERA_NOT_CONTROLLED"));
    }

    [Fact]
    public async Task CameraFxWorksWithoutControlExceptDizzyBlindAndBlur()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "fx", ("wf_act_cine_camera_fx", [0, 1000, 50, 0]), ("wf_act_cine_camera_fx", [2, 0, 60, 0]),
            ("wf_act_cine_camera_fx", [3, 1000, 70, 0]), ("wf_act_cine_camera_fx", [9, 0, 80, 0]), ("wf_act_cine_camera_fx", [5, 2000, 90, 1]));

        Say(visitor, "fx");

        Assert.Equal(["75 0,1000,50,0", "75 5,2000,90,1"], CinematicOps(visitorClient).Order());
        Assert.Equal(1, ErrorCount(wired, "CAMERA_NOT_CONTROLLED"));
    }

    [Fact]
    public async Task TheOperationsOfOneStackGoOutInOnePacket()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "all", ("wf_act_cine_control_camera", [0, 1, 0, 150, 600, 0, 1, 1, 0, 0]), ("wf_act_cine_zoom_camera", [2000, 300]),
            ("wf_act_cine_camera_fx", [4, 2000, 80, 0]), ("wf_act_cine_darkness", [0, 0, 70, -20, 0, 3, -20, 0, 1, 1, 1]));

        Say(visitor, "all");

        Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.CinematicWiredComposer);
        Assert.Equal(4, CinematicOps(visitorClient).Length);
    }

    [Fact]
    public async Task StopIsSentEvenWithoutControl()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "stop", ("wf_act_cine_stop_camera", [400, 1]));

        Say(visitor, "stop");

        Assert.Equal(["70 400,1"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task WithoutTheChatBarTheRoomIgnoresTheChatOfAControlledUser()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 0, 0, 200, 800, 0, 1, 0, 0, 0]));
        await CineStack(1, "zoom", ("wf_act_cine_zoom_camera", [300, 400]));
        Say(visitor, "go");
        ClearPackets(visitorClient);

        Say(visitor, "zoom");

        Assert.Empty(CinematicOps(visitorClient));
        Assert.Empty(ChatTexts(_client, ServerPacketHeader.ChatComposer));
    }

    [Fact]
    public async Task WithTheChatBarAControlledUserKeepsTalking()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 1, 1, 0, 0]));
        await CineStack(1, "zoom", ("wf_act_cine_zoom_camera", [300, 400]));
        Say(visitor, "go");
        ClearPackets(visitorClient);

        Say(visitor, "zoom");

        Assert.Equal(["74 300,400"], CinematicOps(visitorClient));
        Assert.Equal(["zoom"], ChatTexts(_client, ServerPacketHeader.ChatComposer));
    }

    [Fact]
    public async Task MoveCameraSendsThePositionAndIdOfTheTargetFurni()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await CineStack(1, "move", ("wf_act_cine_move_camera", [800, 3, 0], [CineFurni]));
        Say(visitor, "go");
        visitorClient.Packets.Clear();

        Say(visitor, "move");

        Assert.Equal(["72 800,3,2000,1000,0,10,1130"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task MoveCameraAndFollowSendTheTargetUserAsItsRoomIndex()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await CineStack(1, "move", ("wf_act_cine_move_camera", [500, 1, 1], []));
        await CineStack(2, "follow", ("wf_act_cine_follow_object", [1], []));
        Say(visitor, "go");
        visitorClient.Packets.Clear();

        Say(visitor, "move");
        Say(visitor, "follow");

        Assert.Equal([$"72 500,1,1000,3000,0,100,{visitor.VirtualId}", $"73 100,{visitor.VirtualId}"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task FollowObjectSendsTheTargetFurni()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await CineStack(1, "follow", ("wf_act_cine_follow_object", [0], [CineFurni]));
        Say(visitor, "go");
        visitorClient.Packets.Clear();

        Say(visitor, "follow");

        Assert.Equal(["73 10,1130"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task DarknessWorksWithoutControlAndDarkensTheWholeScreenWithoutATarget()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "dark", ("wf_act_cine_darkness", [0, 0, 60, -10, 0, 4, -10, 1, 2, 1, 0]));

        Say(visitor, "dark");

        Assert.Equal(["79 0,60,4,1,2,1,100,-1"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task DarknessSendsItsSpotlightTarget()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "dark", ("wf_act_cine_darkness", [0, 0, 80, -10, 0, 3, -10, 3, 0, 0, 1]));
        await CineStack(1, "off", ("wf_act_cine_darkness", [1, 0, 80, -10, 0, 3, -10, 0, 0, 1, 0]));

        Say(visitor, "dark");
        Say(visitor, "off");

        Assert.Equal([$"79 0,80,3,3,0,0,100,{visitor.VirtualId}", "79 1,80,3,0,0,1,100,-1"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task SpeechNeedsControlAndNumbersEachSpeech()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await CineStack(1, "talk", ("wf_act_cine_speech", [1, 1, 4000, 1, 0, 1000, 0, 0, 0, -10, 0, 0], "Hello"));
        await CineStack(2, "card", ("wf_act_cine_speech", [0, 0, 4000, 0, 1, 1500, 0, 0, 0, -10, 1, 0], "Look", [CineFurni]));

        Say(visitor, "talk");
        Assert.Empty(CinematicOps(visitorClient));

        Say(visitor, "go");
        visitorClient.Packets.Clear();
        Say(visitor, "talk");
        Say(visitor, "card");

        Assert.Equal([$"80 100,{visitor.VirtualId},4000,1,-1,1,0 'Hello'", "80 10,1130,0,0,1500,2,1 'Look'"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task SpeechSendsItsTextWithoutPlaceholders()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 1, 1, 0, 0]));
        await CineStack(1, "talk", ("wf_act_cine_speech", [1, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 3], "Hello %username%"));
        Say(visitor, "go");
        visitorClient.Packets.Clear();

        Say(visitor, "talk");

        Assert.Equal([$"80 100,{visitor.VirtualId},0,1,1000,1,0 'Hello %username%'"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task AViewerHasAtMostTwentyCardsAReplaceIsAllowedAndStopFreesThem()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        var speakers = Enumerable.Range(0, 21).Select(index => 1200u + (uint)index).ToArray();

        foreach (var speaker in speakers) {
            Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, Furni(speaker, InteractionType.None, WiredBoxType.None), 2, 2, 0, true, false, false));
        }

        int[] furniSpeech = [0, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 3];
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 1, 1, 0, 0]));
        await CineStack(1, "many", ("wf_act_cine_speech", furniSpeech, "Hi", speakers[..20]));
        await CineStack(2, "one", ("wf_act_cine_speech", furniSpeech, "Hi", [speakers[20]]));
        await CineStack(3, "again", ("wf_act_cine_speech", furniSpeech, "Hi", [speakers[0]]));
        Say(visitor, "go");
        Say(visitor, "many");
        Assert.Equal(20, CinematicOps(visitorClient).Count(op => op.StartsWith("80 ", StringComparison.Ordinal)));
        visitorClient.Packets.Clear();

        Say(visitor, "one");
        Assert.Empty(CinematicOps(visitorClient));
        Assert.Equal(1, ErrorCount(wired, "CINEMATIC_SPEECH_LIMIT"));

        Say(visitor, "again");
        Assert.Equal([$"80 10,{speakers[0]},0,1,1000,21,0 'Hi'"], CinematicOps(visitorClient));

        wired.ReleaseCamera(visitor);
        Say(visitor, "go");
        visitorClient.Packets.Clear();
        Say(visitor, "one");
        Assert.Equal([$"80 10,{speakers[20]},0,1,1000,22,0 'Hi'"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task CloseSpeechClosesTheCardOfItsSpeaker()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await CineStack(1, "close", ("wf_act_cine_close_speech", [0], [CineFurni]));
        await CineStack(2, "card", ("wf_act_cine_speech", [0, 0, 4000, 0, 1, 1500, 0, 0, 0, -10, 1, 0], "Look", [CineFurni]));
        Say(visitor, "go");
        Say(visitor, "card");
        visitorClient.Packets.Clear();

        Say(visitor, "close");

        Assert.Equal(["86 10,1130"], CinematicOps(visitorClient));
    }

    [Fact]
    public async Task SkipReleasesTheCameraAndFiresTheSkipTrigger()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 0, 0, 200, 800, 0, 1, 0, 0, 0]));
        await SkipStack(1);
        Say(visitor, "go");
        visitorClient.Packets.Clear();

        await new SkipCinematicCameraEvent().Parse(visitorClient, ClientPacket());
        RunGroupCycle();

        Assert.Equal(["70 800,0"], CinematicOps(visitorClient));
        Assert.Contains("SKIPPED", GroupMessages(visitorClient));
        Assert.False(wired.IsCameraControlled(visitor));
    }

    [Fact]
    public async Task SkipIsRefusedWhenTheBoxDoesNotAllowItAndTheUserCannotEditWired()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await SkipStack(1);
        Say(visitor, "go");
        visitorClient.Packets.Clear();

        await new SkipCinematicCameraEvent().Parse(visitorClient, ClientPacket());
        RunGroupCycle();

        Assert.Empty(CinematicOps(visitorClient));
        Assert.DoesNotContain("SKIPPED", GroupMessages(visitorClient));
        Assert.True(wired.IsCameraControlled(visitor));
    }

    [Fact]
    public async Task AUserWhoCanEditWiredMaySkipAnyControl()
    {
        var (wired, owner, _, _, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await SkipStack(1);
        Say(owner, "go");
        _client.Packets.Clear();

        await new SkipCinematicCameraEvent().Parse(_client, ClientPacket());
        RunGroupCycle();

        Assert.Equal(["70 800,0"], CinematicOps(_client));
        Assert.Contains("SKIPPED", GroupMessages(_client));
        Assert.False(wired.IsCameraControlled(owner));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task APlaytestingEditorMaySkipOnlyWhenTheBoxAllowsIt(int allowSkip, bool skipped)
    {
        var (wired, owner, _, _, _) = CinematicRoom();
        _client.GetHabbo().WiredPreferences = _client.GetHabbo().WiredPreferences with { PlayTestMode = true };
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, allowSkip, 1, 0, 0]));
        await SkipStack(1);
        Say(owner, "go");
        _client.Packets.Clear();

        await new SkipCinematicCameraEvent().Parse(_client, ClientPacket());
        RunGroupCycle();

        Assert.Equal(skipped ? ["70 800,0"] : [], CinematicOps(_client));
        Assert.Equal(skipped, GroupMessages(_client).Contains("SKIPPED"));
        Assert.Equal(!skipped, wired.IsCameraControlled(owner));
    }

    [Fact]
    public async Task SkipWithoutControlDoesNothing()
    {
        var (_, _, _, visitorClient, _) = CinematicRoom();
        await SkipStack(1);

        await new SkipCinematicCameraEvent().Parse(visitorClient, ClientPacket());
        RunGroupCycle();

        Assert.Empty(CinematicOps(visitorClient));
        Assert.DoesNotContain("SKIPPED", GroupMessages(visitorClient));
    }

    [Fact]
    public async Task TheCameraConditionsReadTheControlOfTheUser()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await ConditionStack(1, "check", "wf_cnd_cine_camera_controlled", [], [], "CONTROLLED");
        await ConditionStack(2, "check", "wf_cnd_cine_no_camera_control", [], [], "FREE");

        Say(visitor, "check");
        Assert.Equal(["FREE"], CineMessages(visitorClient));

        Say(visitor, "go");
        visitorClient.Packets.Clear();
        Say(visitor, "check");
        Assert.Equal(["CONTROLLED"], CineMessages(visitorClient));
    }

    [Fact]
    public async Task LeavingTheRoomEndsTheControl()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        Say(visitor, "go");

        _room.GetRoomUserManager().RemoveUserFromRoom(visitorClient, true, false);

        Assert.False(wired.IsCameraControlled(visitor));
    }

    [Fact]
    public async Task UserWalksToFurniOnlyWhileTheCameraIsControlled()
    {
        var (_, _, visitor, _, _) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 0, 1, 0, 0]));
        await CineStack(1, "walk", ("wf_act_user_walk_to_furni", [], [CinePad]));

        Say(visitor, "walk");
        Assert.Null(visitor.Movement.Commands.Read());

        Say(visitor, "go");
        Say(visitor, "walk");
        var walk = Assert.IsType<Plus.HabboHotel.Rooms.PathFinding.MoveCommand>(visitor.Movement.Commands.Read());
        Assert.Equal((3, 3), (walk.X, walk.Y));
    }

    [Fact]
    public async Task PlayTraxSoundNeedsItsPackInTheRoomToSave()
    {
        CinematicRoom();
        PlaceSavedBox(CineBox, "wf_act_play_trax_sound", 0, 0, 1);

        Assert.Equal(WiredCinematicRules.TraxPackNotInRoom, await SaveCine(CineBox, "wf_act_play_trax_sound", [80, 0, 1, -10, 0, 0]));
        Assert.Equal("saved", await SaveCine(CineBox, "wf_act_play_trax_sound", [80, 0, 1, -10, 1, 0]));

        PlaceTraxPack(1134, 80, 3, 2);
        Assert.Equal("saved", await SaveCine(CineBox, "wf_act_play_trax_sound", [80, 0, 1, -10, 0, 0]));
    }

    [Fact]
    public async Task PlayTraxSoundSendsTheSampleToEveryoneOrToTheChosenUsers()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        PlaceTraxPack(1134, 80, 3, 2);
        PlaceTraxPack(1135, 81, 0, 1);
        await CineStack(0, "all", ("wf_act_play_trax_sound", [80, 0, 3, -10, 0, 0]));
        await CineStack(1, "me", ("wf_act_play_trax_sound", [80, 0, 9, -10, 0, 1]));
        await CineStack(2, "furni", ("wf_act_play_trax_sound", [80, 0, 2, -10, 1, 0], [1135u]));

        Say(visitor, "all");
        Assert.Equal(["42 739"], TraxSamples(visitorClient));
        Assert.Equal(["42 739"], TraxSamples(_client));

        ClearPackets(visitorClient);
        Say(visitor, "me");
        Assert.Equal(["42 745"], TraxSamples(visitorClient));
        Assert.Empty(TraxSamples(_client));

        ClearPackets(visitorClient);
        Say(visitor, "furni");
        Assert.Equal(["42 747"], TraxSamples(visitorClient));
    }

    [Fact]
    public async Task PlayTraxSoundLogsAPackThatLeftTheRoom()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        PlaceTraxPack(1134, 80, 3, 2);
        await CineStack(0, "play", ("wf_act_play_trax_sound", [80, 0, 1, -20, 0, 0]));
        _room.GetRoomItemHandler().GetItem(1134)!.Definition.ItemName = "plain";

        Say(visitor, "play");

        Assert.Empty(TraxSamples(visitorClient));
        Assert.Equal(1, ErrorCount(wired, "TRAX_PACK_NOT_IN_ROOM"));
    }

    [Fact]
    public async Task ACutsceneWithMoreThanTwentyOptionsGetsAnErrorReportAndNoResult()
    {
        CutsceneRoom();

        Assert.Null(await SaveUi(_client, [UiCut, (short)5, "", "", "q1", .. Options(21)]));
        var report = new FlashIncomingPacket { Buffer = Assert.Single(_client.Packets, packet => packet.Header == ServerPacketHeader.ErrorReportComposer).Body };
        Assert.Equal((3134, 1), (report.ReadInt(), report.ReadInt()));
    }

    [Fact]
    public void TheCameraDisablerTurnsOnTheCameraFlagOfTheRoom()
    {
        Assert.False(ConfigurationItemStates.CameraDisabled(_room));

        PlaceConfiguration(1136, InteractionType.CameraDisabler, on: true);

        Assert.True(ConfigurationItemStates.Compose(_room).CameraDisabled);
        Assert.True(ConfigurationItemStates.CameraDisabled(_room));
    }

    [Fact]
    public void NormalChatEndsWithNoLocationAndNoIndicator()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();

        Say(visitor, "hello");

        var chat = Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.ChatComposer);
        Assert.Equal(("hello", -1), ChatIndicator(chat.Body));
    }

    // Owner and visitor in the room: the visitor stands on (1, 3), the owner on (3, 1), a plain furni on (2, 1), a second one on (0, 2)
    // and a walkable pad on (3, 3). The boxes stand on the first row.
    private (WiredComponent Wired, RoomUser Owner, RoomUser Visitor, TestClient VisitorClient, SpeechClock Clock) CinematicRoom()
    {
        var prepared = PrepareTwoUsers();
        var effects = new EffectsComponent(TimeProvider.System);
        prepared.VisitorClient.GetHabbo().Effects = effects;
        effects.Init(prepared.VisitorClient.GetHabbo());
        Stand(prepared.Visitor, 1, 3);
        Stand(prepared.Owner, 3, 1);
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, Furni(CineFurni, InteractionType.None, WiredBoxType.None), 2, 1, 0, true, false, false));
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, Furni(CineFurni2, InteractionType.None, WiredBoxType.None), 0, 2, 0, true, false, false));
        var pad = Furni(CinePad, InteractionType.None, WiredBoxType.None);
        pad.Definition.Walkable = true;
        pad.Definition.Height = 0;
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, pad, 3, 3, 0, true, false, false));
        ClearPackets(prepared.VisitorClient);

        return prepared;
    }

    private void PlaceTraxPack(uint id, int pack, int x, int y)
    {
        var item = Furni(id, InteractionType.None, WiredBoxType.None);
        item.Definition.ItemName = "sound_set_" + pack;
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, item, x, y, 0, true, false, false));
    }

    // A Says Keyword trigger on (x, 0) that does not hide the speech, with the boxes stacked above it in order.
    private async Task CineStack(int x, string word, params (string Name, int[] Ints, uint[] Picks)[] boxes) =>
        await CineStack(x, word, boxes.Select(box => (box.Name, box.Ints, "", box.Picks)).ToArray());

    private async Task CineStack(int x, string word, params (string Name, int[] Ints)[] boxes) =>
        await CineStack(x, word, boxes.Select(box => (box.Name, box.Ints, "", Array.Empty<uint>())).ToArray());

    private async Task CineStack(int x, string word, (string Name, int[] Ints, string Text) box) =>
        await CineStack(x, word, [(box.Name, box.Ints, box.Text, Array.Empty<uint>())]);

    private async Task CineStack(int x, string word, (string Name, int[] Ints, string Text, uint[] Picks) box) =>
        await CineStack(x, word, [box]);

    private async Task CineStack(int x, string word, (string Name, int[] Ints, string Text, uint[] Picks)[] boxes)
    {
        AddSpeechBox(CineSay + (uint)x, "wf_trg_says_something", new() { IntParams = [1, 0, 0], Text = word }, 0, x, 0);

        for (var index = 0; index < boxes.Length; index++) {
            var (name, ints, text, picks) = boxes[index];
            var id = CineBox + (uint)(x * 5 + index);
            PlaceSavedBox(id, name, x, 0, index + 1);
            Assert.Equal("saved", await SaveCine(id, name, ints, text, picks));
        }

        _client.Packets.Clear();
    }

    private async Task ConditionStack(int x, string word, string condition, int[] ints, uint[] picks, string message)
    {
        AddSpeechBox(CineSay + (uint)x, "wf_trg_says_something", new() { IntParams = [1, 0, 0], Text = word }, 0, x, 0);
        var id = CineBox + (uint)(x * 5);
        PlaceSavedBox(id, condition, x, 0, 1);
        Assert.Equal("saved", await SaveCine(id, condition, ints, "", picks));
        AddSpeechBox(CineText + (uint)x, "wf_act_show_message", new() { IntParams = [0, 1, 34, -1], Text = message }, 2, x, 0);
        _client.Packets.Clear();
    }

    private async Task SkipStack(int x)
    {
        PlaceSavedBox(CineSay + (uint)x, "wf_trg_cine_skip_camera", x, 0, 0);
        Assert.Equal("saved", await SaveCine(CineSay + (uint)x, "wf_trg_cine_skip_camera", [], "", []));
        AddSpeechBox(CineText + (uint)x, "wf_act_show_message", new() { IntParams = [0, 1, 34, -1], Text = "SKIPPED" }, 1, x, 0);
        _client.Packets.Clear();
    }

    // The editor save envelope with the box's default sources and empty variable slots. Picks go to the first furni slot.
    private async Task<string> SaveCine(uint id, string name, int[] ints, string text = "", uint[]? picks = null, int[]? users = null,
        WiredConfigurationService? service = null)
    {
        Assert.True(WiredBoxRegistry.TryGet(name, out var descriptor));
        var defaults = WiredNativeEditorProjection.DefaultNative(descriptor);
        picks ??= [];
        object[] body =
        [
            (int)id, ints.Length, .. ints.Cast<object>(), text, picks.Length, .. picks.Select(pick => (object)(int)pick),
            .. descriptor.Category == WiredBoxCategory.Trigger ? Array.Empty<object>() : [0],
            defaults.FurniSourceTypes.Length, .. defaults.FurniSourceTypes.Select((type, slot) => (object)(slot == 0 && picks.Length > 0 ? 100 : type)),
            (users ?? [.. defaults.UserSourceTypes]).Length, .. (users ?? [.. defaults.UserSourceTypes]).Select(type => (object)type),
            defaults.VariableIds.Length, .. defaults.VariableIds.Select(_ => (object)WiredVariableAbsent.WireId),
            0
        ];
        service ??= new WiredConfigurationService(TestWiredConfigurationStore.Instance, null!, new FakeWordFilter(),
            TestLogging.For<WiredConfigurationService>(), new EverySaveInItsOwnSlot());
        _client.Packets.Clear();

        switch (descriptor.Category) {
            case WiredBoxCategory.Trigger:
                await new SaveWiredTriggerConfigEvent(service).Parse(_client, ClientPacket(body));
                break;
            case WiredBoxCategory.Condition:
                await new SaveWiredConditionConfigEvent(service).Parse(_client, ClientPacket(body));
                break;
            default:
                await new SaveWiredEffectConfigEvent(service).Parse(_client, ClientPacket(body));
                break;
        }

        return SaveAnswer();
    }

    // The last context bytes of an editor, before the frame's own int list that ends the packet.
    private async Task<byte[]> EditorTail(uint id, string name, int length)
    {
        _client.Packets.Clear();
        await new OpenWiredEvent().Parse(_room, _client, ClientPacket((int)id));
        var editor = Assert.Single(_client.Packets, packet => packet.Header is ServerPacketHeader.WiredEffectConfigComposer
            or ServerPacketHeader.WiredConditionConfigComposer);

        var frame = 4 * (1 + WiredNativeEditorProjection.FrameDefaults(name, WiredNativeEditorProjection.Metadata(name)).Length);

        return editor.Body[^(length + frame)..^frame];
    }

    private void ClearPackets(TestClient visitorClient)
    {
        _client.Packets.Clear();
        visitorClient.Packets.Clear();
    }

    // Each operation as "code params" with the speech text in quotes.
    private static string[] CinematicOps(TestClient client) => [.. client.Packets
        .Where(packet => packet.Header == ServerPacketHeader.CinematicWiredComposer)
        .SelectMany(packet =>
        {
            var frame = new FlashIncomingPacket { Buffer = packet.Body };
            Assert.Equal((int)RoomId, frame.ReadInt());
            var operations = new List<string>();

            for (var count = frame.ReadInt(); count > 0; count--) {
                var code = frame.ReadInt();
                var values = new int[frame.ReadInt()];

                for (var index = 0; index < values.Length; index++) {
                    values[index] = frame.ReadInt();
                }

                var text = code == CinematicWiredOperation.SpeechCode ? $" '{frame.ReadString()}'" : "";
                operations.Add($"{code} {string.Join(',', values)}{text}");
            }

            Assert.False(frame.HasDataRemaining());

            return operations;
        })];

    private static string[] TraxSamples(TestClient client) => [.. client.Packets
        .Where(packet => packet.Header == ServerPacketHeader.WiredPlayTraxSoundComposer)
        .Select(packet =>
        {
            var frame = new FlashIncomingPacket { Buffer = packet.Body };
            var sample = $"{frame.ReadInt()} {frame.ReadInt()}";
            Assert.False(frame.HasDataRemaining());

            return sample;
        })];

    private static string[] CineMessages(TestClient client) => [.. GroupMessages(client).Where(text => text is not ("check" or "go"))];

    private static int ErrorCount(WiredComponent wired, string name) => wired.ReadErrors().Where(row => row.ErrorName == name).Sum(row => row.ThrowCount);

    // The text and the speech indicator colour of a chat body, which follows the hideUsername flag and the location.
    private static (string Text, int Indicator) ChatIndicator(byte[] body)
    {
        var frame = new FlashIncomingPacket { Buffer = body };
        frame.ReadInt();
        var text = frame.ReadString();
        frame.ReadInt();
        frame.ReadInt();
        Assert.Equal(0, frame.ReadInt());
        frame.ReadInt();
        frame.ReadInt();
        frame.ReadInt();
        Assert.False(frame.ReadBool());
        Assert.Equal((-1, -1), (frame.ReadInt(), frame.ReadInt()));
        var indicator = frame.ReadInt();
        Assert.False(frame.HasDataRemaining());

        return (text, indicator);
    }
}
