using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items.Wired.Ui;
using Plus.HabboHotel.Rooms;
using Xunit;

namespace Plus.Tests;

// The cutscene UI furni: a window with an identifier and 1 to 20 options. Each option is an input named by its id, or by its position
// when the id is empty.
public partial class PlacedFurniRoomTests
{
    private const uint UiCut = 957, UiCut2 = 958;

    [Fact]
    public void TheCutsceneFurniIsAUiFurniOfTypeFive() =>
        Assert.Equal(WiredUiWindowType.Cutscene, WiredUiRules.TypeOf("wf_ui_cutscene_options"));

    [Fact]
    public async Task TheCutsceneEditorOpensOnAnEmptyWindow()
    {
        CutsceneRoom();

        Assert.Equal("957 5 '' '' ''", await OpenUiEditor(UiCut));
    }

    [Fact]
    public async Task ACutsceneSaveIsStoredAsSent()
    {
        CutsceneRoom();

        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "Pick one", "q1", 2, "a", "Left", "", "Right"));
        Assert.Equal("957 5 '' 'Pick one' 'q1' 'a'='Left' ''='Right'", await OpenUiEditor(UiCut));
        Assert.Equal("wf_ui_cutscene_options", _uiStore.Classnames[UiCut]);
    }

    public static TheoryData<object[], int> CutsceneSaveChecks => new()
    {
        { [(short)5, "", "", "q1", 1, "", "Yes"], 0 },
        { [(short)0, "", "", "q1", 1, "", "Yes"], 1 },
        { [(short)5, "", new string('t', 81), "q1", 1, "", "Yes"], 2 },
        { [(short)5, new string('g', 65), "", "q1", 1, "", "Yes"], 5 },
        { [(short)5, "G", "", "q1", 1, "", "Yes"], 10 },
        { [(short)5, "", "", "", 1, "", "Yes"], 23 },
        { [(short)5, "", "", new string('i', 40), 1, "", "Yes"], 0 },
        { [(short)5, "", "", new string('i', 41), 1, "", "Yes"], 23 },
        { [(short)5, "", "", "Q1", 1, "", "Yes"], 23 },
        { [(short)5, "", "", "q 1", 1, "", "Yes"], 23 },
        { [(short)5, "", "", "q-1", 1, "", "Yes"], 23 },
        { [(short)5, "", "", "", 0], 23 },
        { [(short)5, "", "", "q1", 0], 25 },
        { [(short)5, "", "", "q1", .. Options(20)], 0 },
        { [(short)5, "", "", "q1", .. Options(21)], 25 },
        { [(short)5, "", "", "q1", 1, new string('o', 40), "Yes"], 0 },
        { [(short)5, "", "", "q1", 1, new string('o', 41), "Yes"], 26 },
        { [(short)5, "", "", "q1", 1, "Yes", "Yes"], 26 },
        { [(short)5, "", "", "q1", 1, "y s", "Yes"], 26 },
        { [(short)5, "", "", "q1", 2, "a", "Yes", "a", "No"], 27 },
        { [(short)5, "", "", "q1", 2, "2", "Yes", "", "No"], 27 },
        { [(short)5, "", "", "q1", 2, "", "Yes", "1", "No"], 27 },
        { [(short)5, "", "", "q1", 2, "1", "Yes", "", "No"], 0 },
        { [(short)5, "", "", "q1", 2, "A", "Yes", "a", ""], 26 },
        { [(short)5, "", "", "q1", 1, "", ""], 28 },
        { [(short)5, "", "", "q1", 1, "", new string('x', 120)], 0 },
        { [(short)5, "", "", "q1", 1, "", new string('x', 121)], 28 },
        { [(short)5, "", "", "q1", 1, "", "Two\nlines"], 28 },
        { [(short)5, "", "", "q1", 1, "", "Two\rlines"], 28 },
        { [(short)5, "", "", "q1", 1, "", " "], 0 }
    };

    [Theory]
    [MemberData(nameof(CutsceneSaveChecks))]
    public async Task TheCutsceneSaveChecksAnswerTheirCodes(object[] block, int code)
    {
        CutsceneRoom();

        Assert.Equal(code, await SaveUi(_client, [UiCut, .. block]));
    }

    [Fact]
    public async Task ACutsceneIdentifierIsUniqueAmongTheCutsceneWindowsOfTheRoom()
    {
        CutsceneRoom();
        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "", "q1", 1, "", "Yes"));

        Assert.Equal(24, await SaveUi(_client, UiCut2, (short)5, "", "", "q1", 1, "", "Yes"));
        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "", "q1", 1, "", "No"));
        Assert.Equal(0, await SaveUi(_client, UiCut2, (short)5, "", "", "q2", 1, "", "Yes"));
    }

    [Fact]
    public async Task CutsceneTextsPassTheWordFilterAndIdsDoNot()
    {
        CutsceneRoom();

        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "1234567890", "q1", 1, "a1", "Call 1234567890"));
        Assert.Equal("957 5 '' 'bobba' 'q1' 'a1'='Call bobba'", await OpenUiEditor(UiCut));
    }

    [Fact]
    public async Task ACutsceneSaveThatTheFilterDoesNotChangeShowsNoModerationNotice()
    {
        CutsceneRoom();

        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "Pick one", "q1", 2, "a", "Left", "", "Right"));
        Assert.Equal([ServerPacketHeader.ObjectDataUpdateComposer, ServerPacketHeader.WiredUiUpdateResultComposer],
            _client.Packets.Select(packet => packet.Header).ToArray());
    }

    [Fact]
    public async Task AFilteredCutsceneOptionShowsTheModerationNoticeBeforeTheSaveIsAnswered()
    {
        CutsceneRoom();

        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "Pick one", "q1", 1, "a", "Call 1234567890"));
        Assert.Equal([ServerPacketHeader.RoomNotificationComposer, ServerPacketHeader.ObjectDataUpdateComposer, ServerPacketHeader.WiredUiUpdateResultComposer],
            _client.Packets.Select(packet => packet.Header).ToArray());
    }

    [Fact]
    public async Task EachCutsceneOptionIsARoomInputNamedByItsIdOrPosition()
    {
        CutsceneRoom();
        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "", "q1", 3, "yes", "Yes", "", "No", "later", "Later"));
        PlaceSavedBox(UiInputTrigger, "wf_trg_ui_input", 1, 0, 0);

        Assert.Equal(["cutscene.q1.2", "cutscene.q1.later", "cutscene.q1.yes"],
            (await UiInputOptions()).Where(name => name.StartsWith("cutscene.", StringComparison.Ordinal)).ToArray());
        Assert.Equal("saved", await SaveUiBox(UiInputTrigger, "wf_trg_ui_input", [UiCut], "cutscene.q1.2\tcutscene.q1.yes"));
        Assert.Equal(InputsInvalid, await SaveUiBox(UiInputTrigger, "wf_trg_ui_input", [UiCut], "cutscene.q1.close"));
    }

    [Theory]
    [InlineData("yes", "cutscene.q1.yes")]
    [InlineData("2", "cutscene.q1.2")]
    public async Task ACutsceneOptionClosesTheWindowAndFiresBothTriggers(string input, string listened)
    {
        var (_, _, visitor, visitorClient, _) = CutsceneRoom();
        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "", "q1", 2, "yes", "Yes", "", "No"));
        await UiStacks([UiCut], listened);
        Say(visitor, "open");
        var shown = Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.WiredUiShowComposer);
        Assert.Equal("957 5 '' '' 'q1' 'yes'='Yes' ''='No'", ReadBlock(UiFrame(shown.Body)));

        Assert.Equal(["close 957", "INPUT", $"result 957 3 {input} 0 ''", "CLOSED"], await UiInput(visitorClient, UiCut, 3, input));
        Assert.Equal([$"result 957 4 {input} 2 ''"], await UiInput(visitorClient, UiCut, 4, input));
    }

    [Theory]
    [InlineData("close")]
    [InlineData("1")]
    [InlineData("primary")]
    public async Task ACutsceneTakesOnlyItsOptions(string input)
    {
        var (_, _, visitor, visitorClient, _) = CutsceneRoom();
        Assert.Equal(0, await SaveUi(_client, UiCut, (short)5, "", "", "q1", 2, "yes", "Yes", "", "No"));
        await UiStacks([UiCut], "cutscene.q1.yes");
        Say(visitor, "open");

        Assert.Equal([$"result 957 5 {input} 2 ''"], await UiInput(visitorClient, UiCut, 5, input));
    }

    [Fact]
    public async Task ACutsceneWithoutOptionsIsNotShown()
    {
        var (_, _, visitor, visitorClient, _) = CutsceneRoom();
        await UiOpenStack(UiSay, UiOpen, "open", 0, 0, [UiCut], 0);

        Say(visitor, "open");

        Assert.DoesNotContain(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.WiredUiShowComposer);
    }

    private (Plus.HabboHotel.Rooms.Instance.WiredComponent Wired, RoomUser Owner, RoomUser Visitor, TestClient VisitorClient, SpeechClock Clock) CutsceneRoom()
    {
        var prepared = UiRoom();
        PlaceUi(UiCut, "wf_ui_cutscene_options", 2, 1);
        PlaceUi(UiCut2, "wf_ui_cutscene_options", 2, 1);
        _client.Packets.Clear();
        prepared.VisitorClient.Packets.Clear();

        return prepared;
    }

    private static object[] Options(int count) =>
        [count, .. Enumerable.Range(1, count).SelectMany(index => new object[] { "", "Option " + index })];
}
