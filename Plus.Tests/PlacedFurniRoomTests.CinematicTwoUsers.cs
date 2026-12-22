using System.Reflection;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Instance;
using Plus.HabboHotel.Rooms.PathFinding;
using Xunit;

namespace Plus.Tests;

// The cinematic boxes with two affected users: random targets, one spotlight for all, cards per viewer and one error per window.
public partial class PlacedFurniRoomTests
{
    private const uint CinePad2 = 1137, CineUsers = 1160;
    private const int CineRuns = 24;

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void MoveCameraGivesTwoViewersDifferentRandomTargets(int seed)
    {
        var (_, _, visitor, visitorClient) = ControlledPair();
        var box = CineUsersStack(0, "move", "owner\tguest", ("wf_act_cine_move_camera", [800, 3, 0], [200, 0], [CineFurni, CineFurni2, CinePad]));
        SeedCine(box, seed);

        AssertDifferentRandomTargets(visitor, visitorClient, "move", 72, 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void FollowObjectGivesTwoViewersDifferentRandomTargets(int seed)
    {
        var (_, _, visitor, visitorClient) = ControlledPair();
        var box = CineUsersStack(0, "follow", "owner\tguest", ("wf_act_cine_follow_object", [1], [200, 200], []));
        SeedCine(box, seed);

        AssertDifferentRandomTargets(visitor, visitorClient, "follow", 73, 2);
    }

    [Fact]
    public void TwoViewersShareTheOnlyTarget()
    {
        var (_, _, visitor, visitorClient) = ControlledPair();
        CineUsersStack(0, "follow", "owner\tguest", ("wf_act_cine_follow_object", [0], [200, 0], [CineFurni]));

        Say(visitor, "follow");

        Assert.Equal(["73 10,1130"], CinematicOps(visitorClient));
        Assert.Equal(["73 10,1130"], CinematicOps(_client));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void TwoUsersWalkToDifferentRandomFurni(int seed)
    {
        var (_, owner, visitor, _) = ControlledPair();
        PlacePad(CinePad2, 2, 3);
        var box = CineUsersStack(0, "walk", "owner\tguest", ("wf_act_user_walk_to_furni", [], [200], [CinePad, CinePad2, CineFurni2]));
        SeedCine(box, seed);
        var seen = new HashSet<(int, int)>();

        for (var run = 0; run < CineRuns; run++) {
            Say(visitor, "walk");
            var (first, second) = (WalkGoal(owner), WalkGoal(visitor));
            Assert.NotEqual(first, second);
            seen.Add(second);
        }

        Assert.Equal([(0, 2), (2, 3), (3, 3)], seen.Order());
    }

    [Theory]
    [InlineData(CineFurni, false)]
    [InlineData(CinePad2, true)]
    public void AUserDoesNotWalkToAFurniOnABlockedTile(uint target, bool walks)
    {
        var (_, _, visitor, _) = ControlledPair();
        PlacePad(CinePad2, 2, 3);
        CineUsersStack(0, "walk", "guest", ("wf_act_user_walk_to_furni", [], [200], [target]));

        Say(visitor, "walk");

        ExecutorTick();
        Assert.Equal(walks, visitor.IsWalking);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 17)]
    [InlineData(1, 0)]
    [InlineData(1, 17)]
    public void DarknessShinesOnOneRandomTargetForAllViewers(int userTarget, int seed)
    {
        var (_, _, visitor, visitorClient) = ControlledPair();
        var box = CineUsersStack(0, "dark", "owner\tguest",
            ("wf_act_cine_darkness", [0, 0, 80, -20, 0, 3, -20, 3, 0, 0, userTarget], [200, 0, 0, 200], userTarget == 1 ? [] : [CineFurni, CineFurni2]));
        SeedCine(box, seed);
        var seen = new HashSet<string>();

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "dark");
            var op = Assert.Single(CinematicOps(visitorClient));
            Assert.Equal([op], CinematicOps(_client));
            seen.Add(op);
        }

        Assert.Equal(2, seen.Count);
    }

    [Theory]
    [InlineData(int.MaxValue, "79 0,100,25,0,1,0,100,-1")]
    [InlineData(-5, "79 0,0,1,0,1,0,100,-1")]
    public void DarknessClampsItsVariables(int value, string op)
    {
        var (wired, _, visitor, visitorClient) = ControlledPair();
        InstallCineVariables(wired);
        SetUserVariable(wired, visitor, CineScore, value);
        CineUsersStack(0, "dark", "guest", ("wf_act_cine_darkness", [0, 1, 60, 1, 1, 4, 1, 0, 1, 0, 0], [0, 0, 0, 0], []),
            $"user:{CineScore}", $"user:{CineScore}");

        Say(visitor, "dark");

        Assert.Equal([op], CinematicOps(visitorClient));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void DarknessWithAVariableNobodyHoldsSendsNothing(int darkness, int radius)
    {
        var (wired, _, visitor, visitorClient) = ControlledPair();
        InstallCineVariables(wired);
        CineUsersStack(0, "dark", "guest", ("wf_act_cine_darkness", [0, darkness, 60, 1, radius, 4, 1, 0, 1, 0, 1], [0, 0, 0, 0], []),
            $"user:{CineScore}", $"user:{CineScore}");

        Say(visitor, "dark");

        Assert.Empty(CinematicOps(visitorClient));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void DarknessReadsItsVariableFromOneRandomHolderForAllViewers(int seed)
    {
        var (wired, owner, visitor, visitorClient) = ControlledPair();
        InstallCineVariables(wired);
        SetUserVariable(wired, owner, CineScore, 40);
        SetUserVariable(wired, visitor, CineScore, 102);
        var box = CineUsersStack(0, "dark", "owner\tguest", ("wf_act_cine_darkness", [0, 1, 60, 1, 0, 4, 1, 0, 1, 0, 0], [200, 200, 0, 0], []),
            $"user:{CineScore}");
        SeedCine(box, seed);
        var seen = new HashSet<string>();

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "dark");
            var op = Assert.Single(CinematicOps(visitorClient));
            Assert.Equal([op], CinematicOps(_client));
            seen.Add(op);
        }

        Assert.Equal(["79 0,100,4,0,1,0,100,-1", "79 0,40,4,0,1,0,100,-1"], seen.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EachViewerGetsTheCardsInItsOwnRandomOrder()
    {
        var (_, _, visitor, visitorClient) = ControlledPair();
        var box = CineUsersStack(0, "talk", "owner\tguest",
            ("wf_act_cine_speech", [0, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 0], [200, 0, 0], [CineFurni, CineFurni2, CinePad]));
        SeedCine(box, 17);
        var different = 0;

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "talk");
            var (first, second) = (Speakers(_client), Speakers(visitorClient));
            Assert.Equal(["1130", "1131", "1132"], first.Order());
            Assert.Equal(["1130", "1131", "1132"], second.Order());
            different += first.SequenceEqual(second) ? 0 : 1;
        }

        Assert.InRange(different, 1, CineRuns);

        static string[] Speakers(TestClient client) => [.. CinematicOps(client).Select(op => op.Split(',')[1])];
    }

    [Fact]
    public void CloseSpeechGoesOnlyToAViewerWhoHasTheCard()
    {
        var (_, _, visitor, visitorClient) = ControlledPair();
        CineUsersStack(0, "talk", "guest", ("wf_act_cine_speech", [1, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 0], [200, 0, 0], []));
        CineUsersStack(1, "close", "owner\tguest", ("wf_act_cine_close_speech", [1], [200, 0], []));
        Say(visitor, "talk");
        ClearPackets(visitorClient);

        Say(visitor, "close");
        Assert.Equal([$"86 100,{visitor.VirtualId}"], CinematicOps(visitorClient));
        Assert.Empty(CinematicOps(_client));

        ClearPackets(visitorClient);
        Say(visitor, "close");
        Assert.Empty(CinematicOps(visitorClient));
    }

    public static TheoryData<string, int[], int[]> ControlledCineBoxes => new()
    {
        { "wf_act_cine_camera_shake", [1000, 8], [200] },
        { "wf_act_cine_zoom_camera", [300, 400], [200] },
        { "wf_act_cine_camera_fx", [2, 0, 60, 0], [200] },
        { "wf_act_cine_move_camera", [800, 1, 1], [200, 200] },
        { "wf_act_cine_follow_object", [1], [200, 200] },
        { "wf_act_cine_speech", [1, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 0], [200, 200, 0] },
        { "wf_act_cine_close_speech", [1], [200, 200] },
        { "wf_act_user_walk_to_furni", [], [200] }
    };

    [Theory]
    [MemberData(nameof(ControlledCineBoxes))]
    public void OneAffectedUserWithoutControlLogsOneError(string name, int[] ints, int[] users)
    {
        var (wired, _, visitor, _, clock) = CinematicRoom();
        CineUsersStack(0, "run", "owner\tguest", (name, ints, users, name == "wf_act_user_walk_to_furni" ? [CinePad] : []));

        Say(visitor, "run");
        Assert.Equal(1, ErrorCount(wired, "CAMERA_NOT_CONTROLLED"));

        CineWait(clock, 20000);
        wired.ControlCamera(visitor, new(800, true, true, true, true));
        Say(visitor, "run");
        Assert.Equal(2, ErrorCount(wired, "CAMERA_NOT_CONTROLLED"));
    }

    [Fact]
    public void AnEmptySelectionLogsNoError()
    {
        var (wired, _, visitor, _, _) = CinematicRoom();
        CineUsersStack(0, "zoom", "nobody", ("wf_act_cine_zoom_camera", [300, 400], [200], []));

        Say(visitor, "zoom");

        Assert.Equal(0, ErrorCount(wired, "CAMERA_NOT_CONTROLLED"));
    }

    [Theory]
    [InlineData(WiredErrorKind.CameraNotControlled, "CAMERA_NOT_CONTROLLED")]
    [InlineData(WiredErrorKind.CinematicSpeechLimit, "CINEMATIC_SPEECH_LIMIT")]
    [InlineData(WiredErrorKind.TraxPackNotInRoom, "TRAX_PACK_NOT_IN_ROOM")]
    public void ACinematicErrorCountsOncePerTwentySecondsAndADroppedOneDoesNotRestartThem(WiredErrorKind kind, string name)
    {
        var (wired, _, _, _, clock) = CinematicRoom();
        wired.RecordError(kind);
        CineWait(clock, 15600);
        wired.RecordError(kind);
        CineWait(clock, 4399);
        wired.RecordError(kind);
        Assert.Equal(1, ErrorCount(wired, name));

        CineWait(clock, 1);
        wired.RecordError(kind);
        Assert.Equal(2, ErrorCount(wired, name));
    }

    [Fact]
    public void EachCinematicErrorHasItsOwnWindow()
    {
        var (wired, _, _, _, _) = CinematicRoom();

        wired.RecordError(WiredErrorKind.CinematicSpeechLimit);
        wired.RecordError(WiredErrorKind.CameraNotControlled);
        wired.RecordError(WiredErrorKind.TraxPackNotInRoom);

        Assert.Equal((1, 1, 1), (ErrorCount(wired, "CINEMATIC_SPEECH_LIMIT"), ErrorCount(wired, "CAMERA_NOT_CONTROLLED"),
            ErrorCount(wired, "TRAX_PACK_NOT_IN_ROOM")));
    }

    [Theory]
    [InlineData(5L, "42 750")]
    [InlineData(9L, "42 754")]
    [InlineData(0L, null)]
    [InlineData(10L, null)]
    [InlineData(4294967297L, null)]
    [InlineData(null, null)]
    public void PlayTraxSoundPlaysNothingForASampleVariableOutsideThePack(long? value, string? sample)
    {
        var (wired, _, visitor, visitorClient) = ControlledPair();
        InstallCineVariables(wired);
        PlaceTraxPack(1134, 81, 3, 2);
        CineUsersStack(0, "play", "guest", ("wf_act_play_trax_sound", [81, 1, 3, 1, 0, 0], [0, 0], []), $"user:{CineScore}");

        if (value is { } held) {
            SetUserVariable(wired, visitor, CineScore, held);
        }

        Say(visitor, "play");

        Assert.Equal(sample is null ? [] : [sample], TraxSamples(visitorClient));
        Assert.Equal(TraxSamples(visitorClient), TraxSamples(_client));
        Assert.Equal(0, ErrorCount(wired, "TRAX_PACK_NOT_IN_ROOM"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void PlayTraxSoundPicksOneRandomTraxFurniForAllListeners(int seed)
    {
        var (_, _, visitor, visitorClient) = ControlledPair();
        PlaceTraxPack(1134, 80, 3, 2);
        PlaceTraxPack(1135, 81, 0, 1);
        var box = CineUsersStack(0, "play", "guest", ("wf_act_play_trax_sound", [81, 0, 1, -20, 1, 0], [0, 0], [CineFurni, 1134, 1135]));
        SeedCine(box, seed);
        var seen = new HashSet<string>();

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "play");
            var sample = Assert.Single(TraxSamples(visitorClient));
            Assert.Equal([sample], TraxSamples(_client));
            seen.Add(sample);
        }

        Assert.Equal(["42 737", "42 746"], seen.Order());
    }

    [Fact]
    public void PlayTraxSoundWithoutAPickedTraxFurniIsSilentAndLogsNoError()
    {
        var (wired, _, visitor, visitorClient) = ControlledPair();
        CineUsersStack(0, "play", "guest", ("wf_act_play_trax_sound", [81, 0, 1, -20, 1, 0], [0, 0], [CineFurni]));

        Say(visitor, "play");

        Assert.Empty(TraxSamples(visitorClient));
        Assert.Equal(0, ErrorCount(wired, "TRAX_PACK_NOT_IN_ROOM"));
    }

    private (WiredComponent Wired, RoomUser Owner, RoomUser Visitor, TestClient VisitorClient) ControlledPair()
    {
        var (wired, owner, visitor, visitorClient, _) = CinematicRoom();
        wired.ControlCamera(owner, new(800, true, true, true, true));
        wired.ControlCamera(visitor, new(800, true, true, true, true));

        return (wired, owner, visitor, visitorClient);
    }

    // Every run sends each viewer one operation; the targets of the two viewers always differ and each viewer sees all of them.
    private void AssertDifferentRandomTargets(RoomUser actor, TestClient visitorClient, string word, int code, int targets)
    {
        var (first, second) = (new HashSet<string>(), new HashSet<string>());

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(actor, word);
            var (mine, other) = (Assert.Single(CinematicOps(_client)), Assert.Single(CinematicOps(visitorClient)));
            Assert.StartsWith($"{code} ", mine);
            Assert.NotEqual(mine, other);
            first.Add(mine);
            second.Add(other);
        }

        Assert.Equal((targets, targets), (first.Count, second.Count));
    }

    private static (int X, int Y) WalkGoal(RoomUser user)
    {
        var walk = Assert.IsType<MoveCommand>(user.Movement.Commands.Read());

        return (walk.X, walk.Y);
    }

    private void PlacePad(uint id, int x, int y)
    {
        var pad = Furni(id, InteractionType.None, WiredBoxType.None);
        pad.Definition.Walkable = true;
        pad.Definition.Height = 0;
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, pad, x, y, 0, true, false, false));
    }

    private void SeedCine(uint box, int seed)
    {
        Assert.True(_room.GetWired().TryGet(box, out var action));
        action.GetType().GetField("_random", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(action, new Random(seed));
    }

    // Says "word" on (x, 0) runs one box with a selector of the named users (source 200). Returns the box id.
    private uint CineUsersStack(int x, string word, string names, (string Name, int[] Ints, int[] Users, uint[] Picks) proposed, params string[] variables)
    {
        AddSpeechBox(CineSay + (uint)x, "wf_trg_says_something", new() { IntParams = [1, 0, 0], Text = word }, 0, x, 0);
        AddSpeechBox(CineUsers + (uint)x, "wf_slc_users_byname", new() { IntParams = [0, 0], Text = names }, 1, x, 0);
        var box = WiredBox(CineBox + (uint)(x * 5), proposed.Name, x, 0);
        box.Item.GetZ = 2;
        var defaults = WiredNativeEditorProjection.DefaultNative(box.Descriptor);
        WiredNativeTestSupport.Install(box, defaults with
        {
            OwnedIntParams = [.. proposed.Ints],
            UserSourceTypes = [.. proposed.Users],
            PrimaryItems = [.. proposed.Picks.Select(pick => new WiredNativeItemReference(pick, false))],
            VariableIds = [.. defaults.VariableIds.Select((id, slot) => slot < variables.Length ? variables[slot] : id)]
        });
        Assert.True(_room.GetWired().AddBox(box));

        return box.Item.Id;
    }
}
