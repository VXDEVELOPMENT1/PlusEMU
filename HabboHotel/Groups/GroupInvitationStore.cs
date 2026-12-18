using Dapper;
using Plus.Database;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Groups;

public sealed record GroupInvitation(int Id, int GroupId, int UserId, int InviterId, uint RoomId, DateTimeOffset CreatedAt);

/// <summary>What an invitation from the inviter to the user must check. Mode: 0 friends, 1 relationship status, 2 nobody.</summary>
public sealed record GroupInvitee(bool Exists, bool Friend, bool HasRelationship, bool Blocked, int Mode, int Memberships);

[Singleton]
public interface IGroupInvitationStore
{
    /// <summary>Stores a new invitation and returns its id, or null when the user has one for the group already.</summary>
    int? Save(int groupId, int userId, int inviterId, uint roomId, DateTimeOffset createdAt);
    GroupInvitation? Find(int invitationId);
    GroupInvitation? Find(int groupId, int userId);
    IReadOnlyList<GroupInvitation> ForGroup(int groupId);
    bool Delete(int invitationId);
    void DeleteAll(int userId);
    int Count(int userId);
    GroupInvitee Invitee(int userId, int inviterId);
    int Mode(int userId);
    bool SaveMode(int userId, int mode);

    /// <summary>Turns a pending invitation into a membership in one transaction; without one nothing changes.</summary>
    GroupJoinOutcome Accept(int userId, int groupId, int membershipLimit);
}

public sealed class GroupInvitationStore(IDatabase database) : IGroupInvitationStore
{
    private const string Columns = "id, group_id AS GroupId, user_id AS UserId, inviter_id AS InviterId, room_id AS RoomId, created_at AS CreatedAt";

    public int? Save(int groupId, int userId, int inviterId, uint roomId, DateTimeOffset createdAt)
    {
        using var connection = database.Connection();

        return connection.ExecuteScalar<int?>(
            "INSERT IGNORE INTO group_invitations (group_id, user_id, inviter_id, room_id, created_at) VALUES (@groupId, @userId, @inviterId, @roomId, @createdAt); " +
            "SELECT IF(ROW_COUNT() = 1, LAST_INSERT_ID(), NULL)",
            new { groupId, userId, inviterId, roomId, createdAt = createdAt.UtcDateTime });
    }

    public GroupInvitation? Find(int invitationId)
    {
        using var connection = database.Connection();

        return connection.QuerySingleOrDefault<InvitationRow>("SELECT " + Columns + " FROM group_invitations WHERE id = @invitationId", new { invitationId })?.ToInvitation();
    }

    public GroupInvitation? Find(int groupId, int userId)
    {
        using var connection = database.Connection();

        return connection.QuerySingleOrDefault<InvitationRow>("SELECT " + Columns + " FROM group_invitations WHERE group_id = @groupId AND user_id = @userId",
            new { groupId, userId })?.ToInvitation();
    }

    public IReadOnlyList<GroupInvitation> ForGroup(int groupId)
    {
        using var connection = database.Connection();

        return connection.Query<InvitationRow>("SELECT " + Columns + " FROM group_invitations WHERE group_id = @groupId ORDER BY id", new { groupId })
            .Select(row => row.ToInvitation()).ToList();
    }

    public bool Delete(int invitationId)
    {
        using var connection = database.Connection();

        return connection.Execute("DELETE FROM group_invitations WHERE id = @invitationId", new { invitationId }) > 0;
    }

    public void DeleteAll(int userId)
    {
        using var connection = database.Connection();
        connection.Execute("DELETE FROM group_invitations WHERE user_id = @userId", new { userId });
    }

    public int Count(int userId)
    {
        using var connection = database.Connection();

        return connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_invitations WHERE user_id = @userId", new { userId });
    }

    public GroupInvitee Invitee(int userId, int inviterId)
    {
        using var connection = database.Connection();

        var row = connection.QuerySingleOrDefault<InviteeRow>("""
            SELECT f.user_one_id IS NOT NULL AS Friend,
                COALESCE(f.relationship, 0) > 0 AS HasRelationship,
                EXISTS(SELECT 1 FROM user_ignores WHERE user_id = u.id AND ignore_id = @inviterId OR user_id = @inviterId AND ignore_id = u.id) AS Blocked,
                COALESCE(s.group_invitation_mode, 0) AS Mode,
                (SELECT COUNT(*) FROM group_memberships WHERE user_id = u.id) AS Memberships
            FROM users u
            LEFT JOIN users_settings s ON s.user_id = u.id
            LEFT JOIN messenger_friendships f ON f.user_one_id = u.id AND f.user_two_id = @inviterId
            WHERE u.id = @userId
            """, new { userId, inviterId });

        return row == null
            ? new GroupInvitee(false, false, false, false, 0, 0)
            : new GroupInvitee(true, row.Friend, row.HasRelationship, row.Blocked, row.Mode, row.Memberships);
    }

    public int Mode(int userId)
    {
        using var connection = database.Connection();

        return connection.ExecuteScalar<int?>("SELECT group_invitation_mode FROM users_settings WHERE user_id = @userId", new { userId }) ?? 0;
    }

    public bool SaveMode(int userId, int mode)
    {
        using var connection = database.Connection();

        return connection.Execute("UPDATE users_settings SET group_invitation_mode = @mode WHERE user_id = @userId", new { userId, mode }) == 1
            || connection.ExecuteScalar<int?>("SELECT group_invitation_mode FROM users_settings WHERE user_id = @userId", new { userId }) == mode;
    }

    // Locks the account and group rows in the same order as a normal join, so both paths count memberships under one lock.
    public GroupJoinOutcome Accept(int userId, int groupId, int membershipLimit)
    {
        using var connection = database.Connection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        if (!GroupParticipationStore.LockAccount(connection, transaction, userId) || GroupParticipationStore.LockGroup(connection, transaction, groupId) is null) {
            return GroupJoinOutcome.Refused;
        }

        var key = new { userId, groupId };

        if (connection.Query<int>("SELECT 1 FROM group_invitations WHERE group_id = @groupId AND user_id = @userId FOR UPDATE", key, transaction).Count() != 1) {
            return GroupJoinOutcome.Refused;
        }

        if (connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_memberships WHERE user_id = @userId AND group_id = @groupId", key, transaction) > 0) {
            connection.Execute("DELETE FROM group_invitations WHERE group_id = @groupId AND user_id = @userId", key, transaction);
            transaction.Commit();

            return GroupJoinOutcome.AlreadyPresent;
        }

        var memberships = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM group_memberships AS m INNER JOIN `groups` AS g ON m.group_id = g.id WHERE m.user_id = @userId", key, transaction);

        if (memberships >= membershipLimit) {
            return GroupJoinOutcome.LimitReached;
        }

        connection.Execute("INSERT INTO group_memberships (user_id, group_id, `rank`, joined_at) VALUES (@userId, @groupId, 0, UTC_TIMESTAMP(6))", key, transaction);
        connection.Execute("DELETE FROM group_requests WHERE user_id = @userId AND group_id = @groupId", key, transaction);
        connection.Execute("DELETE FROM group_invitations WHERE group_id = @groupId AND user_id = @userId", key, transaction);
        transaction.Commit();

        return GroupJoinOutcome.Inserted;
    }

    private sealed class InvitationRow
    {
        public int Id { get; set; }
        public int GroupId { get; set; }
        public int UserId { get; set; }
        public int InviterId { get; set; }
        public uint RoomId { get; set; }
        public DateTimeOffset CreatedAt { get; set; }

        public GroupInvitation ToInvitation() => new(Id, GroupId, UserId, InviterId, RoomId, CreatedAt);
    }

    private sealed class InviteeRow
    {
        public bool Friend { get; set; }
        public bool HasRelationship { get; set; }
        public bool Blocked { get; set; }
        public int Mode { get; set; }
        public int Memberships { get; set; }
    }
}
