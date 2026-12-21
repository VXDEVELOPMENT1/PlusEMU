using Dapper;
using MySqlConnector;
using Plus.HabboHotel.Friends;
using Xunit;

namespace Plus.Tests;

public class MessengerUtcHabiconTests
{
    [Fact]
    public void WireSecondsClampsBelowEpochAndPastInt32AndKeepsWholeSeconds()
    {
        Assert.Equal(0, MessengerTime.WireSeconds(At(new DateTime(1969, 12, 31, 23, 59, 59, DateTimeKind.Utc))));
        Assert.Equal(0, MessengerTime.WireSeconds(At(DateTime.UnixEpoch)));
        Assert.Equal(1_700_000_000, MessengerTime.WireSeconds(At(new DateTime(2023, 11, 14, 22, 13, 20, 123, DateTimeKind.Utc))));
        Assert.Equal(int.MaxValue, MessengerTime.WireSeconds(At(new DateTime(2038, 1, 19, 3, 14, 8, DateTimeKind.Utc))));
        Assert.Equal(int.MaxValue, MessengerTime.WireSeconds(At(new DateTime(9999, 12, 31, 23, 59, 59, 999, DateTimeKind.Utc))));
    }

    [Fact]
    public void MissingTimesHaveNoWireValueAndReadAsZeroSecondsAgo()
    {
        var now = new DateTime(2023, 11, 14, 22, 15, 0, DateTimeKind.Utc);
        Assert.Equal(0, MessengerTime.WireSeconds((DateTimeOffset?)null));
        Assert.Equal(0, MessengerTime.SecondsBetween(now, (DateTimeOffset?)null));
    }

    [Fact]
    public void SecondsBetweenReadsFutureAsZeroAndClampsOverflow()
    {
        var now = At(new DateTime(2023, 11, 14, 22, 15, 0, DateTimeKind.Utc));
        Assert.Equal(0, MessengerTime.SecondsBetween(now, now.AddSeconds(5)));
        Assert.Equal(60, MessengerTime.SecondsBetween(now, now.AddSeconds(-60.5)));
        Assert.Equal(int.MaxValue, MessengerTime.SecondsBetween(now, At(new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc))));
    }

    [MessengerUtcDatabaseFact]
    public async Task MigrationConvertsLegacySecondsToUtcMicrosecondsWithClamps()
    {
        await WithSchema(async connectionString =>
        {
            using var connection = new MySqlConnection(connectionString);
            connection.Open();
            CreateLegacyTables(connection);
            connection.Execute("INSERT INTO chatlogs_console (from_id, to_id, message, `timestamp`) VALUES (1, 2, 'zero', 0), (1, 2, 'negative', -5), (1, 2, 'fraction', 1700000000.123456), (1, 2, 'future', 2500000000.25), (1, 2, 'huge', 1e20), (1, 2, 'edge', 253402300799.5)");
            connection.Execute("INSERT INTO messenger_offline_messages (to_id, from_id, message, `timestamp`) VALUES (2, 1, 'old', 0), (2, 1, 'later', 2200000000.5)");
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo("Database/Migrations/31_UseUtcMessengerTimes.sql")));

            var console = connection.Query<(string Message, string? Stamp)>("SELECT message AS Message, CAST(`timestamp` AS CHAR) AS Stamp FROM chatlogs_console ORDER BY id").ToList();
            Assert.Equal(new (string, string?)[]
            {
                ("zero", null),
                ("negative", null),
                ("fraction", "2023-11-14 22:13:20.123456"),
                ("future", "2049-03-22 04:26:40.250000"),
                ("huge", null),
                ("edge", null),
            }, console);
            var offline = connection.Query<(string Message, string? Stamp)>("SELECT message AS Message, CAST(`timestamp` AS CHAR) AS Stamp FROM messenger_offline_messages ORDER BY id").ToList();
            Assert.Equal(new (string, string?)[] { ("old", null), ("later", "2039-09-18 23:06:40.500000") }, offline);
            Assert.Equal(("datetime", "YES", 6), Column(connection, "chatlogs_console"));
            Assert.Equal(("datetime", "YES", 6), Column(connection, "messenger_offline_messages"));
            Assert.Equal(1, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='chatlogs_console' AND INDEX_NAME='timestamp'"));
        });
    }

    private static DateTimeOffset At(DateTime utc) => new(utc);

    private static (string Type, string Nullable, int Precision) Column(MySqlConnection connection, string table) =>
        connection.QuerySingle<(string, string, int)>("SELECT DATA_TYPE, IS_NULLABLE, DATETIME_PRECISION FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME=@table AND COLUMN_NAME='timestamp'", new { table });

    internal static void CreateLegacyTables(MySqlConnection connection)
    {
        connection.Execute("CREATE TABLE chatlogs_console (id INT PRIMARY KEY AUTO_INCREMENT, from_id INT UNSIGNED NOT NULL, to_id INT UNSIGNED NOT NULL, message TEXT NOT NULL, `timestamp` DOUBLE NOT NULL, KEY `timestamp` (`timestamp`)) ENGINE=InnoDB");
        connection.Execute("CREATE TABLE messenger_offline_messages (id INT PRIMARY KEY AUTO_INCREMENT, to_id INT UNSIGNED NOT NULL DEFAULT 0, from_id INT UNSIGNED NOT NULL DEFAULT 0, message VARCHAR(255) NOT NULL, `timestamp` DOUBLE NOT NULL DEFAULT 0) ENGINE=InnoDB");
    }

    internal static async Task WithSchema(Func<string, Task> body)
    {
        var server = Environment.GetEnvironmentVariable("PLUS_MESSENGER_UTC_TEST_CONNECTION_STRING")!;
        var schema = "task_messenger_tests_utc_" + Guid.NewGuid().ToString("N")[..12];
        // Production Database.Connection sets these, and they change how native DATETIME values are materialised.
        var options = new MySqlConnectionStringBuilder(server) { Database = schema, AllowZeroDateTime = true, ConvertZeroDateTime = true };

        using (var admin = new MySqlConnection(server)) {
            admin.Open();
            admin.Execute($"CREATE DATABASE `{schema}`");
        }

        try {
            await body(options.ConnectionString);
        }
        finally {
            using var admin = new MySqlConnection(server);
            admin.Open();
            admin.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }
}

public sealed class MessengerUtcDatabaseFactAttribute : Xunit.FactAttribute
{
    public MessengerUtcDatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PLUS_MESSENGER_UTC_TEST_CONNECTION_STRING"))) {
            Skip = "Set PLUS_MESSENGER_UTC_TEST_CONNECTION_STRING to a server that can create and drop disposable task_messenger_tests_utc_ schemas.";
        }
    }
}
