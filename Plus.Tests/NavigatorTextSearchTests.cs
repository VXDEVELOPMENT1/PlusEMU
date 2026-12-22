using System.Diagnostics.CodeAnalysis;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Navigator;
using Plus.HabboHotel.Rooms;
using Xunit;

namespace Plus.Tests;

public sealed class NavigatorTextSearchTests
{
    [Theory]
    [InlineData("Objecto", NavigatorSearchFilter.Anything, "Objecto")]
    [InlineData("roomname:lab", NavigatorSearchFilter.RoomName, "lab")]
    [InlineData("owner:Objecto", NavigatorSearchFilter.Owner, "Objecto")]
    [InlineData("tag:wired", NavigatorSearchFilter.Tag, "wired")]
    [InlineData("group:GF1 lab", NavigatorSearchFilter.Group, "GF1 lab")]
    public void EachFilterOptionSearchesTheStoreWithItsFilter(string filter, NavigatorSearchFilter expected, string text)
    {
        var (service, searches) = Service(Ids(3));

        var snapshot = service.Search(Client(), "hotel_view", filter);

        Assert.Equal(new NavigatorQuery(expected, text), Assert.Single(searches).Query);
        Assert.Equal("hotel_view", snapshot.Category);
        Assert.Equal(filter, snapshot.Query);
        var block = Assert.Single(snapshot.Results);
        Assert.Equal("query", block.CategoryIdentifier);
        Assert.Equal("", block.PublicName);
        Assert.Equal(0, block.ViewMode);
        Assert.Equal(Ids(3), block.Rooms.Select(room => room.Id));
    }

    [Fact]
    public void AFilterWithoutHitsSendsNoBlocks()
    {
        var (service, _) = Service([]);

        Assert.Empty(service.Search(Client(), "hotel_view", "zzqqxxnothing").Results);
    }

    [Theory]
    [InlineData("owner:")]
    [InlineData("roomname:   ")]
    public void AnEmptyFilterTextDoesNotSearch(string filter)
    {
        var (service, searches) = Service(Ids(3));

        Assert.Empty(service.Search(Client(), "hotel_view", filter).Results);
        Assert.Empty(searches);
    }

    [Theory]
    [InlineData(12, 12, 0)]
    [InlineData(13, 12, 1)]
    public void ASearchShowsTwelveRoomsAndOffersMoreOnlyWhenMoreExist(int found, int shown, int action)
    {
        var (service, searches) = Service(Ids(found));

        var block = Assert.Single(service.Search(Client(), "hotel_view", "lab").Results);

        Assert.Equal(13, Assert.Single(searches).Limit);
        Assert.Equal(Ids(shown), block.Rooms.Select(room => room.Id));
        Assert.Equal(action, block.Action);
    }

    [Fact]
    public void ShowMoreListsUpToOneHundredRoomsWithAGoBackAction()
    {
        var (service, searches) = Service(Ids(101));

        var snapshot = service.Search(Client(), "query", "tag:wired");

        Assert.Equal(new NavigatorQuery(NavigatorSearchFilter.Tag, "wired"), Assert.Single(searches).Query);
        var block = Assert.Single(snapshot.Results);
        Assert.Equal(Ids(100), block.Rooms.Select(room => room.Id));
        Assert.Equal(2, block.Action);
    }

    private static uint[] Ids(int count) => Enumerable.Range(1, count).Select(id => (uint)id).ToArray();

    private static Plus.HabboHotel.GameClients.GameClient Client() => HabbiconTestSupport.Client(new() { Id = 42 }).Item1;

    private static (NavigatorSearchService, List<(NavigatorQuery Query, int Limit)>) Service(uint[] found)
    {
        var searches = new List<(NavigatorQuery, int)>();
        var store = CatalogSnapshotTestSupport.Proxy<INavigatorSearchStore>((method, args) =>
        {
            Assert.Equal(nameof(INavigatorSearchStore.Search), method);
            var limit = (int)args[1]!;
            searches.Add(((NavigatorQuery)args[0]!, limit));

            return found.Take(limit).ToArray();
        });
        var navigator = CatalogSnapshotTestSupport.Proxy<INavigatorManager>((method, args) =>
        {
            if (method != nameof(INavigatorManager.TryGetFeaturedRoom)) {
                throw new InvalidOperationException(method);
            }

            args[1] = null;

            return false;
        });
        var groups = CatalogSnapshotTestSupport.Proxy<IGroupManager>((method, _) => throw new InvalidOperationException(method));
        var rooms = CatalogSnapshotTestSupport.Proxy<IRoomManager>((method, _) => throw new InvalidOperationException(method));

        return (new NavigatorSearchService(navigator, store, rooms, groups, new Rooms(), new MemoryNavigatorPreferenceStore()), searches);
    }

    private sealed class Rooms : IRoomDataLoader
    {
        public List<RoomData> GetRoomsDataByOwnerSortByName(int ownerId) => throw new InvalidOperationException();

        public bool TryGetData(uint roomId, [NotNullWhen(true)] out RoomData? data)
        {
            data = new RoomData { Id = roomId, Name = "Room" };

            return true;
        }
    }
}
