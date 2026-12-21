using Dapper;
using MySqlConnector;
using Plus.HabboHotel.Friends;
using Xunit;

namespace Plus.Tests;

public sealed class ConsoleMessageStoreDatabaseTests
{
    private static readonly DateTimeOffset Sent = new DateTimeOffset(2040, 1, 2, 3, 4, 5, TimeSpan.Zero).AddTicks(5_000_000);

    [MessengerUtcDatabaseFact]
    public async Task RecordLogsTheMessageAtTheClockTimeAndReturnsItsId()
    {
        await WithStore(async (store, connection, _) =>
        {
            var id = await store.Record(1, 2, new ConsoleContent("hello"), false);

            Assert.Equal((id, 1, 2, "hello", 0, "2040-01-02 03:04:05.500000"),
                connection.QuerySingle<(int, int, int, string, int, string)>("SELECT id, from_id, to_id, message, habbicon_id, CAST(`timestamp` AS CHAR) FROM chatlogs_console"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM messenger_offline_messages"));
        });
    }

    [MessengerUtcDatabaseFact]
    public async Task RecordQueuesAnOfflineHabbiconLinkedToItsLogRow()
    {
        await WithStore(async (store, connection, _) =>
        {
            var id = await store.Record(1, 2, new ConsoleContent(":toast_toast:", 61), true);

            Assert.Equal((":toast_toast:", 61), connection.QuerySingle<(string, int)>("SELECT message, habbicon_id FROM chatlogs_console WHERE id = @id", new { id }));
            Assert.Equal((2, 1, ":toast_toast:", id, "2040-01-02 03:04:05.500000"),
                connection.QuerySingle<(int, int, string, int, string)>("SELECT to_id, from_id, message, message_id, CAST(`timestamp` AS CHAR) FROM messenger_offline_messages"));
        });
    }

    [MessengerUtcDatabaseFact]
    public async Task RecordRollsBackTheLogRowWhenTheOfflineRowFails()
    {
        await WithStore(async (store, connection, _) =>
        {
            await Assert.ThrowsAsync<MySqlException>(() => store.Record(3, 4, new ConsoleContent(new string('x', 300)), true));

            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM chatlogs_console"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM messenger_offline_messages"));
        });
    }

    [MessengerUtcDatabaseFact]
    public async Task HistoryReturnsTheNewestPageBetweenBothUsersOldestFirst()
    {
        await WithStore(async (store, _, clock) =>
        {
            var a = await store.Record(1, 2, new ConsoleContent("a"), false);
            clock.Advance(TimeSpan.FromSeconds(10));
            var b = await store.Record(2, 1, new ConsoleContent("b"), false);
            await store.Record(1, 3, new ConsoleContent("to someone else"), false);
            await store.Record(3, 1, new ConsoleContent("from someone else"), false);
            await store.Record(3, 2, new ConsoleContent("between the others"), false);
            clock.Advance(TimeSpan.FromSeconds(10));
            var c = await store.Record(2, 1, new ConsoleContent(":toast_toast:", 61), false);
            var d = await store.Record(1, 2, new ConsoleContent("d"), false);
            clock.Advance(TimeSpan.FromSeconds(100));

            var page = await store.History(1, 2, 0, 3);

            Assert.Equal(new[]
            {
                new ConsoleMessage(b, 2, "Bob", "bob-look", new ConsoleContent("b"), 110),
                new ConsoleMessage(c, 2, "Bob", "bob-look", new ConsoleContent(":toast_toast:", 61), 100),
                new ConsoleMessage(d, 1, "Alice", "alice-look", new ConsoleContent("d"), 100),
            }, page);
            Assert.Equal(new[] { a, b, c, d }, (await store.History(2, 1, 0, 50)).Select(message => message.Id));
        });
    }

    [MessengerUtcDatabaseFact]
    public async Task HistoryBeforeAMessageIdReturnsOnlyOlderMessages()
    {
        await WithStore(async (store, _, _) =>
        {
            var a = await store.Record(1, 2, new ConsoleContent("a"), false);
            var b = await store.Record(2, 1, new ConsoleContent("b"), false);
            var c = await store.Record(1, 2, new ConsoleContent("c"), false);

            Assert.Equal(new[] { a, b }, (await store.History(1, 2, c, 50)).Select(message => message.Id));
            Assert.Equal(new[] { b }, (await store.History(1, 2, c, 1)).Select(message => message.Id));
            Assert.Empty(await store.History(1, 2, a, 50));
        });
    }

    [MessengerUtcDatabaseFact]
    public async Task HistoryKeepsAMessageFromADeletedAccountWithoutNameOrFigure()
    {
        await WithStore(async (store, connection, _) =>
        {
            var id = await store.Record(5, 1, new ConsoleContent("ghost"), false);

            Assert.Equal(new[] { new ConsoleMessage(id, 5, "", "", new ConsoleContent("ghost"), 0) }, await store.History(1, 5, 0, 50));
        });
    }

    [MessengerUtcDatabaseFact]
    public async Task TakeOfflineReturnsQueuedMessagesOldestFirstAndRemovesOnlyThem()
    {
        await WithStore(async (store, connection, clock) =>
        {
            connection.Execute("INSERT INTO messenger_offline_messages (to_id, from_id, message, `timestamp`) VALUES (2, 3, 'before history', NULL)");
            var first = await store.Record(3, 2, new ConsoleContent("first"), true);
            clock.Advance(TimeSpan.FromSeconds(30));
            var icon = await store.Record(1, 2, new ConsoleContent(":toast_toast:", 61), true);
            await store.Record(1, 9, new ConsoleContent("for someone else"), true);
            await store.Record(1, 2, new ConsoleContent("delivered live"), false);
            clock.Advance(TimeSpan.FromSeconds(60));

            var messages = await store.TakeOffline(2);

            Assert.Equal(new[]
            {
                new ConsoleMessage(0, 3, "Carl", "carl-look", new ConsoleContent("before history"), 0),
                new ConsoleMessage(first, 3, "Carl", "carl-look", new ConsoleContent("first"), 90),
                new ConsoleMessage(icon, 1, "Alice", "alice-look", new ConsoleContent(":toast_toast:", 61), 60),
            }, messages);
            Assert.Empty(await store.TakeOffline(2));
            Assert.Equal(new[] { "for someone else" }, connection.Query<string>("SELECT message FROM messenger_offline_messages"));
        });
    }

    [MessengerUtcDatabaseFact]
    public async Task HistoryMigrationRunsTwiceWithoutChanges()
    {
        await WithStore((_, connection, _) =>
        {
            connection.Execute(Migration);

            Assert.Equal(1, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='chatlogs_console' AND COLUMN_NAME='habbicon_id'"));
            Assert.Equal(1, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='messenger_offline_messages' AND COLUMN_NAME='message_id'"));
            Assert.Equal(3, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='chatlogs_console' AND INDEX_NAME='conversation'"));

            return Task.CompletedTask;
        });
    }

    private static string Migration => File.ReadAllText(HabbiconPacketTests.Repo("Database/Migrations/202_ConsoleMessageHistory.sql"));

    private static Task WithStore(Func<ConsoleMessageStore, MySqlConnection, MovableClock, Task> body) =>
        MessengerUtcHabiconTests.WithSchema(async connectionString =>
        {
            using var connection = new MySqlConnection(connectionString);
            connection.Open();
            MessengerUtcHabiconTests.CreateLegacyTables(connection);
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo("Database/Migrations/31_UseUtcMessengerTimes.sql")));
            connection.Execute(Migration);
            connection.Execute("CREATE TABLE users (id INT UNSIGNED PRIMARY KEY, username VARCHAR(50) NOT NULL, look VARCHAR(255) NOT NULL) ENGINE=InnoDB");
            connection.Execute("INSERT INTO users (id, username, look) VALUES (1, 'Alice', 'alice-look'), (2, 'Bob', 'bob-look'), (3, 'Carl', 'carl-look')");
            var clock = new MovableClock(Sent);

            await body(new ConsoleMessageStore(new HabbiconDatabaseTests.TestDatabase(connectionString), clock), connection, clock);
        });

    private sealed class MovableClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan duration) => _now += duration;
    }
}
