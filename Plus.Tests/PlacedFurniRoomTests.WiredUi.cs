using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Plus.Communication.Flash;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Modern;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Items.Wired.Ui;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Chat.Filter;
using Xunit;

namespace Plus.Tests;

// Wired UI: the four UI furni hold one player-made window each, edited through their own packets. Open UI shows a window to users,
// a button or key press comes back as an input, and the UI Input and UI Closed triggers fire on it, just like Habbo.
public partial class PlacedFurniRoomTests
{
    private const uint UiNote = 951, UiWarn = 952, UiConfirm = 953, UiKeys = 954, UiNote2 = 955, UiPlainBox = 956;
    private const uint UiSay = 960, UiOpen = 961, UiInputTrigger = 962, UiInputText = 963, UiClosedTrigger = 964, UiClosedText = 965;
    private const uint UiSayClose = 966, UiClose = 967, UiSayOpen2 = 968, UiOpen2 = 969, UiSayCheck = 970, UiCheck = 971, UiCheckText = 972;
    private const string RequireUi = "wiredfurni.error.require_ui_furniture", InputsInvalid = "wiredfurni.error.ui.inputs_invalid";

    private readonly MemoryUiStore _uiStore = new();

    [Fact]
    public void WiredUiPacketsUseTheirHabboHeaderIds()
    {
        Assert.Equal((3257u, 2196u, 1372u, 727u), (ClientPacketHeader.WiredUiGetConfigurationEvent, ClientPacketHeader.WiredUiUpdateConfigurationEvent,
            ClientPacketHeader.WiredUiInputEvent, ClientPacketHeader.WiredUiCloseEvent));
        Assert.Equal((2991u, 56u, 3596u, 1271u, 1873u, 3271u), (ServerPacketHeader.WiredUiOpenConfigurationComposer, ServerPacketHeader.WiredUiConfigurationComposer,
            ServerPacketHeader.WiredUiUpdateResultComposer, ServerPacketHeader.WiredUiShowComposer, ServerPacketHeader.WiredUiCloseComposer,
            ServerPacketHeader.WiredUiInputResultComposer));
        using var manager = new PacketManager([new WiredUiGetConfigurationEvent(), new WiredUiUpdateConfigurationEvent(new FakeWordFilter()),
            new WiredUiInputEvent(), new WiredUiCloseEvent()], NullLogger<PacketManager>.Instance);

        Assert.All(new[] { 3257u, 2196u, 1372u, 727u }, id => Assert.True(manager.IsRegistered(id), id.ToString()));
    }

    [Fact]
    public void TheSixUiBoxesUseTheirHabboCodesAndTheUiFurniTheirOwnInteraction()
    {
        foreach (var (name, category, code, defaults) in new[]
                 {
                     ("wf_trg_ui_input", WiredBoxCategory.Trigger, 33, Array.Empty<int>()),
                     ("wf_trg_ui_closed", WiredBoxCategory.Trigger, 32, Array.Empty<int>()),
                     ("wf_cnd_ui_is_open", WiredBoxCategory.Condition, 47, new[] { 0 }),
                     ("wf_cnd_ui_not_open", WiredBoxCategory.Condition, 50, new[] { 0 }),
                     ("wf_act_open_ui", WiredBoxCategory.Action, 67, new[] { 0 }),
                     ("wf_act_close_ui", WiredBoxCategory.Action, 68, new[] { 0 })
                 }) {
            Assert.True(WiredBoxRegistry.TryGet(name, out var descriptor), name);
            Assert.Equal((category, code), (descriptor.Category, descriptor.EditorCode));
            Assert.True(WiredNativeEditorProjection.Supports(name), name);
            Assert.Equal(defaults, WiredNativeEditorProjection.DefaultNative(descriptor).OwnedIntParams.ToArray());
        }

        Assert.Equal(InteractionType.WiredUi, InteractionTypes.GetTypeFromString("wired_ui"));
    }

    public static TheoryData<string> UiDataBlocks => new() { "notification", "warning", "warning2", "confirmation", "keyboard", "cutscene" };

    [Theory]
    [MemberData(nameof(UiDataBlocks))]
    public void TheDataBlockReadsBackWhatItWrites(string kind)
    {
        WiredUiWindow window = kind switch
        {
            "notification" => new(7, "grp", "Hello", new WiredUiNotification("Line\nTwo", "Thanks")),
            "warning" => new(7, "", "Careful", new WiredUiWarning("Lava", "Go", null)),
            "warning2" => new(7, "", "Careful", new WiredUiWarning("Lava", "Go", "Back")),
            "confirmation" => new(7, "g_1", "Sure?", new WiredUiConfirmation("Jump?", "Yes", "No")),
            "keyboard" => new(7, "", "Keys", new WiredUiKeyboard([37, 38, 39, 40, 32, 81], false, true)),
            _ => new(7, "", "Scene", new WiredUiCutscene("intro", [new("a", "Left"), new("", "Right")]))
        };
        _client.Send(new Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired.WiredUiShowComposer(window));
        var written = Assert.Single(_client.Packets).Body;

        var packet = new FlashIncomingPacket { Buffer = written };
        Assert.True(WiredUiWindowCodec.TryReadHeader(packet, out var header));
        Assert.Equal((short)window.Type, header.Type);
        Assert.True(WiredUiWindowCodec.TryReadContent(packet, window.Type, out var content));
        var read = header.Window(content);
        _client.Packets.Clear();
        _client.Send(new Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired.WiredUiShowComposer(read));
        Assert.Equal(written, Assert.Single(_client.Packets).Body);
        Assert.Equal(DescribeBlock(window), DescribeBlock(read));
    }

    [Fact]
    public void TheNotificationBlockHasTheHabboByteLayout()
    {
        _client.Send(new Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired.WiredUiShowComposer(new(0x7FFF0016, "", "", new WiredUiNotification("", ""))));

        Assert.Equal(Convert.FromHexString("7FFF0016" + "0000" + "0000" + "0000" + "0000" + "0000"), Assert.Single(_client.Packets).Body);
    }

    [Fact]
    public void UsingAUiFurniWithWiredRightsOnlyOpensItsEditor()
    {
        var (_, _, _, visitorClient, _) = UiRoom();

        new FurnitureUseService(null!, TestItemRuntime.Quests).Use(_room, _client, new(UiNote, 0));
        new FurnitureUseService(null!, TestItemRuntime.Quests).Use(_room, visitorClient, new(UiNote, 0));

        var open = Assert.Single(_client.Packets);
        Assert.Equal(ServerPacketHeader.WiredUiOpenConfigurationComposer, open.Header);
        Assert.Equal((int)UiNote, UiFrame(open.Body).ReadInt());
        Assert.DoesNotContain(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.WiredUiOpenConfigurationComposer);
    }

    [Theory]
    [InlineData(UiNote, "951 0 '' '' '' ''")]
    [InlineData(UiWarn, "952 1 '' '' '' '' -")]
    [InlineData(UiConfirm, "953 2 '' '' '' '' ''")]
    [InlineData(UiKeys, "954 3 '' '' [37,38,39,40,32] wasd repeat")]
    public async Task TheEditorOpensOnTheDefaultWindowOfEachType(uint furni, string expected)
    {
        UiRoom();

        Assert.Equal(expected, await OpenUiEditor(furni));
    }

    [Fact]
    public async Task ASaveIsStoredAndAnsweredWithObjectDataThenResultZero()
    {
        UiRoom();
        _client.Packets.Clear();

        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "grp_1", "Hello", "Welcome\nSecond line", "Thanks"));
        Assert.Equal([ServerPacketHeader.ObjectDataUpdateComposer, ServerPacketHeader.WiredUiUpdateResultComposer],
            _client.Packets.Select(packet => packet.Header).Where(header => header != ServerPacketHeader.RoomNotificationComposer).ToArray());
        var data = UiFrame(_client.Packets.First(packet => packet.Header == ServerPacketHeader.ObjectDataUpdateComposer).Body);
        Assert.Equal(((int)UiNote).ToString(), data.ReadString());
        Assert.Equal(0, data.ReadInt());
        Assert.Equal("", data.ReadString());
        Assert.Equal("951 0 'grp_1' 'Hello' 'Welcome\nSecond line' 'Thanks'", await OpenUiEditor(UiNote));
        Assert.Equal(("wf_ui_notification", "Hello"), (_uiStore.Classnames[UiNote], _uiStore.Windows[UiNote].Title));
    }

    [Fact]
    public async Task APlacedUiFurniOpensOnItsStoredWindow()
    {
        UiRoom();
        _uiStore.Windows[UiNote2] = new(UiNote2, "", "Stored", new WiredUiNotification("Body", "Ok"));
        PlaceUi(UiNote2, "wf_ui_notification", 2, 3);

        Assert.Equal("955 0 '' 'Stored' 'Body' 'Ok'", await OpenUiEditor(UiNote2));
    }

    public static TheoryData<uint, object[], int> UiSaveChecks => new()
    {
        { UiNote, [(short)0, "", new string('t', 80), "", ""], 0 },
        { UiNote, [(short)0, "", new string('t', 81), "", ""], 2 },
        { UiNote, [(short)0, "", "", new string('b', 2000), ""], 0 },
        { UiNote, [(short)0, "", "", new string('b', 2001), ""], 3 },
        { UiNote, [(short)0, "", "", "", new string('p', 40)], 0 },
        { UiNote, [(short)0, "", "", "", new string('p', 41)], 4 },
        { UiWarn, [(short)1, "", "", "", "", true, new string('s', 41)], 4 },
        { UiConfirm, [(short)2, "", "", "", "", new string('s', 41)], 4 },
        { UiNote, [(short)0, new string('g', 64), "", "", ""], 0 },
        { UiNote, [(short)0, new string('g', 65), "", "", ""], 5 },
        { UiNote, [(short)0, "Grp", "", "", ""], 10 },
        { UiNote, [(short)0, "g-p", "", "", ""], 10 },
        { UiNote, [(short)0, "g p", "", "", ""], 10 },
        { UiNote, [(short)0, "g_9_z", "", "", ""], 0 },
        { UiNote, [(short)1, "", "", "", "", false], 1 },
        { UiNote, [(short)2, "", "", "", "", ""], 1 },
        { UiNote, [(short)0, "", " ", " ", " "], 0 },
        { UiNote, [(short)0, " ", "", "", ""], 10 },
        { UiKeys, [(short)3, "", "", 0, true, true], 19 },
        { UiKeys, [(short)3, "", "", 2, 65, 65, true, true], 19 },
        { UiKeys, [(short)3, "", "", 1, 84, true, true], 19 },
        { UiKeys, [(short)3, "", "", 1, 112, true, true], 19 },
        { UiKeys, [(short)3, "", "", 1, 16, true, true], 19 },
        { UiKeys, [(short)3, "", "", 1, 65, true, true], 0 },
        { UiKeys, [(short)3, "", new string('t', 81), 1, 65, true, true], 2 }
    };

    [Theory]
    [MemberData(nameof(UiSaveChecks))]
    public async Task TheUiSaveChecksAnswerTheirCodes(uint furni, object[] block, int code)
    {
        UiRoom();

        Assert.Equal(code, await SaveUi(_client, [furni, .. block]));
    }

    [Fact]
    public async Task AllFortyOneKeysSaveInTheOrderSent()
    {
        UiRoom();
        int[] keys = [40, 39, 38, 37, 32, 13, .. Enumerable.Range(48, 10), .. Enumerable.Range(65, 26).Where(key => key != 84)];
        Assert.Equal(41, keys.Length);

        Assert.Equal(0, await SaveUi(_client, [UiKeys, (short)3, "", "", keys.Length, .. keys.Cast<object>(), false, false]));
        Assert.Equal($"954 3 '' '' [{string.Join(',', keys)}] - -", await OpenUiEditor(UiKeys));
    }

    [Fact]
    public async Task BrokenSavesGetNoAnswer()
    {
        UiRoom();
        int[] keys = [.. Enumerable.Range(48, 10), .. Enumerable.Range(65, 26).Where(key => key != 84), 13, 32, 37, 38, 39, 40, 65];

        Assert.Null(await SaveUi(_client, UiWarn, (short)0, "", "", "", ""));
        Assert.Null(await SaveUi(_client, [UiKeys, (short)3, "", "", keys.Length, .. keys.Cast<object>(), true, true]));
        Assert.Null(await SaveUi(_client, UiNote, (short)0, "", "", ""));
    }

    [Fact]
    public async Task ASaveWithoutRightsOrOfAFurniNotInTheRoomIsRefused()
    {
        var (_, _, _, visitorClient, _) = UiRoom();

        Assert.Equal(6, await SaveUi(visitorClient, UiNote, (short)0, "", "Mine", "", ""));
        Assert.Equal(7, await SaveUi(_client, 999u, (short)0, "", "", "", ""));
        Assert.Equal(7, await SaveUi(_client, UiPlainBox, (short)0, "", "", "", ""));
        Assert.Equal("951 0 '' '' '' ''", await OpenUiEditor(UiNote));
    }

    [Fact]
    public async Task TextsPassTheWordFilterAndAreOtherwiseStoredAsTyped()
    {
        UiRoom();

        Assert.Equal(0, await SaveUi(_client, UiConfirm, (short)2, "", "1234567890", "<b>[b]</b>\n  &amp; %username%", " Yes\n", "No ❤"));
        Assert.Equal("953 2 '' 'bobba' '<b>[b]</b>\n  &amp; %username%' ' Yes\n' 'No ❤'", await OpenUiEditor(UiConfirm));
    }

    [Fact]
    public async Task EachLineOfATextPassesTheWordFilter()
    {
        UiRoom();

        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "", "Hi", "Hello\n1234567890 there", "Ok"));
        Assert.Equal("951 0 '' 'Hi' 'Hello\nbobba there' 'Ok'", await OpenUiEditor(UiNote));
    }

    [Fact]
    public async Task AFilteredTextShowsTheModerationNoticeBeforeTheSaveIsAnswered()
    {
        UiRoom();

        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "", "Hi", "Call 1234567890", "Ok"));
        Assert.Equal([ServerPacketHeader.RoomNotificationComposer, ServerPacketHeader.ObjectDataUpdateComposer, ServerPacketHeader.WiredUiUpdateResultComposer],
            _client.Packets.Select(packet => packet.Header).ToArray());
        var notice = UiFrame(_client.Packets[0].Body);
        Assert.Equal("content_moderation.message_blocked", notice.ReadString());
        Assert.Equal(2, notice.ReadInt());
        Assert.Equal(("context", "WIRED_CHAT"), (notice.ReadString(), notice.ReadString()));
        Assert.Equal(("message", "Bobba! That text was flagged by our system. Please try again."), (notice.ReadString(), notice.ReadString()));
        Assert.False(notice.HasDataRemaining());

        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "", "Hi", "Hello", "Ok"));
        Assert.DoesNotContain(_client.Packets, packet => packet.Header == ServerPacketHeader.RoomNotificationComposer);
    }

    [Theory]
    [InlineData("wf_act_open_ui")]
    [InlineData("wf_act_close_ui")]
    [InlineData("wf_trg_ui_closed")]
    [InlineData("wf_trg_ui_input")]
    [InlineData("wf_cnd_ui_is_open")]
    [InlineData("wf_cnd_ui_not_open")]
    public async Task TheUiBoxesTakeOnlyUiFurniPicks(string box)
    {
        UiRoom();
        PlaceSavedBox(UiOpen, box, 1, 1, 0);

        Assert.Equal(RequireUi, await SaveUiBox(UiOpen, box, [UiNote, UiPlainBox], "notification.primary"));
        Assert.Equal("saved", await SaveUiBox(UiOpen, box, [UiNote, UiWarn], "notification.primary"));
    }

    [Theory]
    [InlineData("notification.primary", "saved")]
    [InlineData("notification.close\tkeyboard.key_space", "saved")]
    [InlineData("", InputsInvalid)]
    [InlineData("notification.nope", InputsInvalid)]
    [InlineData("warning.secondary", InputsInvalid)]
    [InlineData("keyboard.close", InputsInvalid)]
    [InlineData("notification.primary\tnotification.primary", InputsInvalid)]
    [InlineData("notification.primary\t", InputsInvalid)]
    public async Task TheInputTriggerTakesKnownInputsOfTheRoom(string inputs, string answer)
    {
        UiRoom();
        PlaceSavedBox(UiInputTrigger, "wf_trg_ui_input", 1, 0, 0);

        Assert.Equal(answer, await SaveUiBox(UiInputTrigger, "wf_trg_ui_input", [UiNote], inputs));
    }

    [Fact]
    public async Task TheInputTriggerTakesAtMostTenInputs()
    {
        UiRoom();
        PlaceSavedBox(UiInputTrigger, "wf_trg_ui_input", 1, 0, 0);
        string[] names = ["confirmation.close", "confirmation.primary", "confirmation.secondary", "keyboard.key_down", "keyboard.key_left",
            "keyboard.key_right", "keyboard.key_space", "keyboard.key_up", "notification.close", "notification.primary", "warning.close"];

        Assert.Equal("saved", await SaveUiBox(UiInputTrigger, "wf_trg_ui_input", [UiNote], string.Join('\t', names[..10])));
        Assert.Equal(InputsInvalid, await SaveUiBox(UiInputTrigger, "wf_trg_ui_input", [UiNote], string.Join('\t', names)));
    }

    [Fact]
    public async Task TheInputTriggerEditorListsTheRoomInputsSorted()
    {
        UiRoom();
        Assert.Equal(0, await SaveUi(_client, UiWarn, (short)1, "", "", "", "", true, ""));
        Assert.Equal(0, await SaveUi(_client, UiKeys, (short)3, "", "", 8, 37, 38, 39, 40, 32, 81, 49, 13, true, true));
        PlaceSavedBox(UiInputTrigger, "wf_trg_ui_input", 1, 0, 0);

        Assert.Equal(["confirmation.close", "confirmation.primary", "confirmation.secondary", "keyboard.key_1", "keyboard.key_down", "keyboard.key_enter",
            "keyboard.key_left", "keyboard.key_q", "keyboard.key_right", "keyboard.key_space", "keyboard.key_up", "notification.close",
            "notification.primary", "warning.close", "warning.primary", "warning.secondary"], await UiInputOptions());
    }

    [Theory]
    [InlineData(true, new[] { "keyboard.key_left" })]
    [InlineData(false, new[] { "keyboard.key_a", "keyboard.key_d", "keyboard.key_left", "keyboard.key_s", "keyboard.key_w" })]
    public async Task BoundWasdKeysAreNotInputs(bool bindWasd, string[] keyboard)
    {
        UiRoom();
        Assert.Equal(0, await SaveUi(_client, UiKeys, (short)3, "", "", 5, 87, 65, 83, 68, 37, bindWasd, true));
        PlaceSavedBox(UiInputTrigger, "wf_trg_ui_input", 1, 0, 0);

        Assert.Equal(keyboard, (await UiInputOptions()).Where(name => name.StartsWith("keyboard.", StringComparison.Ordinal)).ToArray());
    }

    [Fact]
    public async Task AUiInputTriggerSaveSendsTheEnvironmentToEveryoneInTheRoom()
    {
        var (_, _, _, visitorClient, _) = UiRoom();
        _room.GetWired().SnapshotEnqueued(_client, [], []);
        _room.GetWired().SnapshotEnqueued(visitorClient, [], []);
        PlaceSavedBox(UiInputTrigger, "wf_trg_ui_input", 1, 0, 0);
        visitorClient.Packets.Clear();

        Assert.Equal("saved", await SaveUiBox(UiInputTrigger, "wf_trg_ui_input", [UiNote], "notification.primary\tkeyboard.key_space"));

        AssertUiEnvironment(new[] { "keyboard.key_space", "notification.primary" }, true, _client);
        AssertUiEnvironment(new[] { "keyboard.key_space", "notification.primary" }, true, visitorClient);
    }

    [Fact]
    public async Task TheListenedInputsAreTheUnionOfTheRoomsInputTriggers()
    {
        var (_, _, _, visitorClient, _) = UiRoom();
        PlaceSavedBox(UiInputTrigger, "wf_trg_ui_input", 1, 0, 0);
        PlaceSavedBox(UiClosedTrigger, "wf_trg_ui_input", 2, 0, 0);
        Assert.Equal("saved", await SaveUiBox(UiInputTrigger, "wf_trg_ui_input", [UiNote], "notification.primary\tkeyboard.key_space"));
        Assert.Equal("saved", await SaveUiBox(UiClosedTrigger, "wf_trg_ui_input", [UiNote], "notification.close\tnotification.primary"));

        visitorClient.Packets.Clear();
        _room.GetWired().SendEnvironment(visitorClient);

        AssertUiEnvironment(new[] { "keyboard.key_space", "notification.close", "notification.primary" }, true, visitorClient);
    }

    [Fact]
    public void RoomEntrySendsWhetherTheRoomHasUiFurni()
    {
        var (_, _, _, visitorClient, _) = PrepareTwoUsers();
        _room.GetWired().UiWindowStore = _uiStore;

        _room.GetWired().SendEnvironment(visitorClient);
        AssertUiEnvironment(Array.Empty<string>(), false, visitorClient);

        visitorClient.Packets.Clear();
        PlaceUi(UiNote, "wf_ui_notification", 3, 0);
        Assert.DoesNotContain(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.WiredEnvironmentComposer);
        _room.GetWired().SendEnvironment(visitorClient);
        AssertUiEnvironment(Array.Empty<string>(), true, visitorClient);
    }

    [Fact]
    public async Task ANotificationShowsOnlyToItsUserAndTakesOneInput()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "", "Hello", "Welcome to the room!\nSecond line here.", "Thanks"));
        await UiStacks([UiNote], "notification.primary\tkeyboard.key_space");

        Say(visitor, "open");
        var shown = Assert.Single(visitorClient.Packets, packet => packet.Header == ServerPacketHeader.WiredUiShowComposer);
        Assert.Equal("951 0 '' 'Hello' 'Welcome to the room!\nSecond line here.' 'Thanks'", ReadBlock(UiFrame(shown.Body)));
        Assert.DoesNotContain(_client.Packets, packet => packet.Header == ServerPacketHeader.WiredUiShowComposer);

        Assert.Equal(["close 951", "INPUT", "result 951 1 primary 0 ''", "CLOSED"], await UiInput(visitorClient, UiNote, 1, "primary"));
        Assert.Equal(["result 951 2 primary 2 ''"], await UiInput(visitorClient, UiNote, 2, "primary"));
    }

    [Theory]
    [InlineData(UiNote, false, "primary")]
    [InlineData(UiNote, true, "secondary")]
    [InlineData(UiNote, true, "key_space")]
    [InlineData(UiWarn, true, "secondary")]
    [InlineData(UiKeys, true, "close")]
    [InlineData(UiKeys, true, "key_q")]
    [InlineData(UiKeys, true, "primary")]
    public async Task AnInvalidInputOnlyGetsResultTwo(uint furni, bool open, string input)
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([furni], "notification.primary\tnotification.close\twarning.primary\tkeyboard.key_space");

        if (open) {
            Say(visitor, "open");
        }

        Assert.Equal([$"result {furni} 5 {input} 2 ''"], await UiInput(visitorClient, furni, 5, input));
    }

    [Theory]
    [InlineData(UiNote, "close", "notification.close")]
    [InlineData(UiWarn, "primary", "warning.primary")]
    [InlineData(UiConfirm, "secondary", "confirmation.secondary")]
    [InlineData(UiConfirm, "close", "confirmation.close")]
    public async Task EveryDialogInputClosesTheWindowAndFiresBothTriggers(uint furni, string input, string listened)
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([furni], listened);
        Say(visitor, "open");

        Assert.Equal([$"close {furni}", "INPUT", $"result {furni} 3 {input} 0 ''", "CLOSED"], await UiInput(visitorClient, furni, 3, input));
    }

    [Fact]
    public async Task AnUnlistedDialogInputStillClosesAndFiresClosed()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiNote], "notification.close");
        Say(visitor, "open");

        Assert.Equal(["close 951", "result 951 4 primary 0 ''", "CLOSED"], await UiInput(visitorClient, UiNote, 4, "primary"));
    }

    [Fact]
    public async Task AKeyboardKeyFiresTheInputAndTheWindowStaysOpen()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiKeys], "keyboard.key_space");
        Say(visitor, "open");

        Assert.Equal(["INPUT", "result 954 1 key_space 0 ''"], await UiInput(visitorClient, UiKeys, 1, "key_space"));
        Assert.Equal(["result 954 2 key_up 0 ''"], await UiInput(visitorClient, UiKeys, 2, "key_up"));
        Assert.Equal(["INPUT", "result 954 3 key_space 0 ''"], await UiInput(visitorClient, UiKeys, 3, "key_space"));
    }

    [Fact]
    public async Task AWindowOpenAlreadyIsLeftAloneWithoutTheOption()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiNote], "notification.primary");
        Say(visitor, "open");
        visitorClient.Packets.Clear();

        Say(visitor, "open");

        Assert.Empty(UiEvents(visitorClient));
    }

    [Fact]
    public async Task CloseExistingWindowClosesAndOpensItAgain()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiNote], "notification.primary", closeExisting: 1);
        Say(visitor, "open");
        visitorClient.Packets.Clear();

        Say(visitor, "open");

        Assert.Equal(["close 951", "CLOSED", "show 951"], UiEvents(visitorClient));
    }

    [Theory]
    [InlineData(0, new string[0])]
    [InlineData(1, new[] { "close 951", "CLOSED", "show 953" })]
    public async Task AnOpenWindowOfTheSameGroupBlocksTheNewOne(int closeExisting, string[] expected)
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "g", "", "", ""));
        Assert.Equal(0, await SaveUi(_client, UiConfirm, (short)2, "g", "", "", "", ""));
        await UiStacks([UiNote], "notification.primary");
        await UiOpenStack(UiSayOpen2, UiOpen2, "open2", 1, 1, [UiConfirm], closeExisting);
        Say(visitor, "open");
        visitorClient.Packets.Clear();

        Say(visitor, "open2");

        Assert.Equal(expected, UiEvents(visitorClient));
    }

    [Fact]
    public async Task OneOpenUiShowsOnlyOneWindowOfAGroup()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "g", "", "", ""));
        Assert.Equal(0, await SaveUi(_client, UiConfirm, (short)2, "g", "", "", "", ""));
        await UiStacks([UiNote, UiConfirm], "notification.primary");

        Say(visitor, "open");

        Assert.Single(UiEvents(visitorClient), line => line.StartsWith("show ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OpenUiShowsTheWindowOnlyToItsTargetUsers()
    {
        var (_, owner, _, visitorClient, _) = UiRoom();
        await UiStacks([UiNote], "notification.primary");

        Say(owner, "open");

        Assert.Equal(["show 951"], UiEvents(_client));
        Assert.Empty(UiEvents(visitorClient));
    }

    [Fact]
    public async Task CloseUiClosesTheWindowAndFiresClosed()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiNote], "notification.primary");
        Say(visitor, "open");
        visitorClient.Packets.Clear();

        Say(visitor, "close");

        Assert.Equal(["close 951", "CLOSED"], UiEvents(visitorClient));
        Assert.Equal(["result 951 1 primary 2 ''"], await UiInput(visitorClient, UiNote, 1, "primary"));
    }

    [Theory]
    [InlineData(0, new string[0])]
    [InlineData(1, new[] { "close 953", "CLOSED" })]
    public async Task CloseUiWithTheGroupOptionClosesTheOpenWindowOfTheGroup(int groupOption, string[] expected)
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "g", "", "", ""));
        Assert.Equal(0, await SaveUi(_client, UiConfirm, (short)2, "g", "", "", "", ""));
        await UiStacks([UiConfirm], "notification.primary", closePicks: [UiNote], closeOption: groupOption);
        Say(visitor, "open");
        visitorClient.Packets.Clear();

        Say(visitor, "close");

        Assert.Equal(expected, UiEvents(visitorClient));
    }

    [Theory]
    [InlineData("wf_cnd_ui_is_open", 0, 0, new[] { UiNote }, true)]
    [InlineData("wf_cnd_ui_is_open", 0, 0, new[] { UiNote, UiWarn }, false)]
    [InlineData("wf_cnd_ui_is_open", 0, 1, new[] { UiNote, UiWarn }, true)]
    [InlineData("wf_cnd_ui_is_open", 0, 1, new[] { UiWarn }, false)]
    [InlineData("wf_cnd_ui_is_open", 0, 0, new[] { UiNote2 }, false)]
    [InlineData("wf_cnd_ui_is_open", 1, 0, new[] { UiNote2 }, true)]
    [InlineData("wf_cnd_ui_not_open", 0, 0, new[] { UiNote, UiWarn }, true)]
    [InlineData("wf_cnd_ui_not_open", 0, 1, new[] { UiNote, UiWarn }, false)]
    [InlineData("wf_cnd_ui_not_open", 0, 1, new[] { UiWarn }, true)]
    [InlineData("wf_cnd_ui_not_open", 0, 0, new[] { UiNote }, false)]
    [InlineData("wf_cnd_ui_not_open", 1, 1, new[] { UiNote2 }, false)]
    public async Task TheConditionsReadTheWindowsTheUserHasOpen(string condition, int groupOption, int quantifier, uint[] picks, bool passes)
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        Assert.Equal(0, await SaveUi(_client, UiNote, (short)0, "g", "", "", ""));
        PlaceUi(UiNote2, "wf_ui_notification", 2, 3);
        Assert.Equal(0, await SaveUi(_client, UiNote2, (short)0, "g", "", "", ""));
        await UiStacks([UiNote], "notification.primary");
        AddSpeechBox(UiSayCheck, "wf_trg_says_something", new() { IntParams = [1, 1, 0], Text = "check" }, 0, 1, 2);
        PlaceSavedBox(UiCheck, condition, 1, 2, 1);
        Assert.Equal("saved", await SaveUiCondition(UiCheck, groupOption, quantifier, picks));
        AddSpeechBox(UiCheckText, "wf_act_show_message", new() { IntParams = [0, 1, 34, -1], Text = "YES" }, 2, 1, 2);
        Say(visitor, "open");
        visitorClient.Packets.Clear();

        Say(visitor, "check");

        Assert.Equal(passes, UiMessages(visitorClient).Contains("YES"));
    }

    [Fact]
    public async Task LeavingTheRoomDropsTheWindowWithoutPacketsOrTrigger()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiNote], "notification.primary");
        Say(visitor, "open");
        visitorClient.Packets.Clear();
        _client.Packets.Clear();

        _room.GetRoomUserManager().RemoveUserFromRoom(visitorClient, true, false);
        RunGroupCycle();

        Assert.Empty(UiEvents(visitorClient));
        Assert.Empty(UiEvents(_client));
        visitorClient.GetHabbo().CurrentRoom = _room;
        Assert.True(_room.GetRoomUserManager().AddAvatarToRoom(visitorClient));
        visitorClient.Packets.Clear();
        Assert.Equal(["result 951 1 primary 2 ''"], await UiInput(visitorClient, UiNote, 1, "primary"));
    }

    [Fact]
    public async Task PickingUpTheUiFurniKeepsTheOpenWindowWorking()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiNote], "notification.primary");
        Say(visitor, "open");
        visitorClient.Packets.Clear();

        await PickupObject().Parse(_client, ClientPacket(0, (int)UiNote));
        Assert.Null(_room.GetRoomItemHandler().GetItem(UiNote));

        Assert.Equal(["close 951", "INPUT", "result 951 1 primary 0 ''", "CLOSED"], await UiInput(visitorClient, UiNote, 1, "primary"));
    }

    [Fact]
    public async Task ClosingTheWindowFromTheClientFiresClosed()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiNote], "notification.primary");
        Say(visitor, "open");
        visitorClient.Packets.Clear();

        await new WiredUiCloseEvent().Parse(visitorClient, UiPacket(UiNote));
        RunGroupCycle();

        Assert.Equal(["close 951", "CLOSED"], UiEvents(visitorClient));
    }

    [Fact]
    public async Task AUserGetsAtMostTwentyInputsASecondHandled()
    {
        var (_, _, _, visitorClient, _) = UiRoom();

        for (var request = 1; request <= 25; request++) {
            await new WiredUiInputEvent().Parse(visitorClient, UiPacket(UiNote, request, "primary", ""));
        }

        Assert.Equal(20, visitorClient.Packets.Count(packet => packet.Header == ServerPacketHeader.WiredUiInputResultComposer));
    }

    [Fact]
    public async Task ADialogInputIsAnsweredAfterTheKeyboardUsedTheRateCap()
    {
        var (_, _, visitor, visitorClient, _) = UiRoom();
        await UiStacks([UiNote, UiKeys], "notification.primary");
        Say(visitor, "open");

        for (var request = 1; request <= 25; request++) {
            await new WiredUiInputEvent().Parse(visitorClient, UiPacket(UiKeys, request, "key_space", ""));
        }

        Assert.Equal(["close 951", "INPUT", "result 951 26 primary 0 ''", "CLOSED"], await UiInput(visitorClient, UiNote, 26, "primary"));
    }

    [Fact]
    public void TheUiBoxesSkipAvatarsWithoutAClient()
    {
        UiRoom();
        var avatar = new RoomUser(0, 0, 900, _room, null, TestChatEmotions.Unused, TestRewardProgress.Unused);
        var context = new WiredRuntimeContext(_room, new(WiredEventKind.Enter), new(() => [], () => [avatar]), null!);

        Assert.False(WiredUiBoxes.Execute(WiredUiRules.OpenAction, context, new WiredConfiguration(), [UiNote], [avatar]));
        Assert.False(WiredUiBoxes.Evaluate(WiredUiRules.NotOpenCondition, context, new WiredConfiguration(), [UiNote], [avatar]));
    }

    // Owner and visitor in the room with the four UI furni on fresh windows and a plain furni.
    private (Plus.HabboHotel.Rooms.Instance.WiredComponent Wired, RoomUser Owner, RoomUser Visitor, TestClient VisitorClient, SpeechClock Clock) UiRoom()
    {
        var prepared = PrepareTwoUsers();
        prepared.Wired.UiWindowStore = _uiStore;
        PlaceUi(UiNote, "wf_ui_notification", 3, 0);
        PlaceUi(UiWarn, "wf_ui_warning", 3, 1);
        PlaceUi(UiConfirm, "wf_ui_confirmation", 3, 2);
        PlaceUi(UiKeys, "wf_ui_keyboard", 3, 3);
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, Furni(UiPlainBox, InteractionType.None, WiredBoxType.None), 2, 2, 0, true, false, false));
        _client.Packets.Clear();
        prepared.VisitorClient.Packets.Clear();

        return prepared;
    }

    private void PlaceUi(uint id, string classname, int x, int y)
    {
        var item = Furni(id, InteractionType.WiredUi, WiredBoxType.None);
        item.Definition.ItemName = classname;
        item.Definition.InteractionName = "wired_ui";
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, item, x, y, 0, true, false, false));
    }

    // Says "open" opens the picks, the input trigger and the closed trigger show a message to their user, says "close" closes the close picks.
    private async Task UiStacks(uint[] picks, string inputs, int closeExisting = 0, uint[]? closePicks = null, int closeOption = 0)
    {
        await UiOpenStack(UiSay, UiOpen, "open", 0, 0, picks, closeExisting);
        PlaceSavedBox(UiInputTrigger, "wf_trg_ui_input", 1, 0, 0);
        Assert.Equal("saved", await SaveUiBox(UiInputTrigger, "wf_trg_ui_input", picks, inputs));
        AddSpeechBox(UiInputText, "wf_act_show_message", new() { IntParams = [0, 1, 34, -1], Text = "INPUT" }, 1, 1, 0);
        PlaceSavedBox(UiClosedTrigger, "wf_trg_ui_closed", 2, 0, 0);
        Assert.Equal("saved", await SaveUiBox(UiClosedTrigger, "wf_trg_ui_closed", picks, ""));
        AddSpeechBox(UiClosedText, "wf_act_show_message", new() { IntParams = [0, 1, 34, -1], Text = "CLOSED" }, 1, 2, 0);
        AddSpeechBox(UiSayClose, "wf_trg_says_something", new() { IntParams = [1, 1, 0], Text = "close" }, 0, 0, 1);
        PlaceSavedBox(UiClose, "wf_act_close_ui", 0, 1, 1);
        Assert.Equal("saved", await SaveUiBox(UiClose, "wf_act_close_ui", closePicks ?? picks, "", closeOption));
        _client.Packets.Clear();
    }

    private async Task UiOpenStack(uint say, uint open, string word, int x, int y, uint[] picks, int closeExisting)
    {
        AddSpeechBox(say, "wf_trg_says_something", new() { IntParams = [1, 1, 0], Text = word }, 0, x, y);
        PlaceSavedBox(open, "wf_act_open_ui", x, y, 1);
        Assert.Equal("saved", await SaveUiBox(open, "wf_act_open_ui", picks, "", closeExisting));
    }

    // The editor envelopes: ints, text, picks, then delay (effects) or quantifier (conditions), furni sources, user sources, variables, second picks.
    private async Task<string> SaveUiBox(uint id, string box, uint[] picks, string inputs, int option = 0)
    {
        object[] pickList = [picks.Length, .. picks.Select(pick => (object)(int)pick)];
        var service = new WiredConfigurationService(TestWiredConfigurationStore.Instance, null!, new FakeWordFilter(),
            TestLogging.For<WiredConfigurationService>(), new EverySaveInItsOwnSlot());
        _client.Packets.Clear();

        switch (box) {
            case "wf_trg_ui_input":
                await new SaveWiredTriggerConfigEvent(service).Parse(_client, ClientPacket([(int)id, 0, inputs, .. pickList, 1, 100, 0, 0, 0]));
                break;
            case "wf_trg_ui_closed":
                await new SaveWiredTriggerConfigEvent(service).Parse(_client, ClientPacket([(int)id, 0, "", .. pickList, 1, 100, 0, 0, 0]));
                break;
            case "wf_cnd_ui_is_open" or "wf_cnd_ui_not_open":
                return await SaveUiCondition(id, option, 0, picks);
            default:
                await new SaveWiredEffectConfigEvent(service).Parse(_client, ClientPacket([(int)id, 1, option, "", .. pickList, 0, 1, 100, 1, 0, 0, 0]));
                break;
        }

        return SaveAnswer();
    }

    private async Task<string> SaveUiCondition(uint id, int groupOption, int quantifier, uint[] picks)
    {
        var service = new WiredConfigurationService(TestWiredConfigurationStore.Instance, null!, new FakeWordFilter(),
            TestLogging.For<WiredConfigurationService>(), new EverySaveInItsOwnSlot());
        _client.Packets.Clear();
        await new SaveWiredConditionConfigEvent(service).Parse(_client,
            ClientPacket([(int)id, 1, groupOption, "", picks.Length, .. picks.Select(pick => (object)(int)pick), quantifier, 1, 100, 1, 0, 0, 0]));

        return SaveAnswer();
    }

    private async Task<int?> SaveUi(TestClient client, params object[] block)
    {
        client.Packets.Clear();
        await new WiredUiUpdateConfigurationEvent(new UiWordFilter()).Parse(client, UiPacket(block));
        var reply = client.Packets.Where(packet => packet.Header == ServerPacketHeader.WiredUiUpdateResultComposer).ToArray();

        if (reply.Length == 0) {
            return null;
        }

        var frame = UiFrame(Assert.Single(reply).Body);
        Assert.Equal((int)(uint)block[0], frame.ReadInt());
        var code = frame.ReadInt();
        Assert.False(frame.HasDataRemaining());

        return code;
    }

    private async Task<string> OpenUiEditor(uint furni)
    {
        _client.Packets.Clear();
        await new WiredUiGetConfigurationEvent().Parse(_client, UiPacket(furni));

        return ReadBlock(UiFrame(Assert.Single(_client.Packets, packet => packet.Header == ServerPacketHeader.WiredUiConfigurationComposer).Body));
    }

    private async Task<string[]> UiInput(TestClient client, uint furni, int requestId, string input)
    {
        client.Packets.Clear();
        await new WiredUiInputEvent().Parse(client, UiPacket(furni, requestId, input, ""));
        RunGroupCycle();

        return UiEvents(client);
    }

    // The client's packets in order: window shows and closes, input results and the chat texts of the test stacks.
    private static string[] UiEvents(TestClient client) => [.. client.Packets.Select(packet =>
    {
        var frame = UiFrame(packet.Body);

        return packet.Header switch
        {
            ServerPacketHeader.WiredUiShowComposer => $"show {frame.ReadInt()}",
            ServerPacketHeader.WiredUiCloseComposer => $"close {frame.ReadInt()}",
            ServerPacketHeader.WiredUiInputResultComposer =>
                $"result {frame.ReadInt()} {frame.ReadInt()} {frame.ReadString()} {frame.ReadInt()} '{frame.ReadString()}'",
            ServerPacketHeader.ChatComposer or ServerPacketHeader.WhisperComposer => UiChatText(frame),
            _ => null
        };
    }).OfType<string>()];

    private static string? UiChatText(FlashIncomingPacket frame)
    {
        frame.ReadInt();
        var text = frame.ReadString();

        return text is "INPUT" or "CLOSED" or "YES" ? text : null;
    }

    private static string[] UiMessages(TestClient client) =>
        [.. ChatTexts(client, ServerPacketHeader.ChatComposer), .. ChatTexts(client, ServerPacketHeader.WhisperComposer)];

    private static string ReadBlock(FlashIncomingPacket frame)
    {
        var parts = new List<string> { frame.ReadInt().ToString(), frame.ReadShort().ToString() };
        var type = int.Parse(parts[1]);
        parts.Add($"'{frame.ReadString()}'");
        parts.Add($"'{frame.ReadString()}'");

        switch (type) {
            case 0:
                parts.AddRange([$"'{frame.ReadString()}'", $"'{frame.ReadString()}'"]);
                break;
            case 1:
                parts.AddRange([$"'{frame.ReadString()}'", $"'{frame.ReadString()}'"]);
                parts.Add(frame.ReadBool() ? $"'{frame.ReadString()}'" : "-");
                break;
            case 2:
                parts.AddRange([$"'{frame.ReadString()}'", $"'{frame.ReadString()}'", $"'{frame.ReadString()}'"]);
                break;
            case 3:
                var keys = new int[frame.ReadInt()];

                for (var index = 0; index < keys.Length; index++) {
                    keys[index] = frame.ReadInt();
                }

                parts.Add($"[{string.Join(',', keys)}]");
                parts.Add(frame.ReadBool() ? "wasd" : "-");
                parts.Add(frame.ReadBool() ? "repeat" : "-");
                break;
            case 5:
                parts.Add($"'{frame.ReadString()}'");

                for (var count = frame.ReadInt(); count > 0; count--) {
                    parts.Add($"'{frame.ReadString()}'='{frame.ReadString()}'");
                }

                break;
        }

        Assert.False(frame.HasDataRemaining());

        return string.Join(' ', parts);
    }

    private static string DescribeBlock(WiredUiWindow window) => window.Content switch
    {
        WiredUiKeyboard keyboard => $"{window} [{string.Join(',', keyboard.Keys)}]",
        WiredUiCutscene cutscene => $"{window} [{string.Join(',', cutscene.Options)}]",
        _ => window.ToString()
    };

    private static void AssertUiEnvironment(string[] listened, bool customUi, TestClient client)
    {
        var (sentListened, sentCustomUi) = UiEnvironment(client);

        Assert.Equal(listened, sentListened);
        Assert.Equal(customUi, sentCustomUi);
    }

    private static (string[] Listened, bool CustomUi) UiEnvironment(TestClient client)
    {
        var frame = UiFrame(client.Packets.Last(packet => packet.Header == ServerPacketHeader.WiredEnvironmentComposer).Body);
        frame.ReadBool();

        for (var count = frame.ReadInt(); count > 0; count--) {
            frame.ReadString();
        }

        var listened = new string[frame.ReadInt()];

        for (var index = 0; index < listened.Length; index++) {
            listened[index] = frame.ReadString();
        }

        var customUi = frame.ReadBool();
        Assert.False(frame.HasDataRemaining());

        return (listened, customUi);
    }

    // The trigger editor frame up to its context entries, then the one entry: type 10, the room's input names.
    private async Task<string[]> UiInputOptions()
    {
        _client.Packets.Clear();
        await new OpenWiredEvent().Parse(_room, _client, ClientPacket((int)UiInputTrigger));
        var frame = UiFrame(Assert.Single(_client.Packets, packet => packet.Header == ServerPacketHeader.WiredTriggeRconfigComposer).Body);
        frame.ReadInt();
        SkipInts(frame);
        SkipInts(frame);
        frame.ReadInt();
        frame.ReadUInt();
        frame.ReadString();
        SkipInts(frame);

        for (var count = frame.ReadInt(); count > 0; count--) {
            frame.ReadString();
        }

        SkipInts(frame);
        SkipInts(frame);
        frame.ReadInt();
        frame.ReadBool();

        for (var groups = 0; groups < 2; groups++) {
            for (var count = frame.ReadInt(); count > 0; count--) {
                SkipInts(frame);
            }
        }

        SkipInts(frame);
        SkipInts(frame);
        frame.ReadBool();
        Assert.Equal(1, frame.ReadInt());
        Assert.Equal(10, frame.ReadInt());
        var names = new string[frame.ReadInt()];

        for (var index = 0; index < names.Length; index++) {
            names[index] = frame.ReadString();
        }

        SkipInts(frame);
        Assert.False(frame.HasDataRemaining());

        return names;
    }

    private static FlashIncomingPacket UiFrame(byte[] body) => new() { Buffer = body };

    /// <summary>A client packet of big-endian ints, shorts, booleans and short-prefixed UTF-8 strings.</summary>
    private static FlashIncomingPacket UiPacket(params object[] values)
    {
        using var stream = new MemoryStream();

        foreach (var value in values) {
            switch (value) {
                case bool flag:
                    stream.WriteByte(flag ? (byte)1 : (byte)0);
                    break;
                case short number:
                    var shortBytes = new byte[2];
                    BinaryPrimitives.WriteInt16BigEndian(shortBytes, number);
                    stream.Write(shortBytes);
                    break;
                case string text:
                    var bytes = Encoding.UTF8.GetBytes(text);
                    var length = new byte[2];
                    BinaryPrimitives.WriteInt16BigEndian(length, (short)bytes.Length);
                    stream.Write(length);
                    stream.Write(bytes);
                    break;
                case uint id:
                    var idBytes = new byte[4];
                    BinaryPrimitives.WriteUInt32BigEndian(idBytes, id);
                    stream.Write(idBytes);
                    break;
                default:
                    var intBytes = new byte[4];
                    BinaryPrimitives.WriteInt32BigEndian(intBytes, (int)value);
                    stream.Write(intBytes);
                    break;
            }
        }

        return new FlashIncomingPacket { Buffer = stream.ToArray() };
    }

    private sealed class MemoryUiStore : IWiredUiWindowStore
    {
        public Dictionary<uint, WiredUiWindow> Windows { get; } = [];
        public Dictionary<uint, string> Classnames { get; } = [];

        public WiredUiWindow? Load(uint itemId) => Windows.GetValueOrDefault(itemId);

        public void Save(WiredUiWindow window, string classname)
        {
            Windows[window.FurniId] = window;
            Classnames[window.FurniId] = classname;
        }
    }

    // A digit run is blocked when it is a whole word between spaces, as the hotel filter does.
    private sealed class UiWordFilter : IWordFilterManager
    {
        public void Init() { }
        public string CheckMessage(string message) =>
            string.Join(' ', message.Split(' ').Select(word => word == "1234567890" ? "bobba" : word)).TrimEnd(' ');
        public bool CheckBannedWords(string message) => false;
        public bool IsFiltered(string message) => message.Contains("1234567890", StringComparison.Ordinal);
    }
}
