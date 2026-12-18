using Dapper;
using MySqlConnector;
using Xunit;

namespace Plus.Tests;

/// <summary>
/// Migration 194: the furni whose Habbo furnidata gives effect 193, 194 or 195 become standing effect furni with one mode.
/// Placed ones start at data 0 again.
/// </summary>
public sealed class EffectFurniMigrationTests
{
    private const string Migration = "Database/Migrations/194_EffectFurni.sql";

    private static readonly (string ItemName, int EffectId)[] EffectFurni =
    [
        ("mushroom_c21_bouncymushroom", 193), ("nft_h26_discobed", 193), ("olympics_c16_crosstrainer", 195), ("olympics_c16_trampoline", 193),
        ("olympics_c16_treadmill", 194), ("smiley_c23_trampoline1", 193), ("smiley_c23_trampoline2", 193), ("smiley_c23_trampoline3", 193),
        ("smiley_c23_trampoline4", 193), ("xmas_c18_bounceycastle", 193), ("xmas_c24_pogoball", 193)
    ];

    [Fact]
    public void TheFreshInstallShipsTheEffectFurni()
    {
        var rows = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql")).Split('\n')
            .Where(line => line.StartsWith('(') && line.Contains(",'s',", StringComparison.Ordinal)).ToArray();

        foreach (var (itemName, effectId) in EffectFurni) {
            var row = Assert.Single(rows, line => line.Contains($",'{itemName}','", StringComparison.Ordinal));
            Assert.Contains($",'standing_effect',0,1,'0','0',{effectId},", row);
        }

        Assert.Equal(Plus.HabboHotel.Items.InteractionType.StandingEffect,
            Plus.HabboHotel.Items.ItemDataManager.ReadInteractionType("olympics_c16_trampoline", "standing_effect"));
    }

    [RoomComponentDatabaseFact]
    public void TheMigrationMakesTheEffectFurniAndResetsPlacedOnes()
    {
        WithFurniture(connection =>
        {
            Assert.Equal(EffectFurni.Select(furni => (furni.ItemName, "standing_effect", 1, furni.EffectId)), connection.Query<(string, string, int, int)>(
                "SELECT item_name, interaction_type, interaction_modes_count, effect_id FROM furniture WHERE interaction_type = 'standing_effect' ORDER BY item_name"));
            Assert.Equal(new[] { (1, "0"), (2, "0"), (3, "1") }, connection.Query<(int, string)>("SELECT id, extra_data FROM items ORDER BY id"));
        });
    }

    [RoomComponentDatabaseFact]
    public void ARerunChangesNothing()
    {
        WithFurniture(connection =>
        {
            const string snapshot = "SELECT CONCAT_WS('|', id, interaction_type, interaction_modes_count, effect_id) FROM furniture ORDER BY id";
            var furniture = connection.Query<string>(snapshot).ToArray();

            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));

            Assert.Equal(furniture, connection.Query<string>(snapshot));
            Assert.Equal(new[] { (1, "0"), (2, "0"), (3, "1") }, connection.Query<(int, string)>("SELECT id, extra_data FROM items ORDER BY id"));
        });
    }

    // The furni rows as they were before the migration, plus a placed trampoline left at 1, a placed treadmill at 0 and a placed chair at 1.
    private static void WithFurniture(Action<MySqlConnection> body)
    {
        var server = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "effect_furni_" + Guid.NewGuid().ToString("N");

        using (var setup = new MySqlConnection(server)) {
            setup.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(server) { Database = schema }.ConnectionString);
            connection.Open();
            var fresh = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));
            connection.Execute("SET FOREIGN_KEY_CHECKS = 0");
            connection.Execute(Table(fresh, "furniture"));
            connection.Execute(Table(fresh, "items"));
            var names = EffectFurni.Select(furni => furni.ItemName).Append("chair").ToArray();

            for (var index = 0; index < names.Length; index++) {
                connection.Execute(
                    "INSERT INTO furniture (id, item_name, public_name, type, is_walkable, interaction_type, interaction_modes_count, effect_id, custom_params) " +
                    "VALUES (@id, @name, @name, 's', 1, 'default', 2, 0, @custom)",
                    new { id = index + 1, name = names[index], custom = names[index] == "chair" ? null : "193" });
            }

            connection.Execute("""
                INSERT INTO items (id, user_id, room_id, base_item, extra_data) VALUES
                    (1, 1, 1, (SELECT id FROM furniture WHERE item_name = 'olympics_c16_trampoline'), '1'),
                    (2, 1, 1, (SELECT id FROM furniture WHERE item_name = 'olympics_c16_treadmill'), '0'),
                    (3, 1, 1, (SELECT id FROM furniture WHERE item_name = 'chair'), '1');
                """);
            connection.Execute("SET FOREIGN_KEY_CHECKS = 1");
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));
            body(connection);
        }
        finally {
            using var cleanup = new MySqlConnection(server);
            cleanup.Execute($"DROP DATABASE `{schema}`");
        }
    }

    // The table as the fresh install creates it, so the test cannot drift from the shipped schema.
    private static string Table(string dump, string table)
    {
        var start = dump.IndexOf($"CREATE TABLE `{table}` (", StringComparison.Ordinal);
        var end = dump.IndexOf(';', dump.IndexOf("ENGINE=", start, StringComparison.Ordinal));

        return dump[start..(end + 1)];
    }
}
