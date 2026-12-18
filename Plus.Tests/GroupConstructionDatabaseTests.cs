using System.Data;
using Dapper;
using MySqlConnector;
using Plus.Database;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public sealed class GroupConstructionDatabaseTests
{
    [RoomComponentDatabaseFact]
    public async Task InitialRowsArePreparedAndCreationPublishesOnlyAfterCommit()
    {
        SqlMapper.AddTypeHandler(new UtcDateTimeOffsetHandler());
        using var connection = new MySqlConnection(ProductionConnection());
        connection.Open();
        var schema = "group_construction_" + Guid.NewGuid().ToString("N");
        connection.Execute($"CREATE DATABASE `{schema}`");

        try {
            connection.Execute($"USE `{schema}`");
            connection.Execute("""
                CREATE TABLE `groups` (
                    id INT UNSIGNED AUTO_INCREMENT PRIMARY KEY, name VARCHAR(50) NOT NULL, `desc` VARCHAR(255) NOT NULL,
                    badge VARCHAR(50) NOT NULL, owner_id INT UNSIGNED NOT NULL, created DECIMAL(20,6) NULL,
                    room_id INT UNSIGNED NOT NULL, state ENUM('0','1','2') NOT NULL DEFAULT '0', colour1 INT NOT NULL,
                    colour2 INT NOT NULL, admindeco INT NOT NULL DEFAULT 0, forum_enabled BOOL NOT NULL DEFAULT FALSE);
                CREATE TABLE group_memberships (
                    id INT UNSIGNED AUTO_INCREMENT PRIMARY KEY, group_id INT UNSIGNED NOT NULL,
                    user_id INT UNSIGNED NOT NULL, `rank` BOOL NOT NULL DEFAULT FALSE, joined_at DATETIME(6) NULL);
                CREATE TABLE group_requests (group_id INT UNSIGNED NOT NULL, user_id INT UNSIGNED NOT NULL);
                CREATE TABLE rooms (id INT UNSIGNED PRIMARY KEY, owner INT UNSIGNED NOT NULL, group_id INT NOT NULL DEFAULT 0);
                INSERT INTO `groups` VALUES
                    (10, 'open', 'description', 'badge', 20, 0, 41, '0', 3, 4, 1, TRUE),
                    (11, 'locked', 'description', 'badge', 20, NULL, 41, '1', 3, 4, 1, FALSE),
                    (12, 'private', 'description', 'badge', 20, 2200000000.123456, 41, '2', 3, 4, 1, FALSE);
                INSERT INTO group_memberships (group_id, user_id, `rank`) VALUES
                    (10, 30, FALSE), (10, 20, TRUE), (10, 10, FALSE);
                INSERT INTO group_requests VALUES (10, 40), (10, 30), (10, 25);
                INSERT INTO rooms VALUES (42, 7, 0), (43, 8, 0), (44, 7, 10);
                """);
            connection.Execute(File.ReadAllText(Path.Combine(RepositoryRoot(), "Database", "Migrations",
                "26_UseUtcGroupCreationTime.sql")));
            var database = new ProbeDatabase(new MySqlConnectionStringBuilder(ProductionConnection()) { Database = schema }.ConnectionString);
            var memberships = new GroupMembershipLoader(database);
            var now = new DateTimeOffset(2041, 2, 3, 4, 5, 6, TimeSpan.Zero).AddTicks(1_234_560);
            var groups = new GroupManager(TestLogging.For<GroupManager>(), database, memberships, new FixedClock(now));

            Assert.True(groups.TryGetGroup(10, out var loaded));
            Assert.Equal([30, 10], loaded.GetMembers);
            Assert.Equal([20], loaded.GetAdministrators);
            Assert.Equal([25, 40], loaded.GetRequests);
            Assert.Equal(0, connection.QuerySingle<int>(
                "SELECT COUNT(*) FROM group_requests WHERE group_id = 10 AND user_id = 30"));
            Assert.True(loaded.HasForum);
            Assert.Equal(GroupType.Open, loaded.Type);
            Assert.Null(loaded.CreatedAt);
            Assert.True(groups.TryGetGroup(11, out var locked));
            Assert.Equal(GroupType.Locked, locked.Type);
            Assert.Null(locked.CreatedAt);
            Assert.True(groups.TryGetGroup(12, out var privateGroup));
            Assert.Equal(GroupType.Private, privateGroup.Type);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(2_200_000_000).AddTicks(1_234_560),
                privateGroup.CreatedAt);
            Assert.Equal("datetime:6", connection.QuerySingle<string>("""
                SELECT CONCAT(DATA_TYPE, ':', DATETIME_PRECISION)
                FROM information_schema.columns
                WHERE table_schema = DATABASE() AND table_name = 'groups' AND column_name = 'created'
                """));
            Assert.Contains("`created` datetime(6) NULL DEFAULT NULL",
                File.ReadAllText(Path.Combine(RepositoryRoot(), "Resources", "SQLs", "Original Database.sql")));

            var failedId = connection.QuerySingle<int>("""
                SELECT AUTO_INCREMENT FROM information_schema.tables
                WHERE table_schema = DATABASE() AND table_name = 'groups'
                """);
            var owner = new Habbo { Id = 7, Username = "owner" };
            Assert.False(groups.TryCreateGroup(owner, "wrong owner", "description", 43, "badge", 3, 4, out _));
            Assert.False(groups.TryCreateGroup(owner, "already grouped", "description", 44, "badge", 3, 4, out _));
            Assert.Throws<MySqlException>(() => groups.TryCreateGroup(
                owner, "failed", "description", 42, "badge", 3, 4, out _));
            Assert.Equal(3, connection.QuerySingle<int>("SELECT COUNT(*) FROM `groups`"));
            Assert.Equal(0, connection.QuerySingle<int>("SELECT COUNT(*) FROM group_memberships WHERE group_id <> 10"));
            Assert.Equal(0, connection.QuerySingle<int>("SELECT group_id FROM rooms WHERE id = 42"));
            Assert.False(groups.TryGetGroup(failedId, out _));

            connection.Execute("CREATE TABLE room_rights (room_id INT UNSIGNED NOT NULL, user_id INT NOT NULL); INSERT INTO room_rights VALUES (42, 8)");
            Assert.True(groups.TryCreateGroup(owner, "created", "description", 42, "badge", 3, 4, out var created));
            Assert.True(created.IsMember(owner.Id));
            Assert.True(created.IsAdmin(owner.Id));
            Assert.Equal([owner.Id], created.GetAdministrators);
            Assert.Empty(created.GetMembers);
            Assert.Equal(now, created.CreatedAt);
            Assert.Equal(now.UtcDateTime,
                DateTime.SpecifyKind(connection.QuerySingle<DateTime>(
                    "SELECT created FROM `groups` WHERE id = @id", new { created.Id }), DateTimeKind.Utc));
            Assert.Equal(1, connection.QuerySingle<int>("""
                SELECT COUNT(*) FROM group_memberships
                WHERE group_id = @groupId AND user_id = @ownerId AND `rank` = TRUE
                """, new { groupId = created.Id, ownerId = owner.Id }));
            Assert.Equal(created.Id, connection.QuerySingle<int>("SELECT group_id FROM rooms WHERE id = 42"));
            Assert.Equal(0, connection.QuerySingle<int>("SELECT COUNT(*) FROM room_rights WHERE room_id = 42"));
            Assert.False(groups.TryCreateGroup(owner, "duplicate", "description", 42, "badge", 3, 4, out _));
            Assert.Equal(1, connection.QuerySingle<int>("SELECT COUNT(*) FROM `groups` WHERE room_id = 42"));

            connection.Execute("INSERT INTO rooms VALUES (45, 7, 0)");
            var competing = new GroupManager(TestLogging.For<GroupManager>(), database, memberships,
                new FixedClock(now));
            using var start = new ManualResetEventSlim();
            Task<bool> Attempt(GroupManager manager, string name) => Task.Run(() =>
            {
                start.Wait();

                return manager.TryCreateGroup(owner, name, "description", 45, "badge", 3, 4, out _);
            });
            var first = Attempt(groups, "first contender");
            var second = Attempt(competing, "second contender");
            start.Set();
            var results = await Task.WhenAll(first, second);
            Assert.Single(results, result => result);
            Assert.Equal(1, connection.QuerySingle<int>("SELECT COUNT(*) FROM `groups` WHERE room_id = 45"));
            Assert.NotEqual(0, connection.QuerySingle<int>("SELECT group_id FROM rooms WHERE id = 45"));
        }
        finally {
            connection.Execute("USE information_schema");
            connection.Execute($"DROP DATABASE `{schema}`");
        }
    }

    private sealed class ProbeDatabase(string connectionString) : IDatabase
    {
        public bool IsConnected() => true;
        public IDbConnection Connection() => new MySqlConnection(connectionString);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static string ProductionConnection() => new MySqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!)
    {
        AllowZeroDateTime = true,
        ConvertZeroDateTime = true
    }.ConnectionString;

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Plus Emulator.csproj"))) {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }
}
