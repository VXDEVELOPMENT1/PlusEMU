using Dapper;
using MySqlConnector;
using Xunit;

namespace Plus.Tests;

public sealed class WiredWebApiStaleKeysMigrationTests
{
    private const string Migration = "Database/Migrations/198_WiredWebApiStaleKeys.sql";

    [RoomComponentDatabaseFact]
    public void KeysOfAnAddonWithoutSavedSettingsAreRemoved()
    {
        var options = new MySqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!);
        using var admin = new MySqlConnection(options.ConnectionString);
        admin.Open();
        var schema = "web_api_keys_" + Guid.NewGuid().ToString("N");
        admin.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");

        try {
            options.Database = schema;
            using var connection = new MySqlConnection(options.ConnectionString);
            connection.Open();
            connection.Execute("""
                CREATE TABLE wired_item_configurations (item_id INT UNSIGNED NOT NULL PRIMARY KEY, box_name VARCHAR(100) NOT NULL,
                    schema_version INT NOT NULL, configuration LONGTEXT NOT NULL) ENGINE=InnoDB;
                CREATE TABLE wired_web_api_keys (item_id INT UNSIGNED NOT NULL PRIMARY KEY, room_id INT UNSIGNED NOT NULL,
                    read_key_hash CHAR(64) NULL, write_key_hash CHAR(64) NULL, bulk_delete TINYINT(1) NOT NULL DEFAULT 0) ENGINE=InnoDB;
                INSERT INTO wired_item_configurations VALUES (1, 'wf_xtra_var_web_api', 2, '{}');
                INSERT INTO wired_web_api_keys (item_id, room_id, read_key_hash) VALUES (1, 10, REPEAT('a', 64)), (2, 10, REPEAT('b', 64)), (3, 20, REPEAT('c', 64));
                """);

            var sql = File.ReadAllText(HabbiconPacketTests.Repo(Migration));
            connection.Execute(sql);
            connection.Execute(sql);

            Assert.Equal([1u], connection.Query<uint>("SELECT item_id FROM wired_web_api_keys ORDER BY item_id"));
        }
        finally {
            admin.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }
}
