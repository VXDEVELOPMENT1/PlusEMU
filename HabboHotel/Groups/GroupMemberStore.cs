using System.Collections.Immutable;
using Dapper;
using Plus.Database;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Groups;

/// <summary>A row of the members window. Rank: 0 owner, 1 admin, 2 member, 3 requested, 5 invited.</summary>
public sealed record GroupMemberRow(int Rank, int UserId, string Username, string Look, DateTimeOffset? Since, int InvitationId);

[Singleton]
public interface IGroupMemberStore
{
    /// <summary>
    /// One page of a members search: 0 members, 1 admins and the owner, 2 requests, 4 invited users. Owner first, then admins,
    /// then members, each by join date. The name filter is "starts with" and not case-sensitive.
    /// </summary>
    (int Total, ImmutableArray<GroupMemberRow> Rows) Page(int groupId, int ownerId, int searchType, string filter, long offset, int limit);
}

public sealed class GroupMemberStore(IDatabase database) : IGroupMemberStore
{
    public (int Total, ImmutableArray<GroupMemberRow> Rows) Page(int groupId, int ownerId, int searchType, string filter, long offset, int limit)
    {
        var (columns, from, order) = searchType switch
        {
            0 or 1 => ("CASE WHEN m.user_id = @ownerId THEN 0 WHEN m.`rank` <> 0 THEN 1 ELSE 2 END AS `Rank`, m.joined_at AS Since, 0 AS InvitationId",
                " FROM group_memberships m INNER JOIN users u ON u.id = m.user_id WHERE m.group_id = @groupId" +
                (searchType == 1 ? " AND (m.`rank` <> 0 OR m.user_id = @ownerId)" : ""), "`Rank`, m.joined_at, m.id"),
            2 => ("3 AS `Rank`, NULL AS Since, 0 AS InvitationId", " FROM group_requests r INNER JOIN users u ON u.id = r.user_id WHERE r.group_id = @groupId", "r.user_id"),
            4 => ("5 AS `Rank`, i.created_at AS Since, i.id AS InvitationId", " FROM group_invitations i INNER JOIN users u ON u.id = i.user_id WHERE i.group_id = @groupId", "i.id"),
            _ => ("", "", "")
        };

        if (from.Length == 0) {
            return (0, []);
        }

        from += filter.Length == 0 ? "" : " AND u.username LIKE @pattern";
        var args = new
        {
            groupId,
            ownerId,
            offset,
            limit,
            pattern = GroupListStore.EscapeLike(filter) + "%"
        };
        using var connection = database.Connection();
        var total = connection.ExecuteScalar<int>("SELECT COUNT(*)" + from, args);
        var rows = connection.Query<Row>("SELECT u.id AS UserId, u.username AS Username, u.look AS Look, " + columns + from +
            " ORDER BY " + order + " LIMIT @limit OFFSET @offset", args);

        return (total, rows.Select(row => new GroupMemberRow(row.Rank, row.UserId, row.Username, row.Look, row.Since, row.InvitationId)).ToImmutableArray());
    }

    private sealed class Row
    {
        public int Rank { get; set; }
        public int UserId { get; set; }
        public string Username { get; set; } = "";
        public string Look { get; set; } = "";
        public DateTimeOffset? Since { get; set; }
        public int InvitationId { get; set; }
    }
}
