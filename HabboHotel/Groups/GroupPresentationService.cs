using System.Globalization;
using System.Collections.Immutable;
using Plus.Communication.Packets.Outgoing.Groups;
using Plus.Communication.Packets.Outgoing.Catalog;
using Plus.Core.Settings;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.GameClients;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Groups;

public sealed record GroupMembersRequest(int GroupId, int Page, string Search, int RequestType);

public sealed record GroupMemberPresentation(int Role, int Id, string Username, string Look, string MemberSince = "", int InvitationId = 0)
{
    public static string Since(DateTimeOffset? date) => date?.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) ?? "";
}

public sealed record GroupMembersPresentation(
    int GroupId,
    string GroupName,
    uint RoomId,
    string Badge,
    int Total,
    ImmutableArray<GroupMemberPresentation> Members,
    bool CanManage,
    int Page,
    int RequestType,
    string Search)
{
    public const int PageSize = 14;
    public const int Invited = 5;
}

public sealed record BadgePartPresentation(int EditorId, int CodeId, string AssetOne, string AssetTwo);

public sealed record BadgeColourPresentation(int Id, string Colour);

public sealed record BadgeEditorPresentation(
    ImmutableArray<BadgePartPresentation> Bases,
    ImmutableArray<BadgePartPresentation> Symbols,
    ImmutableArray<BadgeColourPresentation> BaseColours,
    ImmutableArray<BadgeColourPresentation> SymbolColours,
    ImmutableArray<BadgeColourPresentation> BackgroundColours);

public sealed record GroupCreationRoom(uint Id, string Name);

public sealed record GroupCreationPresentation(int Price, ImmutableArray<GroupCreationRoom> Rooms, ImmutableArray<GroupBadgePiece> BadgePieces);

[Singleton]
public interface IGroupPresentationService
{
    void ShowMembers(GameClient session, GroupMembersRequest request);
    void ShowGroupList(GameClient session, GroupListRequest request);
    void ShowBadgeEditor(GameClient session);
    void ShowCreationWindow(GameClient session);
    void ShowInfo(GameClient session, int groupId, bool newWindow);
    void ShowFurnitureSettings(GameClient session, uint itemId, int groupId);
    void ShowCatalogFurnitureConfiguration(GameClient session);
}

public sealed class GroupPresentationService(IGroupManager groups, IGroupMemberStore members, IGroupListStore lists, IRoomDataLoader rooms, ISettingsManager settings,
    IGroupInfoSnapshotService groupInfo, TimeProvider time) : IGroupPresentationService
{
    private const int MaxQueryLength = 30;

    public void ShowCatalogFurnitureConfiguration(GameClient session)
    {
        var configurations = groups.GetGroupsForUser(session.GetHabbo().Id).Select(group =>
        {
            lock (group) {
                return new GroupFurniConfig(group.Id, group.Name, group.Badge,
                    groups.GetColourCode(group.Colour1, true), groups.GetColourCode(group.Colour2, false),
                    group.CreatorId, group.ForumEnabled);
            }
        }).ToImmutableArray();
        session.Send(new GroupFurniConfigComposer(configurations));
    }

    public void ShowInfo(GameClient session, int groupId, bool newWindow)
    {
        if (groups.TryGetGroup(groupId, out var group)) {
            session.Send(new GroupInfoComposer(groupInfo.Capture(group, session.GetHabbo().Id), newWindow));
        }
    }

    public void ShowFurnitureSettings(GameClient session, uint itemId, int groupId)
    {
        var habbo = session.GetHabbo();
        var room = habbo.CurrentRoom;

        if (!habbo.InRoom || room == null) {
            return;
        }

        var item = room.GetRoomItemHandler().GetItem(itemId);

        // AIR asks for this from FurnitureGuildCustomizedLogic, so group items and gates; the forum terminal overrides
        // openContextMenu and never does. The item's own group decides, not the id the client sent.
        if (item == null || item.IsTemporary || item.Definition.InteractionType is not (InteractionType.GuildItem or InteractionType.GuildGate) ||
            item.GroupId != groupId ||
            !groups.TryGetGroup(groupId, out var group)) {
            return;
        }

        session.Send(new GroupFurniSettingsComposer(GroupFurniSettingsSnapshot.Capture(group, itemId, habbo.Id)));
    }

    public void ShowMembers(GameClient session, GroupMembersRequest request)
    {
        if (!groups.TryGetGroup(request.GroupId, out var group)) {
            return;
        }

        var actorId = session.GetHabbo().Id;
        var canManage = group.CreatorId == actorId || group.IsAdmin(actorId);
        var requestType = !canManage && request.RequestType >= 2 ? 0 : request.RequestType;
        var filter = Query(request.Search).ToLowerInvariant();
        var (total, rows) = members.Page(group.Id, group.CreatorId, requestType, filter, Math.Max(0L, (long)request.Page * GroupMembersPresentation.PageSize), GroupMembersPresentation.PageSize);
        var page = rows.Select(row => new GroupMemberPresentation(row.Rank, row.UserId, row.Username, row.Look,
            GroupMemberPresentation.Since(row.Since), row.InvitationId)).ToImmutableArray();
        session.Send(new GroupMembersComposer(new GroupMembersPresentation(group.Id, group.Name, group.RoomId, group.Badge, total, page, canManage,
            request.Page, requestType, filter)));
    }

    public void ShowGroupList(GameClient session, GroupListRequest request)
    {
        var query = Query(request.Query);
        var offset = (long)request.ChunkIndex * request.PageSize;

        if (request.ListType is < GroupListRequest.All or > GroupListRequest.New || request.PageSize is < 1 or > 100 || offset is < 0 or > int.MaxValue) {
            session.Send(new GroupListResultComposer(request, (int)GroupInvitationResult.Invalid, query, GroupListPage.Empty));

            return;
        }

        var page = lists.List(session.GetHabbo().Id, request.ListType, query, (int)offset, request.PageSize, time.GetUtcNow());
        session.Send(new GroupListResultComposer(request, 0, query, page));
    }

    public void ShowBadgeEditor(GameClient session)
    {
        var presentation = new BadgeEditorPresentation(
            groups.BadgeBases.Select(CapturePart).ToImmutableArray(),
            groups.BadgeSymbols.Select(CapturePart).ToImmutableArray(),
            groups.BadgeBaseColours.Select(CaptureColour).ToImmutableArray(),
            groups.BadgeSymbolColours.Select(CaptureColour).ToImmutableArray(),
            groups.BadgeBackColours.Select(CaptureColour).ToImmutableArray());
        session.Send(new BadgeEditorPartsComposer(presentation));
    }

    public void ShowCreationWindow(GameClient session)
    {
        var availableRooms = rooms.GetRoomsDataByOwnerSortByName(session.GetHabbo().Id)
            .Where(room => room.Group == null)
            .Select(room => new GroupCreationRoom(room.Id, room.Name))
            .ToImmutableArray();
        var price = Convert.ToInt32(settings.TryGetValue("catalog.group.purchase.cost"));
        GroupManagementSnapshotService.TryParseBadge(BadgePartUtility.DefaultBadge, out var defaultBadge);
        session.Send(new GroupCreationWindowComposer(new GroupCreationPresentation(price, availableRooms,
            groups.BadgePartIds.ToEditorIds(defaultBadge))));
    }

    private static string Query(string text)
    {
        text = text.Trim();

        return text.Length > MaxQueryLength ? text[..MaxQueryLength] : text;
    }

    private static BadgePartPresentation CapturePart(GroupBadgeParts part) =>
        new(part.EditorId, part.Id, part.AssetOne, part.AssetTwo);

    private static BadgeColourPresentation CaptureColour(GroupColours colour) =>
        new(colour.Id, colour.Colour);
}
