using Dapper;
using MySqlConnector;
using Plus.HabboHotel.Groups;
using Xunit;

namespace Plus.Tests;

/// <summary>Migration 197 and the invitation, overview list and members stores on a real MariaDB schema built from the fresh install.</summary>
public class GroupInvitationDatabaseTests
{
    private const string Migration = "Database/Migrations/197_HabboGroupRedesign.sql";
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    [GroupParticipationDatabaseFact]
    public async Task MigrationGivesOldInvitationsAnIdAndARerunChangesNothing()
    {
        await WithSchema(async (connection, _) =>
        {
            connection.Execute("DROP TABLE group_invitations");
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo("Database/Migrations/171_GroupInvitations.sql")));
            connection.Execute("INSERT INTO group_invitations (group_id, user_id, inviter_id, room_id, created_at) VALUES (1, 7, 1, 5, UTC_TIMESTAMP(6))");
            connection.Execute("UPDATE group_memberships SET joined_at = NULL");
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));

            Assert.Equal((1, 1, 7), connection.QuerySingle<(int, int, int)>("SELECT id, group_id, user_id FROM group_invitations"));
            Assert.Equal(new[] { "id" }, Key(connection, "group_invitations", "PRIMARY"));
            Assert.Equal(new[] { "group_id", "user_id" }, Key(connection, "group_invitations", "group_user"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_memberships WHERE joined_at IS NULL"));
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task SaveGivesEachPendingInvitationAnIdAndRefusesASecondOne()
    {
        await WithSchema(async (connection, store) =>
        {
            var id = store.Save(1, 7, 1, 5, Now);

            Assert.NotNull(id);
            Assert.Null(store.Save(1, 7, 8, 6, Now.AddMinutes(1)));
            Assert.Equal(new GroupInvitation(id.Value, 1, 7, 1, 5, Now), store.Find(id.Value));
            Assert.Equal(id, store.Find(1, 7)?.Id);
            Assert.Equal(1, store.Count(7));

            Assert.True(store.Delete(id.Value));
            Assert.False(store.Delete(id.Value));
            Assert.Null(store.Find(1, 7));

            store.Save(1, 7, 1, 5, Now);
            store.Save(2, 7, 1, 5, Now);
            store.Save(2, 8, 1, 5, Now);
            Assert.Equal(new[] { (2, 7), (2, 8) }, store.ForGroup(2).Select(invitation => (invitation.GroupId, invitation.UserId)));
            store.DeleteAll(7);
            Assert.Equal((0, 1), (store.Count(7), store.Count(8)));
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task InviteeReadsFriendshipBlocksSettingAndMemberships()
    {
        await WithSchema(async (connection, store) =>
        {
            Assert.Equal(new GroupInvitee(true, false, false, false, 0, 1), store.Invitee(7, 1));
            Assert.Equal(new GroupInvitee(false, false, false, false, 0, 0), store.Invitee(99, 1));

            connection.Execute("INSERT INTO messenger_friendships (user_one_id, user_two_id, relationship) VALUES (7, 1, 2)");
            connection.Execute("INSERT INTO user_ignores (user_id, ignore_id) VALUES (1, 7)");
            Assert.True(store.SaveMode(7, 1));
            Assert.True(store.SaveMode(7, 1));

            Assert.Equal(new GroupInvitee(true, true, true, true, 1, 1), store.Invitee(7, 1));
            Assert.Equal(1, store.Mode(7));
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task AcceptTurnsTheInvitationIntoAMembershipAndSettlesARequest()
    {
        await WithSchema(async (connection, store) =>
        {
            connection.Execute("INSERT INTO group_requests (group_id, user_id) VALUES (2, 7)");
            store.Save(2, 7, 1, 5, Now);

            Assert.Equal(GroupJoinOutcome.Inserted, store.Accept(7, 2, 1500));

            Assert.Equal(1, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_memberships WHERE group_id = 2 AND user_id = 7 AND `rank` = 0 AND joined_at IS NOT NULL"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_requests"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_invitations"));
            Assert.Equal(GroupJoinOutcome.Refused, store.Accept(7, 2, 1500));
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task AcceptAtTheLimitOrAsMemberWritesNoMembership()
    {
        await WithSchema(async (connection, store) =>
        {
            Assert.Equal(GroupJoinOutcome.Refused, store.Accept(7, 2, 1500));

            store.Save(2, 7, 1, 5, Now);
            Assert.Equal(GroupJoinOutcome.LimitReached, store.Accept(7, 2, 1));
            Assert.NotNull(store.Find(2, 7));

            store.Save(1, 7, 1, 5, Now);
            Assert.Equal(GroupJoinOutcome.AlreadyPresent, store.Accept(7, 1, 1500));
            Assert.Null(store.Find(1, 7));
            Assert.Equal(1, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_memberships WHERE user_id = 7"));
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task DeletingTheGroupOrTheUserDeletesTheirInvitations()
    {
        await WithSchema(async (connection, store) =>
        {
            store.Save(2, 7, 1, 5, Now);
            store.Save(3, 8, 1, 5, Now);

            connection.Execute("DELETE FROM `groups` WHERE id = 2");
            connection.Execute("DELETE FROM user_statistics WHERE id = 8");
            connection.Execute("DELETE FROM users_settings WHERE user_id = 8");
            connection.Execute("DELETE FROM users WHERE id = 8");

            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_invitations"));
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task OverviewListsShowTheViewersGroupsRolesAndInvitations()
    {
        await WithSchema(async (connection, store) =>
        {
            var lists = new GroupListStore(Database(connection));
            connection.Execute("INSERT INTO group_memberships (user_id, group_id, `rank`, joined_at) VALUES (7, 3, 1, UTC_TIMESTAMP(6))");
            var invitation = store.Save(2, 7, 1, 5, Now)!.Value;

            Assert.Equal(new[] { (1, 1), (3, 2) }, Groups(lists.List(7, GroupListRequest.All, "", 0, 100, Now)));
            Assert.Equal(new[] { (3, 2) }, Groups(lists.List(7, GroupListRequest.Admin, "", 0, 100, Now)));
            Assert.Equal(new[] { (1, 3), (2, 3), (3, 3) }, Groups(lists.List(1, GroupListRequest.Own, "", 0, 100, Now)));
            Assert.Empty(lists.List(1, GroupListRequest.Admin, "", 0, 100, Now).Entries);

            var invites = lists.List(7, GroupListRequest.Invitations, "", 0, 100, Now);
            var entry = Assert.Single(invites.Entries);
            Assert.Equal((2, invitation, 1, "owner"), (entry.Group.Id, entry.InvitationId, entry.InviterId, entry.InviterName));
            Assert.Equal((1, 0, 42u), (entry.Group.MemberCount, entry.Group.Role, entry.Group.RoomId));
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task OverviewSearchContainsTheTextWithoutCaseAndPages()
    {
        await WithSchema(async (connection, _) =>
        {
            var lists = new GroupListStore(Database(connection));

            Assert.Equal(new[] { 2, 3 }, Ids(lists.List(1, GroupListRequest.Own, "HRE", 0, 100, Now)).Concat(Ids(lists.List(1, GroupListRequest.Own, "tw", 0, 100, Now))).Order());
            Assert.Empty(lists.List(1, GroupListRequest.Own, "%", 0, 100, Now).Entries);

            var page = lists.List(1, GroupListRequest.Own, "", 1, 1, Now);
            Assert.Equal(3, page.Total);
            Assert.Equal(new[] { 2 }, Ids(page));
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task TrendingCountsRecentJoinsAndNewShowsTheNewestGroupsFirst()
    {
        await WithSchema(async (connection, _) =>
        {
            var lists = new GroupListStore(Database(connection));
            connection.Execute("UPDATE group_memberships SET joined_at = @old", new { old = Now.AddDays(-30).UtcDateTime });
            connection.Execute("INSERT INTO group_memberships (user_id, group_id, joined_at) VALUES (7, 2, @recent), (8, 2, @recent), (8, 3, @recent)",
                new { recent = Now.AddDays(-1).UtcDateTime });

            var trending = lists.List(7, GroupListRequest.Trending, "", 0, 100, Now);
            Assert.Equal(new[] { (2, 2), (3, 1), (1, 0) }, trending.Entries.Select(entry => (entry.Group.Id, entry.TrendingScore)));

            var newest = lists.List(7, GroupListRequest.New, "", 0, 100, Now);
            Assert.Equal(new[] { 3, 2, 1 }, Ids(newest));
            Assert.Equal("Nov 19, 2026", newest.Entries[0].CreatedOn);
            Assert.Equal(GroupListPage.Empty.Entries, lists.List(7, GroupListRequest.New, "", 200, 100, Now).Entries);
            await Task.CompletedTask;
        });
    }

    [GroupParticipationDatabaseFact]
    public async Task MembersPageListsOwnerAdminsAndMembersByJoinDateWithRequestsAndInvitations()
    {
        await WithSchema(async (connection, store) =>
        {
            var members = new GroupMemberStore(Database(connection));
            connection.Execute("INSERT INTO group_memberships (user_id, group_id, `rank`, joined_at) VALUES (8, 1, 0, @early)", new { early = Now.AddDays(-3).UtcDateTime });
            connection.Execute("UPDATE group_memberships SET `rank` = 1, joined_at = @late WHERE user_id = 7", new { late = Now.AddDays(-2).UtcDateTime });
            connection.Execute("INSERT INTO group_requests (group_id, user_id) VALUES (2, 8)");
            var invitation = store.Save(2, 7, 1, 5, Now)!.Value;

            var all = members.Page(1, 1, 0, "", 0, 14);
            Assert.Equal(3, all.Total);
            Assert.Equal(new[] { (0, "owner"), (1, "member"), (2, "other") }, all.Rows.Select(row => (row.Rank, row.Username)));
            Assert.Equal(Now.AddDays(-2), all.Rows[1].Since);
            Assert.Equal(new[] { 1, 7 }, members.Page(1, 1, 1, "", 0, 14).Rows.Select(row => row.UserId));
            Assert.Equal(new[] { 8 }, members.Page(1, 1, 0, "OTH", 0, 14).Rows.Select(row => row.UserId));
            Assert.Empty(members.Page(1, 1, 0, "ther", 0, 14).Rows);
            Assert.Equal(new[] { 7 }, members.Page(1, 1, 0, "", 1, 1).Rows.Select(row => row.UserId));

            Assert.Equal((3, 8), members.Page(2, 1, 2, "", 0, 14).Rows.Select(row => (row.Rank, row.UserId)).Single());
            var invited = members.Page(2, 1, 4, "", 0, 14).Rows.Single();
            Assert.Equal((5, 7, invitation, Now), (invited.Rank, invited.UserId, invited.InvitationId, invited.Since));
            await Task.CompletedTask;
        });
    }

    private static int[] Ids(GroupListPage page) => page.Entries.Select(entry => entry.Group.Id).ToArray();

    private static (int Id, int Role)[] Groups(GroupListPage page) => page.Entries.Select(entry => (entry.Group.Id, entry.Group.Role)).ToArray();

    private static string[] Key(MySqlConnection connection, string table, string key) => connection.Query<string>(
        "SELECT COLUMN_NAME FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @table AND INDEX_NAME = @key ORDER BY SEQ_IN_INDEX",
        new { table, key }).ToArray();

    private static HabbiconDatabaseTests.TestDatabase Database(MySqlConnection connection) => new(connection.ConnectionString);

    // Users 1 owner, 7 member and 8 other. Groups 1, 2 and 3 of user 1, created a day apart, each with the owner as its admin. User 7 is a member of group 1.
    private static async Task WithSchema(Func<MySqlConnection, GroupInvitationStore, Task> body)
    {
        var server = Environment.GetEnvironmentVariable("PLUS_GROUP_PARTICIPATION_TEST_CONNECTION_STRING")!;
        var schema = "task_group_invitation_tests_" + Guid.NewGuid().ToString("N")[..12];
        var options = new MySqlConnectionStringBuilder(server) { Database = schema, AllowZeroDateTime = true, ConvertZeroDateTime = true };

        using (var admin = new MySqlConnection(server)) {
            admin.Open();
            admin.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }

        try {
            using var connection = new MySqlConnection(options.ConnectionString);
            connection.Open();
            var fresh = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));
            connection.Execute("SET FOREIGN_KEY_CHECKS = 0");

            foreach (var table in new[] { "users", "users_settings", "user_statistics", "user_ignores", "messenger_friendships", "groups", "group_memberships",
                         "group_requests", "group_invitations", "group_forums", "group_forum_threads", "group_forum_messages", "group_forum_readers" }) {
                connection.Execute(ExtractTable(fresh, table));
            }

            connection.Execute("SET FOREIGN_KEY_CHECKS = 1");
            connection.Execute("INSERT INTO users (id, username, auth_ticket) VALUES (1, 'owner', ''), (7, 'member', ''), (8, 'other', '')");
            connection.Execute("INSERT INTO user_statistics (id) VALUES (1), (7), (8)");
            connection.Execute("INSERT INTO users_settings (user_id) VALUES (1), (7), (8)");
            connection.Execute("INSERT INTO `groups` (id, name, `desc`, badge, owner_id, room_id, created) VALUES " +
                "(1, 'One', '', 'b', 1, 42, @first), (2, 'Two', '', 'b', 1, 42, @second), (3, 'Three', '', 'b', 1, 42, @third)",
                new { first = Now.AddDays(-3).UtcDateTime, second = Now.AddDays(-2).UtcDateTime, third = Now.AddDays(-1).UtcDateTime });
            connection.Execute("INSERT INTO group_memberships (user_id, group_id, `rank`, joined_at) VALUES (1, 1, 1, @at), (1, 2, 1, @at), (1, 3, 1, @at), (7, 1, 0, @at)",
                new { at = Now.AddDays(-4).UtcDateTime });
            await body(connection, new GroupInvitationStore(new HabbiconDatabaseTests.TestDatabase(options.ConnectionString)));
        }
        finally {
            using var admin = new MySqlConnection(server);
            admin.Open();
            admin.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }

    private static string ExtractTable(string dump, string table)
    {
        var start = dump.IndexOf($"CREATE TABLE `{table}` (", StringComparison.Ordinal);

        if (start < 0) {
            throw new InvalidOperationException($"The fresh install has no table {table}.");
        }

        var end = dump.IndexOf(';', dump.IndexOf("ENGINE=", start, StringComparison.Ordinal));

        return dump[start..(end + 1)];
    }
}
