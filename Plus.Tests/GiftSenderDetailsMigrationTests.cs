using Dapper;
using MySqlConnector;
using Xunit;

namespace Plus.Tests;

public sealed class GiftSenderDetailsMigrationTests
{
    private const string Migration = "Database/Migrations/199_GiftSenderDetails.sql";

    [RoomComponentDatabaseFact]
    public void OlderGiftsGetTheSenderNameFigureAndProductCode()
    {
        var server = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "gift_sender_details_" + Guid.NewGuid().ToString("N");

        using (var setup = new MySqlConnection(server)) {
            setup.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(server) { Database = schema }.ConnectionString);
            connection.Open();
            connection.Execute("""
                CREATE TABLE furniture (id INT UNSIGNED NOT NULL, item_name VARCHAR(70) NOT NULL, interaction_type VARCHAR(25) NOT NULL DEFAULT 'default',
                    PRIMARY KEY (id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                CREATE TABLE users (id INT NOT NULL, username VARCHAR(125) NOT NULL, look CHAR(255) DEFAULT NULL, PRIMARY KEY (id))
                    ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                CREATE TABLE items (id INT UNSIGNED NOT NULL, base_item INT UNSIGNED NOT NULL, extra_data TEXT, PRIMARY KEY (id))
                    ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                INSERT INTO furniture (id, item_name, interaction_type) VALUES (50, 'rare_dragonlamp', 'default'), (60, 'present_gen', 'gift');
                INSERT INTO users (id, username, look) VALUES (7, 'Gemma', 'hd-180-1.ch-210-66');
                """);
            var rows = new Dictionary<uint, (uint BaseItem, string Data)>
            {
                [1] = (60, Fields("recipient", "Merry Christmas", "7", "50", "3", "4", "5")),
                [2] = (60, Fields("recipient", "Hi", "99", "50", "3", "4", "5")),
                [3] = (60, Fields("recipient", "Hi", "7", "50", "3", "4", "5", "Old", "hd-1", "chair")),
                [4] = (50, Fields("recipient", "Hi", "7", "50", "3", "4", "5")),
                [5] = (60, "broken"),
            };

            foreach (var (id, row) in rows) {
                connection.Execute("INSERT INTO items (id, base_item, extra_data) VALUES (@id, @BaseItem, @Data)", new { id, row.BaseItem, row.Data });
            }

            var migration = File.ReadAllText(HabbiconPacketTests.Repo(Migration));

            connection.Execute(migration);
            connection.Execute(migration);

            Assert.Equal(
            [
                Fields("recipient", "Merry Christmas", "7", "50", "3", "4", "5", "Gemma", "hd-180-1.ch-210-66", "rare_dragonlamp"),
                Fields("recipient", "Hi", "99", "50", "3", "4", "5", "", "", "rare_dragonlamp"),
                rows[3].Data,
                rows[4].Data,
                rows[5].Data
            ], connection.Query<string>("SELECT extra_data FROM items ORDER BY id"));
        }
        finally {
            using var cleanup = new MySqlConnection(server);
            cleanup.Execute($"DROP DATABASE `{schema}`");
        }
    }

    private static string Fields(params string[] fields) => string.Join('\u0005', fields);
}
