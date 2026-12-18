namespace Plus.HabboHotel.Groups;

/// <summary>A group as the groups overview and the invitations show it. Role: 0 none, 1 member, 2 admin, 3 owner.</summary>
public sealed record GroupSummary(int Id, string Name, string Description, string Badge, int MemberCount, int Role, uint RoomId)
{
    public static GroupSummary Capture(Group group, int viewerId) => new(group.Id, group.Name, group.Description, group.Badge,
        group.MemberCount, group.CreatorId == viewerId ? 3 : group.IsAdmin(viewerId) ? 2 : group.IsMember(viewerId) ? 1 : 0, group.RoomId);
}
