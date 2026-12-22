using System.Reflection;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Cinematic;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Instance;
using Xunit;

namespace Plus.Tests;

// Without Execute in Order the cinematic effects of one event run by type, and of competing boxes each viewer gets a random one.
public partial class PlacedFurniRoomTests
{
    private const uint CineOrderBox = 1300, CineAntenna = 1390;

    private static readonly CineStep ControlStep = new(WiredCinematicRules.ControlCamera, [0, 1, 0, 200, 800, 0, 1, 1, 0, 0]);
    private static readonly CineStep ShakeStep = new(WiredCinematicRules.CameraShake, [300, 3]);
    private static readonly CineStep MoveStep = new(WiredCinematicRules.MoveCamera, [300, 1, 0], CineFurni);
    private static readonly CineStep FollowStep = new(WiredCinematicRules.FollowObject, [0], CineFurni);
    private static readonly CineStep ZoomStep = new(WiredCinematicRules.ZoomCamera, [200, 150]);
    private static readonly CineStep FxStep = new(WiredCinematicRules.CameraFx, [4, 1000, 10, 0]);
    private static readonly CineStep StopStep = new(WiredCinematicRules.StopCamera, [300, 1]);
    private static readonly CineStep DarkStep = new(WiredCinematicRules.Darkness, [0, 0, 20, 1, 0, 6, 1, 0, 1, 0, 0]);
    private static readonly CineStep SpeechStep = new(WiredCinematicRules.Speech, [0, 0, 3000, 0, 1, 500, 1, 0, 1, 1, 0, 0], CineFurni) { Text = "one" };
    private static readonly CineStep CloseStep = new(WiredCinematicRules.CloseSpeech, [0], CineFurni);
    private static readonly CineStep WalkStep = new(WiredCinematicRules.UserWalkToFurni, [], CinePad);

    private sealed record CineStep(string Name, int[] Ints, params uint[] Picks)
    {
        public string Text { get; init; } = "";
        public int Delay { get; init; }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(17)]
    public void CinematicEffectsRunByTypeWhateverTheirHeight(int seed)
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        SeedOrder(seed);
        CineOrderStack(0, "go", WalkStep, CloseStep, DarkStep, SpeechStep, FxStep, FollowStep, ZoomStep, ShakeStep, ControlStep);

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "go");

            Assert.Equal([76, 71, 73, 74, 75, 79, 80, 86], OpCodes(visitorClient));
            Assert.Equal([76, 71, 73, 74, 75, 79, 80, 86], OpCodes(_client));
            Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.CinematicWiredComposer);
        }

        Assert.Equal((3, 3), WalkGoal(visitor));
    }

    [Fact]
    public void AStopInTheStackEndsTheControlBeforeDarknessSpeechAndWalk()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        CineOrderStack(0, "go", WalkStep, CloseStep, SpeechStep, DarkStep, StopStep, FxStep, MoveStep, ZoomStep, ShakeStep, ControlStep);

        Say(visitor, "go");

        Assert.Equal([76, 71, 72, 74, 75, 70, 79], OpCodes(visitorClient));
        Assert.False(wired.IsCameraControlled(visitor));
        Assert.Null(visitor.Movement.Commands.Read());
        Assert.Equal(1, ErrorCount(wired, "CAMERA_NOT_CONTROLLED"));
    }

    public static TheoryData<string, string[]> CompetingCineBoxes => new()
    {
        { "control", ["76 0,1,0,200,800,0,1,1,0,0", "76 0,1,0,300,800,0,1,1,0,0"] },
        { "shake", ["71 300,3", "71 300,4"] },
        { "move", ["72 300,1,2000,1000,0,10,1130", "73 10,1130"] },
        { "zoom", ["74 200,150", "74 200,250"] },
        { "fx", ["75 4,1000,10,0", "75 4,1000,30,0"] },
        { "stop", ["70 300,1", "70 500,1"] },
        { "darkness", ["79 0,20,6,0,1,0,100,-1", "79 1,20,6,0,1,0,100,-1"] }
    };

    [Theory]
    [MemberData(nameof(CompetingCineBoxes))]
    public void EachViewerGetsOneRandomOpOfCompetingBoxes(string type, string[] ops)
    {
        var (wired, owner, visitor, visitorClient, _) = CinematicRoom();
        SeedOrder(17);
        CineStep[] boxes = type switch
        {
            "control" => [ControlStep, ControlStep with { Ints = [0, 1, 0, 300, 800, 0, 1, 1, 0, 0] }],
            "shake" => [ShakeStep, ShakeStep with { Ints = [300, 4] }],
            "move" => [MoveStep, FollowStep],
            "zoom" => [ZoomStep, ZoomStep with { Ints = [200, 250] }],
            "fx" => [FxStep, FxStep with { Ints = [4, 1000, 30, 0] }],
            "stop" => [StopStep, StopStep with { Ints = [500, 1] }],
            _ => [DarkStep, DarkStep with { Ints = [1, 0, 20, 1, 0, 6, 1, 0, 1, 0, 0] }]
        };
        CineOrderStack(0, "go", boxes);
        wired.ControlCamera(owner, new(800, true, true, true, true));
        wired.ControlCamera(visitor, new(800, true, true, true, true));
        var (first, second, different) = (new HashSet<string>(), new HashSet<string>(), false);

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "go");
            var (mine, other) = (Assert.Single(CinematicOps(_client)), Assert.Single(CinematicOps(visitorClient)));
            first.Add(mine);
            second.Add(other);
            different |= mine != other;
        }

        Assert.Equal(ops.Order(), first.Order());
        Assert.Equal(ops.Order(), second.Order());
        Assert.True(different);
    }

    [Fact]
    public void FxOfDifferentTypesAllGoOutInARandomOrder()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        SeedOrder(17);
        CineOrderStack(0, "go", FxStep, FxStep with { Ints = [0, 1000, 10, 0] }, FxStep with { Ints = [8, 1000, 10, 0] });
        var orders = new HashSet<string>();

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "go");
            var ops = CinematicOps(visitorClient);
            Assert.Equal(["75 0,1000,10,0", "75 4,1000,10,0", "75 8,1000,10,0"], ops.Order());
            orders.Add(string.Join(' ', ops));
        }

        Assert.True(orders.Count > 1);
    }

    [Fact]
    public void OneSpeakerOpensOneCardAndOtherSpeakersTheirOwn()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        SeedOrder(17);
        CineOrderStack(0, "go", SpeechStep, SpeechStep with { Text = "two" }, SpeechStep with { Text = "other", Picks = [CineFurni2] });
        wired.ControlCamera(visitor, new(800, true, true, true, true));
        var seen = new HashSet<string>();

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "go");
            var texts = CinematicOps(visitorClient).Select(op => op.Split('\'')[1]).ToArray();
            Assert.Equal(2, texts.Length);
            Assert.Contains("other", texts);
            seen.Add(string.Join(' ', texts));
        }

        Assert.Equal(["one other", "other one", "other two", "two other"], seen.Order());
    }

    [Fact]
    public void ALosingSpeechBoxDoesNotReplaceTheCard()
    {
        var (wired, _, visitor, _, _) = CinematicRoom();
        InstallCineVariables(wired);
        SetUserVariable(wired, visitor, CineScore, 10);
        wired.ControlCamera(visitor, new(800, true, true, true, true));
        var speech = SpeechStep with { Ints = [0, 0, 3000, 0, 1, 500, 1, 0, 5, 1, 0, CineReplaced] };
        CineOrderStack(0, "go", speech, speech);

        Say(visitor, "go");
        Assert.Equal(10, Score(wired, visitor));

        Say(visitor, "go");
        Assert.Equal(15, Score(wired, visitor));
    }

    [Fact]
    public void TheStacksOfOneEventShareOnePacketAndOneOrder()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        SeedOrder(17);
        CineOrderStack(0, "go", ZoomStep, ControlStep);
        CineOrderStack(1, "go", FxStep, ZoomStep with { Ints = [200, 250] }, ShakeStep);
        var zooms = new HashSet<string>();

        for (var run = 0; run < CineRuns; run++) {
            ClearPackets(visitorClient);
            Say(visitor, "go");
            Assert.Equal([76, 71, 74, 75], OpCodes(visitorClient));
            Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.CinematicWiredComposer);
            zooms.Add(CinematicOps(visitorClient)[2]);
        }

        Assert.Equal(["74 200,150", "74 200,250"], zooms.Order());
    }

    [Fact]
    public void TwoEventsOfOnePassGiveTwoPackets()
    {
        var (wired, owner, visitor, visitorClient, _) = CinematicRoom();
        AddSpeechBox(CineOrderBox, "wf_trg_walks_on_furni", new() { IntParams = [100], SelectedItems = [CinePad] }, 0, 0, 0);
        CineOrderStack(0, null, DarkStep, FxStep);
        var pad = _room.GetRoomItemHandler().GetItem(CinePad);

        wired.Dispatch(new(WiredEventKind.WalkOn) { Actor = owner, EventItem = pad });
        wired.Dispatch(new(WiredEventKind.WalkOn) { Actor = visitor, EventItem = pad });
        RunGroupCycle();
        RunGroupCycle();

        Assert.Equal(2, visitorClient.Packets.Count(packet => packet.Header == ServerPacketHeader.CinematicWiredComposer));
        Assert.Equal([75, 79, 75, 79], OpCodes(visitorClient));
    }

    [Fact]
    public void BoxesWithOneDelayShareAPacketAndAnotherDelayHasItsOwn()
    {
        var (wired, _, visitor, visitorClient, clock) = CinematicRoom();
        CineOrderStack(0, "go", DarkStep with { Delay = 4 }, FxStep with { Delay = 2 }, ZoomStep with { Delay = 2 }, ShakeStep with { Delay = 2 }, ControlStep);
        CineOrderStack(1, "go", ZoomStep with { Delay = 2 });

        Say(visitor, "go");
        Assert.Equal([76], OpCodes(visitorClient));

        ClearPackets(visitorClient);
        Advance(wired, clock, 1000);
        Assert.Equal([71, 74, 75], OpCodes(visitorClient));
        Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.CinematicWiredComposer);

        ClearPackets(visitorClient);
        Advance(wired, clock, 1000);
        Assert.Equal([79], OpCodes(visitorClient));
    }

    [Fact]
    public void ExecuteInOrderRunsEveryBoxByHeight()
    {
        var (wired, _, visitor, visitorClient, _) = CinematicRoom();
        AddSpeechBox(CineOrderBox + 19, "wf_xtra_exec_in_order", new(), 15, 0, 0);
        CineOrderStack(0, "go", SpeechStep, FxStep, ZoomStep, ControlStep, DarkStep, FollowStep, SpeechStep, FxStep, MoveStep, ZoomStep, SpeechStep, StopStep);

        Say(visitor, "go");

        // The first two boxes that need the control stand below the control box.
        Assert.Equal([75, 76, 79, 73, 80, 75, 72, 74, 80, 70], OpCodes(visitorClient));
        Assert.Equal([75, 76, 79, 73, 80, 75, 72, 74, 80, 70], OpCodes(_client));
        Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.CinematicWiredComposer);
        Assert.False(wired.IsCameraControlled(visitor));
    }

    [Fact]
    public void TraxGoesOutBeforeTheFlashAndTheCameraPacketAfterIt()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        PlaceTraxPack(1134, 80, 3, 2);
        CineOrderStack(0, "go", ZoomStep, ControlStep, new CineStep(WiredCinematicRules.PlayTraxSound, [80, 0, 1, -20, 0, 0]));

        Say(visitor, "go");

        uint[] headers = [ServerPacketHeader.WiredPlayTraxSoundComposer, ServerPacketHeader.ObjectsDataUpdateComposer, ServerPacketHeader.CinematicWiredComposer];
        Assert.Equal(headers, visitorClient.Packets.Select(packet => packet.Header).Where(headers.Contains));
    }

    // A called stack belongs to the event of its caller.
    [Fact]
    public void ACalledStackSharesThePacketOfItsCaller()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        CineOrderStack(1, "never", ZoomStep, ShakeStep);
        CineOrderStack(0, "go", FxStep, ControlStep);
        AddSpeechBox(CineOrderBox + 18, "wf_act_call_stacks", new() { IntParams = [100], SelectedItems = [CineOrderBox + 20] }, 14, 0, 0);

        Say(visitor, "go");

        Assert.Equal([76, 71, 74, 75], OpCodes(visitorClient));
        Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.CinematicWiredComposer);
    }

    // A signal is an event of its own, and its stacks run after the effects of the sending stack.
    [Fact]
    public void AStackReachedByASignalSendsItsOwnPacketAfterTheSender()
    {
        var (_, _, visitor, visitorClient, _) = CinematicRoom();
        Antenna(CineAntenna, "antenna", 0, 1);
        AddSpeechBox(CineOrderBox + 20, "wf_trg_recv_signal", new() { IntParams = [0, 100], SelectedItems = [CineAntenna] }, 0, 1, 0);
        CineOrderStack(1, null, ZoomStep);
        CineOrderStack(0, "go", FxStep, ControlStep);
        AddSpeechBox(CineOrderBox + 18, "wf_act_send_signal", new() { IntParams = [0, 100, 0, 0, 0, 0], SelectedItems = [CineAntenna] }, 14, 0, 0);

        Say(visitor, "go");

        Assert.Equal([76, 75, 74], OpCodes(visitorClient));
        Assert.Equal(2, visitorClient.Packets.Count(packet => packet.Header == ServerPacketHeader.CinematicWiredComposer));
    }

    private static int[] OpCodes(TestClient client) => [.. CinematicOps(client).Select(op => int.Parse(op.Split(' ')[0]))];

    private void SeedOrder(int seed) => typeof(WiredStackEngine).GetField("_effectOrderRandom", BindingFlags.Instance | BindingFlags.NonPublic)!
        .SetValue(EngineOf(_room.GetWired()), new Random(seed));

    // The boxes stand from bottom to top on (x, 0), above a Says "word" trigger and a selector of the owner and the visitor.
    private void CineOrderStack(int x, string? word, params CineStep[] boxes)
    {
        var id = CineOrderBox + (uint)(x * 20);

        if (word != null) {
            AddSpeechBox(id, "wf_trg_says_something", new() { IntParams = [1, 0, 0], Text = word }, 0, x, 0);
        }

        AddSpeechBox(id + 1, "wf_slc_users_byname", new() { IntParams = [0, 0], Text = "owner\tguest" }, 1, x, 0);

        for (var index = 0; index < boxes.Length; index++) {
            var step = boxes[index];
            var box = WiredBox(id + 2 + (uint)index, step.Name, x, 0);
            box.Item.GetZ = index + 2;
            var defaults = WiredNativeEditorProjection.DefaultNative(box.Descriptor);
            WiredNativeTestSupport.Install(box, defaults with
            {
                OwnedIntParams = [.. step.Ints],
                Text = step.Text,
                Delay = step.Delay,
                UserSourceTypes = [.. defaults.UserSourceTypes.Select((source, slot) => slot == 0 ? 200 : source)],
                PrimaryItems = [.. step.Picks.Select(pick => new WiredNativeItemReference(pick, false))],
                VariableIds = [.. defaults.VariableIds.Select((variable, slot) => step.Name == WiredCinematicRules.Speech && slot == 0 ? $"user:{CineScore}" : variable)]
            });
            Assert.True(_room.GetWired().AddBox(box));
        }
    }
}
