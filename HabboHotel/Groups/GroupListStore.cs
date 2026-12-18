using System.Collections.Immutable;
using System.Globalization;
using Dapper;
using Plus.Database;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Groups;

public sealed record GroupListRequest(int RequestId, int ListType, int ChunkIndex, int PageSize, string Query)
{
    public const int All = 0;
    public const int Own = 1;
    public const int Admin = 2;
    public const int Invitations = 3;
    public const int Trending = 4;
    public const int New = 5;
}

public sealed record GroupListEntry(GroupSummary Group, int InvitationId = 0, int InviterId = 0, string InviterName = "", int TrendingScore = 0, string CreatedOn = "");

public sealed record GroupListPage(int Total, ImmutableArray<GroupListEntry> Entries)
{
    public static GroupListPage Empty { get; } = new(0, []);
}

[Singleton]
public interface IGroupListStore
{
    /// <summary>One page of a groups overview list. The name search is "contains" and not case-sensitive.</summary>
    GroupListPage List(int viewerId, int listType, string query, int offset, int limit, DateTimeOffset now);
}

public sealed class GroupListStore(IDatabase database) : IGroupListStore
{
    /// <summary>Trending and New list at most this many groups.</summary>
    private const int DiscoverLimit = 200;

    private const string Columns = "g.id AS Id, g.name AS Name, g.`desc` AS Description, g.badge AS Badge, g.room_id AS RoomId, " +
        "(SELECT COUNT(*) FROM group_memberships c WHERE c.group_id = g.id) AS MemberCount, " +
        "CASE WHEN g.owner_id = @viewerId THEN 3 WHEN vm.`rank` <> 0 THEN 2 WHEN vm.id IS NOT NULL THEN 1 ELSE 0 END AS Role";

    private const string From = " FROM `groups` g LEFT JOIN group_memberships vm ON vm.group_id = g.id AND vm.user_id = @viewerId";

    public GroupListPage List(int viewerId, int listType, string query, int offset, int limit, DateTimeOffset now)
    {
        var (extra, join, where, order) = listType switch
        {
            GroupListRequest.All => ("", "", "vm.id IS NOT NULL", "vm.id"),
            GroupListRequest.Own => ("", "", "g.owner_id = @viewerId", "g.id"),
            GroupListRequest.Admin => ("", "", "vm.`rank` <> 0 AND g.owner_id <> @viewerId", "vm.id"),
            GroupListRequest.Invitations => (", i.id AS InvitationId, i.inviter_id AS InviterId, COALESCE(iu.username, '') AS InviterName",
                " INNER JOIN group_invitations i ON i.group_id = g.id AND i.user_id = @viewerId LEFT JOIN users iu ON iu.id = i.inviter_id", "TRUE", "i.id DESC"),
            GroupListRequest.Trending => (", (SELECT COUNT(*) FROM group_memberships t WHERE t.group_id = g.id AND t.joined_at >= @since) AS TrendingScore",
                "", "TRUE", "TrendingScore DESC, g.id"),
            _ => (", g.created AS CreatedAt", "", "TRUE", "g.id DESC")
        };
        var discover = listType is GroupListRequest.Trending or GroupListRequest.New;

        if (discover) {
            limit = Math.Min(limit, DiscoverLimit - offset);
        }

        where += query.Length == 0 ? "" : " AND g.name LIKE @pattern";
        var args = new
        {
            viewerId,
            offset,
            limit = Math.Max(limit, 0),
            since = now.AddDays(-7).UtcDateTime,
            pattern = "%" + EscapeLike(query) + "%"
        };
        using var connection = database.Connection();
        var total = connection.ExecuteScalar<int>("SELECT COUNT(*)" + From + join + " WHERE " + where, args);
        var rows = limit <= 0
            ? []
            : connection.Query<Row>("SELECT " + Columns + extra + From + join + " WHERE " + where + " ORDER BY " + order + " LIMIT @limit OFFSET @offset", args);

        return new(discover ? Math.Min(total, DiscoverLimit) : total, rows.Select(row => new GroupListEntry(
            new(row.Id, row.Name, row.Description, row.Badge, row.MemberCount, row.Role, row.RoomId),
            row.InvitationId, row.InviterId, row.InviterName, row.TrendingScore,
            row.CreatedAt?.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) ?? "")).ToImmutableArray());
    }

    /// <summary>Makes <c>%</c>, <c>_</c> and <c>\</c> match themselves in a LIKE pattern.</summary>
    internal static string EscapeLike(string text) => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private sealed class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Badge { get; set; } = "";
        public uint RoomId { get; set; }
        public int MemberCount { get; set; }
        public int Role { get; set; }
        public int InvitationId { get; set; }
        public int InviterId { get; set; }
        public string InviterName { get; set; } = "";
        public int TrendingScore { get; set; }
        public DateTimeOffset? CreatedAt { get; set; }
    }
}
