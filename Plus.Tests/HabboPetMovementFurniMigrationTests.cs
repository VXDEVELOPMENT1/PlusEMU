using Dapper;
using MySqlConnector;
using Xunit;

namespace Plus.Tests;

/// <summary>Migration 196: Habbo's furnidata, offers and New Additions places for Pet walks to Furni and the Pet Movement Disabler.</summary>
public sealed class HabboPetMovementFurniMigrationTests
{
    private const string Migration = "Database/Migrations/196_HabboPetMovementFurni.sql";

    [RoomComponentDatabaseFact]
    public void TheFurniGetHabboRowsOffersAndPlacesAndARerunChangesNothing()
    {
        WithCatalogue(true, connection =>
        {
            Assert.Equal(new[]
            {
                ("conf_pet_movement_disable", 19654, "Pet Movement Disabler", "pet_movement_disable", 2, (string?)null, 2.0, 0, 0, 0, "configuration"),
                ("wf_act_pet_move", 19673, "WIRED Effect: Pet walks to Furni", "wired_effect", 1, "77", 0.65, 1, 0, 0, "wired")
            }, Furni(connection));

            var listed = Listing(connection);

            // Both offers follow the two context menu offers on New Additions in both catalogues.
            Assert.Equal(new[]
            {
                (1, 0, 35672, 8), (1, 1, 35663, 7), (1, 2, 35651, 8), (1, 3, 35632, 5), (1, 4, 30, 3),
                (2, 0, 35672, 8), (2, 1, 35663, 7), (2, 2, 35651, 8), (2, 3, 35632, 5)
            }, listed);

            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));

            Assert.Equal(listed, Listing(connection));
            Assert.Equal(2, Furni(connection).Length);
            Assert.Equal(5, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_offer_products"));
        });
    }

    [RoomComponentDatabaseFact]
    public void AHotelWithoutWiredPagesGetsTheRowsButNoOffers()
    {
        WithCatalogue(false, connection =>
        {
            Assert.Equal(2, Furni(connection).Length);
            Assert.Equal(new[] { 30, 35663, 35672 }, connection.Query<int>("SELECT id FROM catalog_offers ORDER BY id"));
        });
    }

    private static (string, int, string, string, int, string?, double, int, int, int, string)[] Furni(MySqlConnection connection) =>
        connection.Query<(string, int, string, string, int, string?, double, int, int, int, string)>(
            "SELECT item_name, sprite_id, public_name, interaction_type, interaction_modes_count, custom_params, height, can_stack, is_walkable, " +
            "can_stand_on, furni_line FROM furniture WHERE item_name IN ('wf_act_pet_move', 'conf_pet_movement_disable') ORDER BY item_name").ToArray();

    private static (int Page, int Position, int Offer, int Credits)[] Listing(MySqlConnection connection) => connection.Query<(int, int, int, int)>(
        "SELECT po.page_id, po.position, o.id, o.cost_credits FROM catalog_page_offers po JOIN catalog_offers o ON o.id = po.offer_id " +
        "ORDER BY po.page_id, po.position").ToArray();

    // The New Additions pages as migration 195 left them.
    private static void WithCatalogue(bool wiredPages, Action<MySqlConnection> body)
    {
        var server = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "pet_movement_196_" + Guid.NewGuid().ToString("N");

        using (var setup = new MySqlConnection(server)) {
            setup.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(server) { Database = schema }.ConnectionString);
            connection.Open();
            var fresh = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));
            connection.Execute("SET FOREIGN_KEY_CHECKS = 0");

            foreach (var table in new[] { "furniture", "catalog_pages", "catalog_offers", "catalog_offer_products", "catalog_page_offers" }) {
                connection.Execute(Table(fresh, table));
            }

            connection.Execute("""
                INSERT INTO furniture (id, item_name, public_name, sprite_id, interaction_type, has_furnidata, stack_height, height) VALUES
                    (10, 'wf_trg_click_context_menu', 'trigger', 19685, 'wired_trigger', 1, 0.65, 0.65),
                    (11, 'wf_xtra_context_menu_item', 'add-on', 19694, 'wired_addon', 1, 0.74, 0.74),
                    (12, 'other', 'other', 1, 'default', 1, 1, 1);
                INSERT INTO catalog_offers (id, localization_key, cost_credits) VALUES
                    (35663, 'wf_trg_click_context_menu', 7), (35672, 'wf_xtra_context_menu_item', 8), (30, 'other', 3);
                INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id) VALUES
                    (35663, 0, 'furni', 10), (35672, 0, 'furni', 11), (30, 0, 'furni', 12);
                """);
            connection.Execute(wiredPages
                ? """
                  INSERT INTO catalog_pages (id, caption, link, catalog_mode) VALUES
                      (1, 'New Additions', 'wired_new', 'NORMAL'), (2, 'New Additions', 'wired_new', 'BUILDERS_CLUB');
                  INSERT INTO catalog_page_offers (page_id, offer_id, position) VALUES
                      (1, 35672, 0), (1, 35663, 1), (1, 30, 2), (2, 35672, 0), (2, 35663, 1);
                  """
                : "INSERT INTO catalog_pages (id, caption, link, catalog_mode) VALUES (5, 'Other', 'other', 'NORMAL');");
            connection.Execute("SET FOREIGN_KEY_CHECKS = 1");
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));
            body(connection);
        }
        finally {
            using var cleanup = new MySqlConnection(server);
            cleanup.Execute($"DROP DATABASE `{schema}`");
        }
    }

    private static string Table(string dump, string table)
    {
        var start = dump.IndexOf($"CREATE TABLE `{table}` (", StringComparison.Ordinal);
        var end = dump.IndexOf(';', dump.IndexOf("ENGINE=", start, StringComparison.Ordinal));

        return dump[start..(end + 1)];
    }
}
