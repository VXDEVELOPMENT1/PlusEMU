using System.Reflection;
using Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;
using Plus.HabboHotel.Items.Wired.Variables;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Instance;
using Xunit;

namespace Plus.Tests;

// When a cinematic speech card disappears, the Speech box changes a user variable of the viewer, but only for the reasons its mask
// lists: 1 Next, 2 timeout, 4 replaced, 8 closed by Wired, 16 the speaker left.
public partial class PlacedFurniRoomTests
{
    private const uint CineScore = 1150, CineBonus = 1151;
    private const int CineNext = 1, CineTimeout = 2, CineReplaced = 4, CineClosed = 8, CineSpeakerLeft = 16;

    [Fact]
    public async Task CinematicSpeechNextWithTheNextBitChangesTheViewersVariable()
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(CineNext));
        Say(visitor, "talk");

        CineWait(clock, 1000);
        await Complete(visitorClient, 1, 0);

        Assert.Equal(15, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, visitor));
    }

    [Fact]
    public async Task CinematicSpeechATimeoutWithoutTheTimeoutBitChangesNothing()
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(CineNext));
        Say(visitor, "talk");

        CineWait(clock, 4000);
        await Complete(visitorClient, 1, 1);

        Assert.Equal(10, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, visitor));
    }

    [Fact]
    public async Task CinematicSpeechAReplacedCardWithTheReplaceBitChangesTheVariableOnce()
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(CineReplaced));
        Say(visitor, "talk");
        Assert.Equal(10, Score(wired, visitor));

        Say(visitor, "talk");
        Assert.Equal(15, Score(wired, visitor));

        CineWait(clock, 1000);
        await Complete(visitorClient, 1, 0);
        await Complete(visitorClient, 2, 0);
        Assert.Equal(15, Score(wired, visitor));
    }

    [Fact]
    public async Task CinematicSpeechClosedByCloseSpeechWithTheClosedBitChangesTheVariable()
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(CineClosed));
        Say(visitor, "talk");

        Say(visitor, "close");
        CineWait(clock, 1000);
        await Complete(visitorClient, 1, 0);

        Assert.Equal(15, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, visitor));
    }

    [Fact]
    public async Task CinematicSpeechClosedByStopCameraCountsAsClosedByWired()
    {
        var (wired, visitor, _, _) = await CineScoreRoom(CineSpeech(CineClosed));
        Say(visitor, "talk");

        Say(visitor, "stop");

        Assert.Equal(15, Score(wired, visitor));
    }

    [Fact]
    public async Task CinematicSpeechClosedBySkipChangesNothing()
    {
        var (wired, visitor, visitorClient, _) = await CineScoreRoom(CineSpeech(31));
        Say(visitor, "talk");

        await new SkipCinematicCameraEvent().Parse(visitorClient, ClientPacket());

        Assert.Equal(10, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, visitor));
    }

    [Theory]
    [InlineData(0, 999)]
    [InlineData(1, 3999)]
    public async Task CinematicSpeechIgnoresACompletionBeforeItsTime(int reason, int early)
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(31));
        Say(visitor, "talk");

        CineWait(clock, early);
        await Complete(visitorClient, 1, reason);
        Assert.Equal(10, Score(wired, visitor));

        CineWait(clock, 1);
        await Complete(visitorClient, 1, reason);
        Assert.Equal(15, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, visitor));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task CinematicSpeechIgnoresACompletionTheBoxDoesNotOffer(int reason)
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom([1, reason == 1 ? 0 : 1, 4000, 1, reason == 0 ? 0 : 1, 1000, 1, 0, 5, 1, 0, 31]);
        Say(visitor, "talk");
        CineWait(clock, 60000);

        await Complete(visitorClient, 1, reason);

        Assert.Equal(10, Score(wired, visitor));
        Assert.True(CloseCard(wired, visitor, visitor));
    }

    [Fact]
    public async Task CinematicSpeechAFalseSpeakerLeftClosesTheCardWithoutAChange()
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(31));
        Say(visitor, "talk");

        await Complete(visitorClient, 1, 2);
        CineWait(clock, 4000);
        await Complete(visitorClient, 1, 0);

        Assert.Equal(10, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, visitor));
    }

    [Theory]
    [InlineData(CineSpeakerLeft, 15)]
    [InlineData(31 - CineSpeakerLeft, 10)]
    public async Task CinematicSpeechASpeakerWhoLeftTheRoomChangesTheVariableOnlyWithItsBit(int mask, long score)
    {
        var (wired, owner, visitor, visitorClient, _) = CinematicRoom();
        InstallCineVariables(wired);
        SetUserVariable(wired, visitor, CineScore, 10);
        wired.ControlCamera(visitor, new(800, true, true, true, true));
        CineUsersStack(0, "talk", "guest", ("wf_act_cine_speech", CineSpeech(mask), [200, 0, 0], []), $"user:{CineScore}");
        Say(owner, "talk");
        Assert.Single(CinematicOps(visitorClient));

        _room.GetRoomUserManager().RemoveUserFromRoom(_client, true, false);
        await Complete(visitorClient, 1, 2);

        Assert.Equal(score, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, owner));
    }

    [Fact]
    public async Task CinematicSpeechASecondCompletionOfTheSameCardChangesNothing()
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(CineNext));
        Say(visitor, "talk");

        CineWait(clock, 1000);
        await Complete(visitorClient, 1, 0);
        await Complete(visitorClient, 1, 0);

        Assert.Equal(15, Score(wired, visitor));
    }

    [Fact]
    public async Task CinematicSpeechACompletionFromAnotherUserChangesNothing()
    {
        var (wired, visitor, _, _) = await CineScoreRoom(CineSpeech(CineNext));
        Say(visitor, "talk");

        await Complete(_client, 1, 0);

        Assert.Equal(10, Score(wired, visitor));
        Assert.True(CloseCard(wired, visitor, visitor));
    }

    [Fact]
    public async Task CinematicSpeechAVariableOperandIsReadWhenTheCardCloses()
    {
        int[] speech = [1, 1, 4000, 1, 1, 1000, 1, 1, 5, 1, 0, CineNext];
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(speech, $"user:{CineBonus}");
        Say(visitor, "talk");
        SetUserVariable(wired, visitor, CineBonus, 100);
        CineWait(clock, 1000);

        await Complete(visitorClient, 1, 0);

        Assert.Equal(110, Score(wired, visitor));
    }

    [Fact]
    public async Task CinematicSpeechAnOperandVariableNobodyHoldsChangesNothing()
    {
        int[] speech = [1, 1, 4000, 1, 1, 1000, 1, 1, 5, 1, 0, CineNext];
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(speech, $"user:{CineBonus}");
        Say(visitor, "talk");
        RemoveUserVariable(wired, visitor, CineBonus);
        CineWait(clock, 1000);

        await Complete(visitorClient, 1, 0);

        Assert.Equal(10, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, visitor));
    }

    [Fact]
    public async Task CinematicSpeechWithoutAVariableToChangeACompletionChangesNothing()
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(CineNext), variable: "0");
        Say(visitor, "talk");

        CineWait(clock, 1000);
        await Complete(visitorClient, 1, 0);

        Assert.Equal(10, Score(wired, visitor));
        Assert.False(CloseCard(wired, visitor, visitor));
    }

    [Fact]
    public async Task CinematicSpeechAViewerWithoutTheVariableGetsNone()
    {
        var (wired, visitor, visitorClient, clock) = await CineScoreRoom(CineSpeech(CineNext));
        RemoveUserVariable(wired, visitor, CineScore);
        Say(visitor, "talk");

        CineWait(clock, 1000);
        await Complete(visitorClient, 1, 0);

        Assert.Null(ReadUserVariable(wired, visitor, CineScore));
    }

    // Speaker is the triggering user, timeout and Next on, the score gets "+ 5" when the card disappears for a reason of the mask.
    private static int[] CineSpeech(int mask) => [1, 1, 4000, 1, 1, 1000, 1, 0, 5, 1, 0, mask];

    // The visitor's camera is controlled and the visitor has score 10 and bonus 7. "talk" opens a Speech card of the visitor for the visitor,
    // "close" closes it with Close Speech and "stop" runs Stop Camera.
    private async Task<(WiredComponent Wired, RoomUser Visitor, TestClient VisitorClient, SpeechClock Clock)> CineScoreRoom(int[] speech, string operand = "0",
        string variable = "user:1150")
    {
        var (wired, _, visitor, visitorClient, clock) = CinematicRoom();
        await CineStack(0, "go", ("wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 1, 1, 0, 0]));
        await CineStack(2, "close", ("wf_act_cine_close_speech", [1]));
        await CineStack(3, "stop", ("wf_act_cine_stop_camera", [400, 1]));
        InstallCineVariables(wired);
        AddSpeechBox(CineSay + 1, "wf_trg_says_something", new() { IntParams = [1, 0, 0], Text = "talk" }, 0, 1, 0);
        AddVariableBox(CineBox + 5, "wf_act_cine_speech", speech, [variable, operand], 1, 1, 0);
        SetUserVariable(wired, visitor, CineScore, 10);
        SetUserVariable(wired, visitor, CineBonus, 7);
        Say(visitor, "go");
        ClearPackets(visitorClient);

        return (wired, visitor, visitorClient, clock);
    }

    private static void InstallCineVariables(WiredComponent wired) =>
        typeof(WiredRoomVariables).GetField("<Module>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(wired.Variables, new WiredVariableModule(RoomId, new CineScoreDirectory(), new MemoryWiredVariableStore(), TimeProvider.System));

    private static void CineWait(SpeechClock clock, int milliseconds) => clock.Now = clock.Now.AddMilliseconds(milliseconds);

    // True when the viewer still had an open card of the speaker.
    private static bool CloseCard(WiredComponent wired, RoomUser viewer, RoomUser speaker) => wired.CloseSpeech(viewer, (100, speaker.VirtualId));

    private static Task Complete(TestClient client, int speechId, int reason) =>
        new CompleteCinematicSpeechEvent().Parse(client, ClientPacket((int)RoomId, speechId, reason));

    private static long? Score(WiredComponent wired, RoomUser user) => ReadUserVariable(wired, user, CineScore);

    private static long? ReadUserVariable(WiredComponent wired, RoomUser user, uint id)
    {
        var (reference, holder, frame) = UserVariable(wired, user, id);

        return wired.Variables.Module.Read(reference, holder, frame)?.Value;
    }

    private static void SetUserVariable(WiredComponent wired, RoomUser user, uint id, long value)
    {
        var (reference, holder, frame) = UserVariable(wired, user, id);
        Assert.True(wired.Variables.Module.Mutate(reference, holder, WiredVariableMutation.Replace, value, frame));
    }

    private static void RemoveUserVariable(WiredComponent wired, RoomUser user, uint id)
    {
        var (reference, holder, frame) = UserVariable(wired, user, id);
        Assert.True(wired.Variables.Module.Mutate(reference, holder, WiredVariableMutation.Remove, 0, frame));
    }

    private static (WiredVariableReference, WiredVariableHolder, WiredVariableFrame) UserVariable(WiredComponent wired, RoomUser user, uint id)
    {
        Assert.True(wired.Variables.Module.TryResolveCatalogId($"user:{id}", WiredVariableTarget.User, out var reference));
        var holder = WiredVariableRuntimeFrames.UserHolder(user);

        return (reference, holder, new(RoomId, [holder]));
    }

    private sealed class CineScoreDirectory : IWiredVariableDirectory
    {
        public uint? GetRoomOwner(uint roomId) => 7;
        public WiredVariableDefinition? Find(uint id) => id is CineScore or CineBonus
            ? new(id, RoomId, 7, id == CineScore ? "score" : "bonus", WiredVariableTarget.User, WiredVariableAvailability.RoomActive, true) : null;
    }
}
