using System.Collections.Immutable;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Rooms;

namespace Plus.HabboHotel.Navigator;

public sealed record NavigatorResultBlock(string CategoryIdentifier, string PublicName, int Action, int ViewMode, ImmutableArray<RoomWireData> Rooms);
public sealed record NavigatorSearchSnapshot(string Category, string Query, ImmutableArray<NavigatorResultBlock> Results);

public interface INavigatorSearchService
{
    NavigatorSearchSnapshot Search(GameClient session, string category, string query);
}

public sealed class NavigatorSearchService(INavigatorManager navigator, INavigatorSearchStore store, IRoomManager rooms, IGroupManager groups,
    IRoomDataLoader roomData, INavigatorPreferenceStore preferences) : INavigatorSearchService
{
    private const string QueryBlock = "query";
    private const int QueryLimit = 12;
    private const int ExpandedLimit = 100;

    public NavigatorSearchSnapshot Search(GameClient session, string category, string query)
    {
        if (!string.IsNullOrEmpty(query)) {
            return new(category, query, ApplyViewModes(session, SearchText(category == QueryBlock, NavigatorQuery.Parse(query))));
        }

        IReadOnlyCollection<SearchResultList> categories = navigator.GetCategoriessForSearch(category);
        var goBack = 1;
        var limit = QueryLimit;

        if (categories.Count == 0) {
            categories = navigator.GetResultByIdentifier(category);

            if (categories.Count > 0) {
                goBack = 2;
                limit = ExpandedLimit;
            }
        }

        return new(category, query, ApplyViewModes(session, categories.Select(item => PrepareBlock(session, item, goBack, limit)).ToImmutableArray()));
    }

    private ImmutableArray<NavigatorResultBlock> ApplyViewModes(GameClient session, ImmutableArray<NavigatorResultBlock> blocks)
    {
        var viewModes = preferences.GetViewModes(session.GetHabbo().Id);

        return blocks.Select(block => viewModes.TryGetValue(block.CategoryIdentifier, out var mode) ? block with { ViewMode = mode } : block).ToImmutableArray();
    }

    private ImmutableArray<NavigatorResultBlock> SearchText(bool expanded, NavigatorQuery query)
    {
        // Room names and tags are at most 100 characters (`rooms.caption`, `rooms.tags`).
        if (query.Text.Length is 0 or > 100) {
            return [];
        }

        var limit = expanded ? ExpandedLimit : QueryLimit;
        var found = Resolve(store.Search(query, limit + 1)).DistinctBy(room => room.Id).ToList();

        if (found.Count == 0) {
            return [];
        }

        var action = expanded ? 2 : found.Count > limit ? 1 : 0;

        return [new(QueryBlock, "", action, 0, found.Take(limit).Select(room => RoomAppender.Capture(room, navigator)).ToImmutableArray())];
    }

    private NavigatorResultBlock PrepareBlock(GameClient session, SearchResultList result, int goBack, int limit)
    {
        IEnumerable<RoomData> selected = result.CategoryType switch
        {
            NavigatorCategoryType.Featured => Resolve(navigator.FeaturedRooms.Select(room => (uint)room.RoomId)),
            NavigatorCategoryType.Popular => rooms.GetPopularRooms(-1, limit).Select(room => room.Data),
            NavigatorCategoryType.Recommended => rooms.GetRecommendedRooms(limit).Select(room => room.Data),
            NavigatorCategoryType.Category => rooms.GetRoomsByCategory(result.Id, limit).Select(room => room.Data),
            NavigatorCategoryType.MyRooms => roomData.GetRoomsDataByOwnerSortByName(session.GetHabbo().Id).OrderByDescending(room => room.UsersNow),
            NavigatorCategoryType.MyFavourites => Resolve(session.GetHabbo().FavoriteRooms.ToArray().OfType<uint>()),
            NavigatorCategoryType.MyGroups => Resolve(groups.GetGroupsForUser(session.GetHabbo().Id).Select(group => group.RoomId)).Take(limit),
            NavigatorCategoryType.MyFriendsRooms => rooms.GetRoomsByIds((session.GetHabbo().Messenger?.Friends.Values ?? [])
                .Where(friend => friend.Id != session.GetHabbo().Id).Select(friend => friend.CurrentRoom?.Id).OfType<uint>().Distinct().ToList()).Select(room => room.Data),
            NavigatorCategoryType.MyRights => Resolve(store.FindWithRights(session.GetHabbo().Id, limit)),
            NavigatorCategoryType.TopPromotions => rooms.GetOnGoingRoomPromotions(16, limit).Select(room => room.Data),
            NavigatorCategoryType.PromotionCategory => rooms.GetPromotedRooms(result.OrderId, limit).Select(room => room.Data),
            _ => []
        };
        var snapshots = selected.DistinctBy(room => room.Id).Select(room => RoomAppender.Capture(room, navigator)).ToImmutableArray();
        var action = NavigatorSearchAllowanceUtility.GetIntegerValue(result.SearchAllowance);

        return new(result.CategoryIdentifier, result.PublicName, action != 0 ? goBack : action,
            result.ViewMode == NavigatorViewMode.Thumbnail ? 1 : 0, snapshots);
    }

    private IEnumerable<RoomData> Resolve(IEnumerable<uint> ids)
    {
        foreach (var id in ids) {
            if (roomData.TryGetData(id, out var room)) {
                yield return room;
            }
        }
    }
}
