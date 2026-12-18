namespace Plus.HabboHotel.Groups;

public readonly record struct FavouriteGroupSnapshot(int VirtualId, int GroupId, int Status, string Name)
{
    public static FavouriteGroupSnapshot Capture(Group group, int virtualId, int userId) => new(virtualId, group.Id, group.RoomRole(userId), group.Name);

    public static FavouriteGroupSnapshot Cleared(int virtualId) => new(virtualId, -1, -1, string.Empty);
}

public readonly record struct GroupFurniSettingsSnapshot(uint ItemId, int GroupId, string Name, uint RoomId, bool IsMember, bool ForumEnabled)
{
    public static GroupFurniSettingsSnapshot Capture(Group group, uint itemId, int viewerId) =>
        new(itemId, group.Id, group.Name, group.RoomId, group.IsMember(viewerId), group.ForumEnabled);
}
