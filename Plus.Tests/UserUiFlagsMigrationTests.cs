using Dapper;
using MySqlConnector;
using Xunit;

namespace Plus.Tests;

public sealed class UserUiFlagsMigrationTests
{
    private const string Migration = "Database/Migrations/205_UserUiFlags.sql";

    [RoomComponentDatabaseFact]
    public void TheFriendBarColumnKeepsItsValuesAndThenHoldsEveryUiFlag()
    {
        var server = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "user_ui_flags_" + Guid.NewGuid().ToString("N");

        using (var setup = new MySqlConnection(server)) {
            setup.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(server) { Database = schema }.ConnectionString);
            connection.Open();
            connection.Execute("""
                CREATE TABLE users_settings (user_id INT NOT NULL, friend_bar_state BOOL NOT NULL DEFAULT TRUE, PRIMARY KEY (user_id))
                    ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                INSERT INTO users_settings (user_id, friend_bar_state) VALUES (7, 1), (8, 0);
                """);
            var migration = File.ReadAllText(HabbiconPacketTests.Repo(Migration));

            connection.Execute(migration);
            connection.Execute(migration);

            Assert.Equal([1, 0], connection.Query<int>("SELECT friend_bar_state FROM users_settings ORDER BY user_id"));
            connection.Execute("INSERT INTO users_settings (user_id) VALUES (9); UPDATE users_settings SET friend_bar_state = 1031 WHERE user_id = 7");
            Assert.Equal([1031, 0, 1], connection.Query<int>("SELECT friend_bar_state FROM users_settings ORDER BY user_id"));
        }
        finally {
            using var cleanup = new MySqlConnection(server);
            cleanup.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }
}
