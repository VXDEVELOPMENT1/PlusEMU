using System.Text.Json;
using Plus.Communication.Flash;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Rooms.Engine;
using Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.AI;
using Plus.HabboHotel.Rooms.AI.Speech;
using Plus.HabboHotel.Rooms.Games.Teams;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Inventory.Furniture;
using Xunit;

namespace Plus.Tests;

// Habbo's Custom Context Menu: the Context Menu Item add-on (2004) adds items to the menu of a clicked user (3389) or furni (3571),
// and a click on a visible, enabled item (1390) fires User Clicks Context Menu (35) for its button id and menu type.
public partial class PlacedFurniRoomTests
{
    private const uint MenuItemA = 981, MenuItemB = 982, MenuItemC = 983, MenuTrigger = 984, MenuMessage = 985, MenuPlaceholder = 986;
    private const uint MenuPoster = 987;

    // Habbo's 50 ints: the menu type (1 user, 0 furni), the three visibility and enable conditions in turn, then floor, wall, users,
    // pets, bots, user scope and pet scope. A condition is enabled, mode, variable target, comparison, reference option, number and
    // reference target; slot 0 is visibility 1, slot 1 enable 1, slot 2 visibility 2 and so on.
    private static int[] MenuInts(int menuType = 1, int floor = 1, int wall = 1, int users = 1, int pets = 1, int bots = 1, int userScope = 0,
        int petScope = 0, params (int Slot, int[] Condition)[] conditions)
    {
        var ints = new List<int> { menuType };

        for (var slot = 0; slot < 6; slot++) {
            ints.AddRange([0, 0, 1, 1, 0, 0, -10]);
        }

        ints.AddRange([floor, wall, users, pets, bots, userScope, petScope]);
        var result = ints.ToArray();

        foreach (var (slot, condition) in conditions) {
            condition.CopyTo(result, 1 + 7 * slot);
        }

        return result;
    }

    [Fact]
    public void TheBoxesUseHabbosCodes()
    {
        foreach (var (name, category, code, defaults) in new[]
                 {
                     ("wf_xtra_context_menu_item", WiredBoxCategory.Addon, 2004, MenuInts()),
                     ("wf_trg_click_context_menu", WiredBoxCategory.Trigger, 35, new[] { 1 })
                 }) {
            Assert.True(WiredBoxRegistry.TryGet(name, out var descriptor), name);
            Assert.Equal((category, code), (descriptor.Category, descriptor.EditorCode));
            Assert.Equal(defaults, WiredNativeEditorProjection.DefaultNative(descriptor).OwnedIntParams.ToArray());
        }
    }

    [Theory]
    [InlineData("wave\tWave", 1, "saved")]
    [InlineData("wave\tWave", 0, "saved")]
    [InlineData("\t", 1, "saved")]
    [InlineData("wave_2\t" + Hundred, 1, "saved")]
    [InlineData("wave\t" + Hundred + "1", 1, "wiredfurni.error.context_menu.invalid_text")]
    [InlineData("wave\t  ", 1, "wiredfurni.error.context_menu.invalid_text")]
    [InlineData("wave\tWave\tagain", 1, "wiredfurni.error.context_menu.invalid_text")]
    [InlineData("\tWave\n", 1, "wiredfurni.error.context_menu.invalid_text")]
    [InlineData("bad-id\tWave", 1, "wiredfurni.error.context_menu.invalid_id")]
    [InlineData("123456789012345678901234567890123\tWave", 1, "wiredfurni.error.context_menu.invalid_id")]
    [InlineData("wave\tWave", 2, "dropped")]
    public async Task TheMenuItemSavesLikeHabbo(string text, int menuType, string answer)
    {
        PrepareTwoUsers();

        Assert.Equal(answer, Answer(await SaveMenuItem(MenuItemA, 1, text, MenuInts(menuType))));
    }

    private const string Hundred = "1234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890";

    [Fact]
    public async Task AnEnabledConditionNeedsAVariableItCanRead()
    {
        EditedVariableRoom();
        const string Invalid = "wiredfurni.error.context_menu.invalid_predicate";

        Assert.Equal(Invalid, await SaveMenuItem(MenuItemA, 1, "a\tA", MenuInts(conditions: (0, [1, 0, 1, 1, 0, 0, -10]))));
        Assert.Equal(Invalid, await SaveMenuItem(MenuItemA, 1, "a\tA", MenuInts(conditions: (1, [1, 2, 1, 1, 0, 0, -10])),
            Variables((2, $"user:{EditedNoValue}"))));
        Assert.Equal(Invalid, await SaveMenuItem(MenuItemA, 1, "a\tA", MenuInts(conditions: (0, [1, 0, 1, 1, 0, 0, -10])),
            Variables((0, $"furni:{EditedFurni}"))));
        Assert.Equal("wiredfurni.params.variables.reference_value.invalid", await SaveMenuItem(MenuItemA, 1, "a\tA",
            MenuInts(conditions: (0, [1, 2, 1, 1, 1, 0, 1])), Variables((0, $"user:{EditedUser}"), (1, $"user:{EditedNoValue}"))));
        Assert.Equal("saved", await SaveMenuItem(MenuItemA, 1, "a\tA", MenuInts(conditions: (0, [1, 0, 1, 1, 0, 0, -10])),
            Variables((0, $"user:{EditedNoValue}"))));
        Assert.Equal("saved", await SaveMenuItem(MenuItemB, 2, "b\tB", MenuInts(0, conditions: (0, [1, 2, 0, 1, 0, 20, -10])),
            Variables((0, $"furni:{EditedFurni}"))));
    }

    [Theory]
    [InlineData("wave", 1, "saved")]
    [InlineData("wave", 0, "saved")]
    [InlineData("", 1, "saved")]
    [InlineData("wave", 2, "dropped")]
    public async Task TheClickTriggerSavesAMenuTypeAndAButtonId(string buttonId, int menuType, string answer)
    {
        PrepareTwoUsers();

        Assert.Equal(answer, Answer(await SaveMenuTrigger(buttonId, menuType)));
    }

    [Fact]
    public async Task SavedBoxesLoadBackFromTheirStoredRows()
    {
        PrepareTwoUsers();
        await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts(), userSources: Sources((0, 11)));
        await SaveMenuTrigger("wave");

        foreach (var (id, name) in new[] { (MenuItemA, "wf_xtra_context_menu_item"), (MenuTrigger, "wf_trg_click_context_menu") }) {
            Assert.True(_room.GetWired().TryGet(id, out var box));
            var stored = (IWiredConfiguredItem)box!;
            var row = Assert.IsType<WiredConfiguration>(WiredConfigurationStore.DecodeRow(id, name, JsonSerializer.Serialize(stored.Configuration.Origin!.Native)));

            Assert.Equal(stored.Configuration.IntParams.ToArray(), row.IntParams.ToArray());
            Assert.Equal(stored.Configuration.Text, row.Text);
        }

        // The editor saves an unpicked variable as "n", and Habbo stores it as "0".
        Assert.True(_room.GetWired().TryGet(MenuItemA, out var addon));
        Assert.All(((IWiredConfiguredItem)addon!).Configuration.VariableIds, id => Assert.Equal("0", id));
    }

    [Fact]
    public async Task ClickingAUserSendsTheMenuInAddOnOrderWithPlaceholdersFilled()
    {
        var (_, _, visitor, _, _) = PrepareTwoUsers();
        Assert.Equal("saved", await SaveMenuItem(MenuItemB, 2, "second\tSecond", MenuInts()));
        Assert.Equal("saved", await SaveMenuItem(MenuItemA, 1, "first\tHello $(who)", MenuInts()));
        Assert.Equal("saved", await SaveMenuItem(MenuItemC, 3, "\t", MenuInts()));
        PlaceSavedBox(MenuPlaceholder, "wf_xtra_global_placeholder", 3, 3, 0);
        _client.Packets.Clear();
        await new SaveWiredAddonConfigEvent(MenuSaveService()).Parse(_client, ClientPacket((int)MenuPlaceholder, 3, 0, 0, 0, "who\tfriend", 0, 0, 0, 0, 0));
        Assert.Equal("saved", SaveAnswer());

        var menu = await ClickUser(_client, visitor.VirtualId);

        Assert.Equal((visitor.VirtualId, true), (menu.RoomIndex, menu.OpenMenu));
        Assert.Equal(new[] { ((int)MenuItemA, "Hello friend", true), ((int)MenuItemB, "Second", true) }, menu.Items);
    }

    [Fact]
    public async Task ClickingAUserWithoutItemsSendsAnEmptyMenu()
    {
        var (_, _, visitor, _, _) = PrepareTwoUsers();
        await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts(0));

        var menu = await ClickUser(_client, visitor.VirtualId);

        Assert.Equal((visitor.VirtualId, true), (menu.RoomIndex, menu.OpenMenu));
        Assert.Empty(menu.Items);
    }

    [Theory]
    [InlineData(1, 0, Team.None, Team.None, true, true)]
    [InlineData(0, 0, Team.None, Team.None, false, false)]
    [InlineData(1, 2, Team.None, Team.None, true, false)]
    [InlineData(1, 3, Team.None, Team.None, false, true)]
    [InlineData(1, 1, Team.Red, Team.Red, true, true)]
    [InlineData(1, 1, Team.Red, Team.Blue, false, true)]
    [InlineData(1, 1, Team.None, Team.None, false, false)]
    [InlineData(1, 4, Team.Red, Team.Blue, true, false)]
    [InlineData(1, 4, Team.Red, Team.Red, false, false)]
    public async Task TheUserScopeDecidesOnWhichAvatarsTheItemShows(int users, int userScope, Team viewerTeam, Team otherTeam, bool onOther, bool onSelf)
    {
        var (_, owner, visitor, _, _) = PrepareTwoUsers();
        (owner.Team, visitor.Team) = (viewerTeam, otherTeam);
        await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts(users: users, userScope: userScope));

        Assert.Equal(onOther, (await ClickUser(_client, visitor.VirtualId)).Items.Length == 1);
        Assert.Equal(onSelf, (await ClickUser(_client, owner.VirtualId)).Items.Length == 1);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task ABotShowsTheItemOnlyWithBotsSwitchedOn(int bots, bool shown)
    {
        PrepareTwoUsers();
        var speech = new List<RandomSpeech>();
        var bot = _room.GetRoomUserManager().DeployBot(new(1, RoomId, "generic", "stand", "Robbie", "", "hr-100", 2, 2, 0, 6, 0, 0, 0, 0, ref speech, "M", 0,
            7, false, 7, false, 0), null!);
        await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts(bots: bots));

        Assert.Equal(shown, (await ClickUser(_client, bot.VirtualId)).Items.Length == 1);
    }

    [Theory]
    [InlineData(0, 0, 7, false)]
    [InlineData(1, 0, 9, true)]
    [InlineData(1, 1, 7, true)]
    [InlineData(1, 1, 9, false)]
    [InlineData(1, 2, 7, false)]
    [InlineData(1, 2, 9, true)]
    public async Task APetShowsTheItemWithPetsSwitchedOnAndTheScopeMatched(int pets, int petScope, int petOwner, bool shown)
    {
        PrepareTwoUsers();
        var speech = new List<RandomSpeech>();
        var pet = _room.GetRoomUserManager().DeployBot(new(80, RoomId, "pet", "freeroam", "Rex", "", "hr-100", 2, 2, 0, 0, 0, 0, 0, 0, ref speech, "M", 0,
            petOwner, false, 7, false, 0), new Pet(80, petOwner, RoomId, "Rex", 0, "0", "ffffff", 0, 100, 100, 0, DateTimeOffset.UnixEpoch, 2, 2, 0, 0, 0, 0, 0, "", "owner"));
        await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts(pets: pets, petScope: petScope));

        Assert.Equal(shown, (await ClickUser(_client, pet.VirtualId)).Items.Length == 1);
    }

    // The viewer holds ec_u = 7; the visitor holds nothing. User source 0 reads the viewer, 11 the clicked user.
    [Theory]
    [InlineData(0, 0, 8, true)]
    [InlineData(1, 0, 7, true)]
    [InlineData(2, 0, 6, true)]
    [InlineData(3, 0, 6, false)]
    [InlineData(4, 0, 7, false)]
    [InlineData(5, 0, 7, true)]
    [InlineData(1, 11, 7, false)]
    public async Task VisibilityConditionsCompareWithHabbosOperators(int comparison, int userSource, int number, bool shown)
    {
        var (_, visitor) = MenuVariableRoom();
        Assert.Equal("saved", await SaveMenuItem(MenuItemA, 1, "a\tA", MenuInts(conditions: (0, [1, 2, 1, comparison, 0, number, -10])),
            Variables((0, $"user:{EditedUser}")), Sources((0, userSource))));

        Assert.Equal(shown, (await ClickUser(_client, visitor.VirtualId)).Items.Length == 1);
    }

    [Fact]
    public async Task EnableConditionsGreyOutAnItemAndReadTheClickedUserOnUserMenus()
    {
        var (owner, visitor) = MenuVariableRoom();
        // Enabled while the clicked user holds ec_u; shown while ec_u is below the room variable (7 < 9).
        Assert.Equal("saved", await SaveMenuItem(MenuItemA, 1, "a\tA",
            MenuInts(conditions: [(0, [1, 2, 1, 0, 1, 0, -10]), (1, [1, 0, 1, 1, 0, 0, -10])]),
            Variables((0, $"user:{EditedUser}"), (1, $"room:{EditedRoom}"), (2, $"user:{EditedUser}")), Sources((2, 11))));

        Assert.Equal(new[] { ((int)MenuItemA, "A", false) }, (await ClickUser(_client, visitor.VirtualId)).Items);
        Assert.Equal(new[] { ((int)MenuItemA, "A", true) }, (await ClickUser(_client, owner.VirtualId)).Items);
    }

    [Fact]
    public async Task ClickingAFurniSendsItsMenuWithFurniConditionsOnThatFurni()
    {
        MenuVariableRoom();
        Assert.Equal("saved", await SaveMenuItem(MenuItemA, 1, "big\tBig", MenuInts(0, conditions: (0, [1, 2, 0, 2, 0, 15, -10])),
            Variables((0, $"furni:{EditedFurni}"))));
        Assert.Equal("saved", await SaveMenuItem(MenuItemB, 2, "user\tUser", MenuInts()));

        Assert.Null(await ClickFurni((int)HeldFurniA));
        var menu = Assert.NotNull(await ClickFurni((int)HeldFurniB));

        Assert.Equal((int)HeldFurniB, menu.FurniId);
        Assert.Equal(new[] { ((int)MenuItemA, "Big", true) }, menu.Items);
    }

    [Fact]
    public async Task FloorAndWallSwitchesDecideWhichFurniShowTheItem()
    {
        MenuVariableRoom();
        var poster = Furni(MenuPoster, InteractionType.None, WiredBoxType.None, ItemType.Wall);
        poster.WallCoordinates = ":w=1,1 l=0,0 l";
        Assert.True(_room.GetRoomItemHandler().SetWallItem(_client, poster));
        Assert.Equal("saved", await SaveMenuItem(MenuItemA, 1, "wall\tWall", MenuInts(0, floor: 0)));

        Assert.Null(await ClickFurni((int)HeldFurniA));
        var menu = Assert.NotNull(await ClickFurni(-(int)MenuPoster));

        Assert.Equal(-(int)MenuPoster, menu.FurniId);
        Assert.Equal(new[] { ((int)MenuItemA, "Wall", true) }, menu.Items);
    }

    [Fact]
    public async Task ClickingAVisibleEnabledUserItemFiresTheTriggerOnTheClickedUser()
    {
        var (_, _, visitor, visitorClient, _) = PrepareTwoUsers();
        await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts());
        await SaveMenuTrigger("wave");

        await ClickMenu(_client, true, visitor.VirtualId, (int)MenuItemA);

        Assert.Contains("clicked", MenuMessages(visitorClient));
        Assert.DoesNotContain("clicked", MenuMessages(_client));
    }

    [Theory]
    [InlineData("wave", 1, 3, true, (int)MenuItemA)]
    [InlineData("wave", 0, 0, true, (int)MenuItemA)]
    [InlineData("wave", 1, 0, false, (int)MenuItemA)]
    [InlineData("other", 1, 0, true, (int)MenuItemA)]
    [InlineData("wave", 1, 0, true, (int)MenuItemC)]
    public async Task AClickIsIgnoredUnlessTheItemIsVisibleEnabledAndOfTheTriggersMenuType(string button, int triggerType, int userScope, bool userMenu, int itemId)
    {
        var (_, _, visitor, visitorClient, _) = PrepareTwoUsers();
        await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts(userScope: userScope));
        await SaveMenuItem(MenuItemB, 2, "other\tOther", MenuInts(0));
        await SaveMenuTrigger(button, triggerType);

        await ClickMenu(_client, userMenu, visitor.VirtualId, itemId);

        Assert.DoesNotContain("clicked", MenuMessages(visitorClient));
    }

    [Fact]
    public async Task ADisabledItemIgnoresAClick()
    {
        var (owner, _) = MenuVariableRoom();
        Assert.Equal("saved", await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts(conditions: (1, [1, 1, 1, 1, 0, 0, -10])),
            Variables((2, $"user:{EditedUser}"))));
        Assert.Equal("saved", await SaveMenuTrigger("wave", messageSource: 0));

        await ClickMenu(_client, true, owner.VirtualId, (int)MenuItemA);

        Assert.DoesNotContain("clicked", MenuMessages(_client));
    }

    [Fact]
    public async Task ClickingAFurniItemFiresTheFurniMenuTriggerForTheClicker()
    {
        MenuVariableRoom();
        Assert.Equal("saved", await SaveMenuItem(MenuItemA, 1, "wave\tWave", MenuInts(0)));
        Assert.Equal("saved", await SaveMenuTrigger("wave", 0, messageSource: 0));

        await ClickMenu(_client, false, (int)HeldFurniA, (int)MenuItemA);

        Assert.Contains("clicked", MenuMessages(_client));
    }

    [Fact]
    public async Task TheTriggerEditorListsTheRoomsMenuItems()
    {
        PrepareTwoUsers();
        await SaveMenuItem(MenuItemB, 2, "wave\tWave", MenuInts());
        await SaveMenuItem(MenuItemA, 1, "bow\tBow", MenuInts(0));
        await SaveMenuItem(MenuItemC, 3, "\t", MenuInts());
        await SaveMenuTrigger("wave");

        _client.Packets.Clear();
        await new OpenWiredEvent().Parse(_room, _client, ClientPacket((int)MenuTrigger));
        var frame = new FlashIncomingPacket { Buffer = Assert.Single(_client.Packets, packet => packet.Header == ServerPacketHeader.WiredTriggeRconfigComposer).Body };

        Assert.Equal(new[] { ((int)MenuItemA, "bow", false), ((int)MenuItemB, "wave", true) }, TriggerEditorOptions(frame));
    }

    [Fact]
    public void PlacingAMenuItemMakesTheClientWaitForTheClickResponse()
    {
        var (wired, owner, _, _, _) = PrepareTwoUsers();
        wired.SnapshotEnqueued(_client, [], [owner]);
        wired.SendEnvironment(_client);
        Assert.False(RequiresClickResponse(_client));

        PlaceSavedBox(MenuItemA, "wf_xtra_context_menu_item", 3, 3, 1);
        Assert.True(RequiresClickResponse(_client));

        _client.Packets.Clear();
        Assert.True(_room.GetWired().TryRemove(MenuItemA));
        Assert.False(RequiresClickResponse(_client));
    }

    private static bool RequiresClickResponse(TestClient client) =>
        new FlashIncomingPacket { Buffer = client.Packets.Last(packet => packet.Header == ServerPacketHeader.WiredEnvironmentComposer).Body }.ReadBool();

    // The trigger editor frame up to its context entries, then context 11: count, then item id, button id and user menu per add-on.
    private static (int, string, bool)[] TriggerEditorOptions(FlashIncomingPacket frame)
    {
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
        Assert.Equal(11, frame.ReadInt());
        var options = new (int, string, bool)[frame.ReadInt()];

        for (var index = 0; index < options.Length; index++) {
            options[index] = (frame.ReadInt(), frame.ReadString(), frame.ReadBool());
        }

        Assert.Equal(new[] { 1 }, ReadInts(frame));
        Assert.False(frame.HasDataRemaining());

        return options;
    }

    private static int[] ReadInts(FlashIncomingPacket frame) => [.. Enumerable.Range(0, frame.ReadInt()).Select(_ => frame.ReadInt())];

    private static (int, string, bool)[] ReadMenu(FlashIncomingPacket frame)
    {
        var items = new (int, string, bool)[frame.ReadInt()];

        for (var index = 0; index < items.Length; index++) {
            items[index] = (frame.ReadInt(), frame.ReadString(), frame.ReadBool());
        }

        Assert.False(frame.HasDataRemaining());

        return items;
    }

    private async Task<(int RoomIndex, bool OpenMenu, (int, string, bool)[] Items)> ClickUser(TestClient client, int virtualId)
    {
        client.Packets.Clear();
        await new WiredClickUserEvent().Parse(_room, client, ClientPacket(virtualId));
        var frame = new FlashIncomingPacket { Buffer = Assert.Single(client.Packets, packet => packet.Header == ServerPacketHeader.WiredClickUserResponseComposer).Body };

        return (frame.ReadInt(), frame.ReadBool(), ReadMenu(frame));
    }

    // The furni menu the click answers with, or null when none is sent. A wall item is clicked by its negative id.
    private async Task<(int FurniId, (int, string, bool)[] Items)?> ClickFurni(int furniId)
    {
        _client.Packets.Clear();
        await new ClickFurniEvent(new FurnitureUseService(null!, null!)).Parse(_room, _client, ClientPacket(furniId, 0));
        var sent = _client.Packets.Where(packet => packet.Header == ServerPacketHeader.WiredClickFurniResponseComposer).ToArray();

        if (sent.Length == 0) {
            return null;
        }

        var frame = new FlashIncomingPacket { Buffer = Assert.Single(sent).Body };

        return (frame.ReadInt(), ReadMenu(frame));
    }

    private async Task ClickMenu(TestClient client, bool userMenu, int target, int itemId)
    {
        await new WiredContextMenuClickEvent().Parse(_room, client, ClientPacket(userMenu, target, itemId));
        _room.GetWired().OnFastCycle();
        _room.GetWired().OnCycle();
    }

    // The variable room with its given variables, and a visitor who holds none.
    private (RoomUser Owner, RoomUser Visitor) MenuVariableRoom()
    {
        var owner = EditedVariableRoom();
        GiveEditedVariables(owner, HeldFurniB);
        var visitorClient = new TestClient();
        visitorClient.SetHabbo(new Habbo { Id = 8, Username = "guest", CurrentRoom = _room, Access = UserAccess.Empty });
        visitorClient.GetHabbo().IgnoresComponent = new([]);
        typeof(RoomUserManager).GetField("_rewards", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(_room.GetRoomUserManager(), new TestRewardProgress());
        Assert.True(_room.GetRoomUserManager().AddAvatarToRoom(visitorClient));

        return (owner, Assert.IsType<RoomUser>(_room.GetRoomUserManager().GetRoomUserByHabbo(8)));
    }

    private static string[] Variables(params (int Slot, string Id)[] picked)
    {
        var ids = Enumerable.Repeat("n", 12).ToArray();

        foreach (var (slot, id) in picked) {
            ids[slot] = id;
        }

        return ids;
    }

    private static int[] Sources(params (int Slot, int Source)[] picked)
    {
        var sources = new int[12];

        foreach (var (slot, source) in picked) {
            sources[slot] = source;
        }

        return sources;
    }

    private static string[] MenuMessages(TestClient client) =>
        [.. ChatTexts(client, ServerPacketHeader.ChatComposer), .. ChatTexts(client, ServerPacketHeader.WhisperComposer)];

    private static WiredConfigurationService MenuSaveService() =>
        new(TestWiredConfigurationStore.Instance, null!, new FakeWordFilter(), TestLogging.For<WiredConfigurationService>(), new EverySaveInItsOwnSlot());

    private static string Answer(string answer) => answer is "saved" or "dropped" || answer.StartsWith("wiredfurni.", StringComparison.Ordinal) ? answer : "dropped";

    // The add-on save as Habbo's editor sends it: ints, text, no picks, 12 furni sources, 12 user sources, 12 variables, no second picks.
    private async Task<string> SaveMenuItem(uint id, double height, string text, int[] ints, string[]? variables = null, int[]? userSources = null)
    {
        if (!_room.GetWired().TryGet(id, out _)) {
            PlaceSavedBox(id, "wf_xtra_context_menu_item", 3, 3, height);
        }

        variables ??= Variables();
        userSources ??= Sources();
        _client.Packets.Clear();
        await new SaveWiredAddonConfigEvent(MenuSaveService()).Parse(_client,
            ClientPacket([(int)id, ints.Length, .. ints.Cast<object>(), text, 0, 12, .. new int[12].Cast<object>(), 12, .. userSources.Cast<object>(),
                variables.Length, .. variables.Cast<object>(), 0]));

        return SaveAnswer();
    }

    // The trigger with a Show Message to the clicked user (11) or the clicker (0).
    private async Task<string> SaveMenuTrigger(string buttonId, int menuType = 1, int messageSource = 11)
    {
        if (!_room.GetWired().TryGet(MenuTrigger, out _)) {
            PlaceSavedBox(MenuTrigger, "wf_trg_click_context_menu", 0, 3, 0);
            PlaceSavedBox(MenuMessage, "wf_act_show_message", 0, 3, 1);
            _client.Packets.Clear();
            await new SaveWiredEffectConfigEvent(MenuSaveService()).Parse(_client,
                ClientPacket((int)MenuMessage, 3, 0, 202, -1, "clicked", 0, 0, 0, 1, messageSource, 0, 0));
            Assert.Equal("saved", SaveAnswer());
        }

        _client.Packets.Clear();
        await new SaveWiredTriggerConfigEvent(MenuSaveService()).Parse(_client, ClientPacket((int)MenuTrigger, 1, menuType, buttonId, 0, 0, 0, 0, 0));

        return SaveAnswer();
    }
}
