using System.Runtime.CompilerServices;
using Plus.Communication.Flash;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Navigator;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Navigator;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public sealed class NavigatorPreferenceTests
{
    private const int UserId = 7;

    [Fact]
    public void NavigatorPacketsUseTheOfficialHeaderIds()
    {
        Assert.Equal(399u, ClientPacketHeader.NavigatorAddSavedSearchEvent);
        Assert.Equal(1145u, ClientPacketHeader.NavigatorDeleteSavedSearchEvent);
        Assert.Equal(2581u, ClientPacketHeader.SetNewNavigatorWindowPreferencesEvent);
        Assert.Equal(2238u, ClientPacketHeader.NavigatorSetSearchCodeViewModeEvent);
        Assert.Equal(1694u, ClientPacketHeader.NavigatorAddCollapsedCategoryEvent);
        Assert.Equal(462u, ClientPacketHeader.NavigatorRemoveCollapsedCategoryEvent);
        Assert.Equal(2675u, ClientPacketHeader.GetCategoriesWithUserCountEvent);
        Assert.Equal(1230u, ServerPacketHeader.NavigatorSavedSearchesComposer);
        Assert.Equal(3286u, ServerPacketHeader.CategoriesWithVisitorCountComposer);
    }

    [Fact]
    public async Task AddingASavedSearchStoresItAndSendsTheWholeList()
    {
        var (store, service, client, sent) = Setup();

        await new NavigatorAddSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming("hotel_view", "owner:Alice"));
        await new NavigatorAddSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming("popular", ""));

        Assert.Equal(new[] { ("hotel_view", "owner:Alice"), ("popular", "") }, store.GetSavedSearches(UserId).Select(search => (search.SearchCode, search.Filter)));
        Assert.Equal(2, sent.Count);
        Assert.All(sent, packet => Assert.Equal(ServerPacketHeader.NavigatorSavedSearchesComposer, packet.Header));
        Assert.Equal(SavedSearchRows(store), ReadSavedSearches(sent[1].Payload));
    }

    [Fact]
    public async Task TheSameSavedSearchIsStoredOnce()
    {
        var (store, service, client, sent) = Setup();

        await new NavigatorAddSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming("hotel_view", "cafe"));
        await new NavigatorAddSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming("hotel_view", "cafe"));

        Assert.Single(store.GetSavedSearches(UserId));
        Assert.Single(ReadSavedSearches(sent[^1].Payload));
    }

    [Fact]
    public async Task AUserKeepsAtMostFiftySavedSearches()
    {
        var (store, service, client, _) = Setup();

        for (var index = 0; index < 51; index++) {
            await new NavigatorAddSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming("hotel_view", "search " + index));
        }

        Assert.Equal(50, store.GetSavedSearches(UserId).Count);
        Assert.DoesNotContain(store.GetSavedSearches(UserId), search => search.Filter == "search 50");
    }

    [Theory]
    [InlineData("", "cafe")]
    [InlineData("a_search_code_that_is_much_longer_than_sixty_four_characters_long", "")]
    public async Task AnEmptyOrTooLongSearchCodeIsIgnored(string searchCode, string filter)
    {
        var (store, service, client, sent) = Setup();

        await new NavigatorAddSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming(searchCode, filter));

        Assert.Empty(store.GetSavedSearches(UserId));
        Assert.Empty(sent);
    }

    [Fact]
    public async Task AFilterLongerThan128CharactersIsIgnored()
    {
        var (store, service, client, sent) = Setup();

        await new NavigatorAddSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming("hotel_view", new string('a', 129)));
        await new NavigatorAddSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming("hotel_view", new string('b', 128)));

        Assert.Equal(new[] { new string('b', 128) }, store.GetSavedSearches(UserId).Select(search => search.Filter));
        Assert.Single(sent);
    }

    [Fact]
    public async Task DeletingASavedSearchRemovesOnlyTheUsersOwnSearchAndSendsTheList()
    {
        var (store, service, client, sent) = Setup();
        store.AddSavedSearch(UserId, "hotel_view", "mine");
        store.AddSavedSearch(UserId, "popular", "keep");
        store.AddSavedSearch(8, "hotel_view", "theirs");
        var mine = store.GetSavedSearches(UserId)[0].Id;
        var theirs = store.GetSavedSearches(8)[0].Id;

        await new NavigatorDeleteSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming(mine));
        await new NavigatorDeleteSavedSearchEvent(service).Parse(client, HabbiconTestSupport.Incoming(theirs));

        Assert.Equal(new[] { "keep" }, store.GetSavedSearches(UserId).Select(search => search.Filter));
        Assert.Equal(new[] { "theirs" }, store.GetSavedSearches(8).Select(search => search.Filter));
        Assert.Equal(ServerPacketHeader.NavigatorSavedSearchesComposer, sent[0].Header);
        Assert.Equal(SavedSearchRows(store), ReadSavedSearches(sent[0].Payload));
    }

    [Fact]
    public async Task WindowPreferencesAreStoredInTheOfficialFieldOrder()
    {
        var (store, service, client, sent) = Setup();

        await new SetNewNavigatorWindowPreferencesEvent(service).Parse(client, HabbiconTestSupport.Incoming(120, 80, 425, 640, true, 1));

        Assert.Equal(new NavigatorWindowPreferences(120, 80, 425, 640, true, 1), store.GetWindow(UserId));
        Assert.Empty(sent);
    }

    [Fact]
    public async Task AnUnknownResultsModeIsStoredAsTheListMode()
    {
        var (store, service, client, _) = Setup();

        await new SetNewNavigatorWindowPreferencesEvent(service).Parse(client, HabbiconTestSupport.Incoming(1, 2, 3, 4, false, 7));

        Assert.Equal(new NavigatorWindowPreferences(1, 2, 3, 4, false, 0), store.GetWindow(UserId));
    }

    [Fact]
    public async Task TheSearchCodeViewModeIsStoredOnlyForListOrThumbnails()
    {
        var (store, service, client, sent) = Setup();

        await new NavigatorSetSearchCodeViewModeEvent(service).Parse(client, HabbiconTestSupport.Incoming("popular", 1));
        await new NavigatorSetSearchCodeViewModeEvent(service).Parse(client, HabbiconTestSupport.Incoming("official-root", 0));
        await new NavigatorSetSearchCodeViewModeEvent(service).Parse(client, HabbiconTestSupport.Incoming("bad", 2));
        await new NavigatorSetSearchCodeViewModeEvent(service).Parse(client, HabbiconTestSupport.Incoming("worse", -1));

        Assert.Equal(new Dictionary<string, int> { ["popular"] = 1, ["official-root"] = 0 }, store.GetViewModes(UserId));
        Assert.Empty(sent);
    }

    [Fact]
    public async Task CollapsedCategoriesAreAddedOnceAndRemoved()
    {
        var (store, service, client, sent) = Setup();

        await new NavigatorAddCollapsedCategoryEvent(service).Parse(client, HabbiconTestSupport.Incoming("popular"));
        await new NavigatorAddCollapsedCategoryEvent(service).Parse(client, HabbiconTestSupport.Incoming("popular"));
        await new NavigatorAddCollapsedCategoryEvent(service).Parse(client, HabbiconTestSupport.Incoming("my_rooms"));
        await new NavigatorRemoveCollapsedCategoryEvent(service).Parse(client, HabbiconTestSupport.Incoming("my_rooms"));

        Assert.Equal(new[] { "popular" }, store.GetCollapsedCategories(UserId));
        Assert.Empty(sent);
    }

    [Fact]
    public async Task AUserKeepsAtMostOneHundredCollapsedCategoriesAndViewModes()
    {
        var (store, service, client, _) = Setup();

        for (var index = 0; index < 101; index++) {
            await new NavigatorAddCollapsedCategoryEvent(service).Parse(client, HabbiconTestSupport.Incoming("code" + index));
            await new NavigatorSetSearchCodeViewModeEvent(service).Parse(client, HabbiconTestSupport.Incoming("code" + index, 1));
        }

        await new NavigatorSetSearchCodeViewModeEvent(service).Parse(client, HabbiconTestSupport.Incoming("code0", 0));

        Assert.Equal(100, store.GetCollapsedCategories(UserId).Count);
        Assert.DoesNotContain("code100", store.GetCollapsedCategories(UserId));
        Assert.Equal(100, store.GetViewModes(UserId).Count);
        Assert.False(store.GetViewModes(UserId).ContainsKey("code100"));
        Assert.Equal(0, store.GetViewModes(UserId)["code0"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a_search_code_that_is_much_longer_than_sixty_four_characters_long")]
    public async Task AnEmptyOrTooLongCategoryCodeIsIgnored(string searchCode)
    {
        var (store, service, client, _) = Setup();

        await new NavigatorAddCollapsedCategoryEvent(service).Parse(client, HabbiconTestSupport.Incoming(searchCode));
        await new NavigatorSetSearchCodeViewModeEvent(service).Parse(client, HabbiconTestSupport.Incoming(searchCode, 1));

        Assert.Empty(store.GetCollapsedCategories(UserId));
        Assert.Empty(store.GetViewModes(UserId));
    }

    [Fact]
    public void InitializeSendsTheStoredCollapsedCategoriesSavedSearchesAndWindow()
    {
        var store = new MemoryNavigatorPreferenceStore();
        store.AddCollapsedCategory(UserId, "popular");
        store.AddSavedSearch(UserId, "hotel_view", "cafe");
        store.SaveWindow(UserId, new(10, 20, 425, 700, true, 1));
        store.AddCollapsedCategory(8, "other");
        var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = UserId });

        new NavigatorPresentationService(Manager([new TopLevelItem(1, "hotel_view", "", "")], []), null!, store).InitializeNewNavigator(client);

        Assert.Equal(new[]
        {
            ServerPacketHeader.NavigatorMetaDataParserComposer,
            ServerPacketHeader.NavigatorLiftedRoomsComposer,
            ServerPacketHeader.NavigatorCollapsedCategoriesComposer,
            ServerPacketHeader.NavigatorSavedSearchesComposer,
            ServerPacketHeader.NavigatorPreferencesComposer,
        }, sent.Select(packet => packet.Header));

        var collapsed = new FlashIncomingPacket { Buffer = sent[2].Payload };
        Assert.Equal((1, "popular"), (collapsed.ReadInt(), collapsed.ReadString()));
        Assert.False(collapsed.HasDataRemaining());

        Assert.Equal(SavedSearchRows(store), ReadSavedSearches(sent[3].Payload));

        var window = new FlashIncomingPacket { Buffer = sent[4].Payload };
        Assert.Equal((10, 20, 425, 700, true, 1), (window.ReadInt(), window.ReadInt(), window.ReadInt(), window.ReadInt(), window.ReadBool(), window.ReadInt()));
        Assert.False(window.HasDataRemaining());
    }

    [Fact]
    public void InitializeSendsTheDefaultWindowAndEmptyListsForANewUser()
    {
        var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = UserId });

        new NavigatorPresentationService(Manager([], []), null!, new MemoryNavigatorPreferenceStore()).InitializeNewNavigator(client);

        var collapsed = new FlashIncomingPacket { Buffer = sent[2].Payload };
        Assert.Equal(0, collapsed.ReadInt());
        Assert.False(collapsed.HasDataRemaining());
        Assert.Empty(ReadSavedSearches(sent[3].Payload));
        var window = new FlashIncomingPacket { Buffer = sent[4].Payload };
        Assert.Equal((68, 42, 425, 592, false, 0), (window.ReadInt(), window.ReadInt(), window.ReadInt(), window.ReadInt(), window.ReadBool(), window.ReadInt()));
        Assert.False(window.HasDataRemaining());
    }

    [Fact]
    public void SearchResultsUseTheUsersStoredViewMode()
    {
        var store = new MemoryNavigatorPreferenceStore();
        store.SetViewMode(UserId, "popular_cat", 1);
        store.SetViewMode(UserId, "thumb_cat", 0);
        store.SetViewMode(8, "list_cat", 1);
        var categories = new List<SearchResultList>
        {
            Category(1, "popular_cat", NavigatorViewMode.Regular),
            Category(2, "thumb_cat", NavigatorViewMode.Thumbnail),
            Category(3, "list_cat", NavigatorViewMode.Regular),
        };
        var navigator = CatalogSnapshotTestSupport.Proxy<INavigatorManager>((method, _) => method switch
        {
            nameof(INavigatorManager.GetCategoriessForSearch) => categories,
            _ => throw new InvalidOperationException(method)
        });
        var rooms = CatalogSnapshotTestSupport.Proxy<IRoomManager>((method, _) =>
            method == nameof(IRoomManager.GetRoomsByCategory) ? new List<Room>() : throw new InvalidOperationException(method));
        var unused = CatalogSnapshotTestSupport.Proxy<INavigatorSearchStore>((method, _) => throw new InvalidOperationException(method));
        var groups = CatalogSnapshotTestSupport.Proxy<IGroupManager>((method, _) => throw new InvalidOperationException(method));
        var loader = CatalogSnapshotTestSupport.Proxy<IRoomDataLoader>((method, _) => throw new InvalidOperationException(method));
        var (client, _) = HabbiconTestSupport.Client(new Habbo { Id = UserId });

        var snapshot = new NavigatorSearchService(navigator, unused, rooms, groups, loader, store).Search(client, "hotel_view", "");

        Assert.Equal(new[] { ("popular_cat", 1), ("thumb_cat", 0), ("list_cat", 0) }, snapshot.Results.Select(block => (block.CategoryIdentifier, block.ViewMode)));
    }

    [Fact]
    public async Task CategoriesWithUserCountSendsTheUsersAndCapacityOfLoadedRoomsPerCategory()
    {
        var categories = new List<SearchResultList>
        {
            Category(1, "cafe", NavigatorViewMode.Regular),
            Category(2, "games", NavigatorViewMode.Regular),
            Category(3, "empty", NavigatorViewMode.Regular),
        };
        var loaded = new List<Room> { LoadedRoom(1, 5, 25), LoadedRoom(1, 2, 10), LoadedRoom(2, 0, 50), LoadedRoom(9, 4, 4) };
        var rooms = CatalogSnapshotTestSupport.Proxy<IRoomManager>((method, _) =>
            method == nameof(IRoomManager.GetRooms) ? loaded : throw new InvalidOperationException(method));
        var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = UserId });
        var presentation = new NavigatorPresentationService(Manager([], categories), rooms, new MemoryNavigatorPreferenceStore());

        await new GetCategoriesWithUserCountEvent(presentation).Parse(client, HabbiconTestSupport.Incoming());

        var response = Assert.Single(sent);
        Assert.Equal(ServerPacketHeader.CategoriesWithVisitorCountComposer, response.Header);
        var reader = new FlashIncomingPacket { Buffer = response.Payload };
        var count = reader.ReadInt();
        var rows = Enumerable.Range(0, count).Select(_ => (reader.ReadInt(), reader.ReadInt(), reader.ReadInt())).ToArray();
        Assert.Equal(new[] { (1, 7, 35), (2, 0, 50), (3, 0, 0) }, rows);
        Assert.False(reader.HasDataRemaining());
    }

    private static (MemoryNavigatorPreferenceStore Store, NavigatorPreferenceService Service, GameClient Client, List<(uint Header, byte[] Payload)> Sent) Setup()
    {
        var store = new MemoryNavigatorPreferenceStore();
        var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = UserId });

        return (store, new NavigatorPreferenceService(store), client, sent);
    }

    private static (int Id, string SearchCode, string Filter, string Localization)[] SavedSearchRows(MemoryNavigatorPreferenceStore store) =>
        store.GetSavedSearches(UserId).Select(search => (search.Id, search.SearchCode, search.Filter, "")).ToArray();

    private static (int Id, string SearchCode, string Filter, string Localization)[] ReadSavedSearches(byte[] payload)
    {
        var reader = new FlashIncomingPacket { Buffer = payload };
        var count = reader.ReadInt();
        var rows = Enumerable.Range(0, count).Select(_ => (reader.ReadInt(), reader.ReadString(), reader.ReadString(), reader.ReadString())).ToArray();
        Assert.False(reader.HasDataRemaining());

        return rows;
    }

    private static SearchResultList Category(int id, string identifier, NavigatorViewMode viewMode) =>
        new(id, "hotel_view", identifier, identifier, true, 0, "", viewMode, "category", "NOTHING", id);

    private static Room LoadedRoom(int category, int usersNow, int usersMax)
    {
        var room = (Room)RuntimeHelpers.GetUninitializedObject(typeof(Room));
        room.Data.Category = category;
        room.Data.UsersNow = usersNow;
        room.Data.UsersMax = usersMax;

        return room;
    }

    private static INavigatorManager Manager(IReadOnlyCollection<TopLevelItem> topLevel, IReadOnlyCollection<SearchResultList> flat) =>
        CatalogSnapshotTestSupport.Proxy<INavigatorManager>((method, _) => method switch
        {
            "get_TopLevelItems" => topLevel,
            "get_FlatCategories" => flat,
            _ => throw new NotSupportedException(method),
        });
}
