using Dapper;
using MySqlConnector;
using Xunit;

namespace Plus.Tests;

/// <summary>Migration 195: Habbo's furnidata, offers and catalogue places for the Context Menu Item add-on and its trigger.</summary>
public sealed class HabboContextMenuFurniMigrationTests
{
    private const string Migration = "Database/Migrations/195_HabboContextMenuFurni.sql";

    [RoomComponentDatabaseFact]
    public void TheBoxesGetHabboRowsOffersAndPlacesAndARerunChangesNothing()
    {
        WithCatalogue(true, connection =>
        {
            Assert.Equal(new[]
            {
                ("wf_trg_click_context_menu", 19685, "WIRED Trigger: User clicks context menu", "35", 0.65, 1),
                ("wf_xtra_context_menu_item", 19694, "WIRED Global Add-on: Context Menu Item", "2004", 0.74, 1)
            }, Furni(connection));

            var listed = Listing(connection);

            // The Wired Add-Ons page loses the add-on, and the trigger moves to the end of the Wired Triggers page.
            Assert.Equal(new[]
            {
                (1, 0, 35672, 8), (1, 1, 35663, 7), (1, 2, 30, 3), (2, 0, 35672, 8), (2, 1, 35663, 7),
                (3, 4, 30, 3), (3, 5, 35663, 7)
            }, listed);
            Assert.Equal(new[] { 2u, 4u }, connection.Query<uint>("SELECT item_id FROM wired_item_configurations ORDER BY item_id"));

            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));

            Assert.Equal(listed, Listing(connection));
            Assert.Equal(2, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM wired_item_configurations"));
            Assert.Equal(3, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_offer_products"));
        });
    }

    [RoomComponentDatabaseFact]
    public void AHotelWithoutWiredPagesGetsTheRowsButNoOffers()
    {
        WithCatalogue(false, connection =>
        {
            Assert.Equal(2, Furni(connection).Length);
            Assert.Equal(new[] { 30 }, connection.Query<int>("SELECT id FROM catalog_offers"));
        });
    }

    private static (string, int, string, string, double, int)[] Furni(MySqlConnection connection) => connection.Query<(string, int, string, string, double, int)>(
        "SELECT item_name, sprite_id, public_name, custom_params, stack_height, can_stand_on FROM furniture WHERE item_name LIKE 'wf_%' ORDER BY item_name").ToArray();

    private static (int Page, int Position, int Offer, int Credits)[] Listing(MySqlConnection connection) => connection.Query<(int, int, int, int)>(
        "SELECT po.page_id, po.position, o.id, o.cost_credits FROM catalog_page_offers po JOIN catalog_offers o ON o.id = po.offer_id " +
        "ORDER BY po.page_id, po.position").ToArray();

    // The boxes as migrations 173 and 174 left them, sold on the Wired Triggers and Wired Add-Ons pages, with old and Habbo settings.
    private static void WithCatalogue(bool wiredPages, Action<MySqlConnection> body)
    {
        var server = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "context_menu_195_" + Guid.NewGuid().ToString("N");

        using (var setup = new MySqlConnection(server)) {
            setup.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(server) { Database = schema }.ConnectionString);
            connection.Open();
            var fresh = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));
            connection.Execute("SET FOREIGN_KEY_CHECKS = 0");

            foreach (var table in new[] { "furniture", "catalog_pages", "catalog_offers", "catalog_offer_products", "catalog_page_offers",
                         "catalog_marketplace_offers", "wired_item_configurations" }) {
                connection.Execute(Table(fresh, table));
            }

            connection.Execute("""
                INSERT INTO furniture (id, item_name, public_name, sprite_id, interaction_type, has_furnidata, stack_height, height) VALUES
                    (10, 'wf_trg_click_context_menu', 'old', 9000003, 'wired_trigger', 1, 0.1, 0.1),
                    (11, 'wf_xtra_context_menu_item', 'old', 9000004, 'wired_addon', 1, 0.1, 0.1),
                    (12, 'other', 'other', 1, 'default', 1, 1, 1);
                INSERT INTO catalog_offers (id, localization_key, cost_credits) VALUES
                    (20, 'wf_trg_click_context_menu', 5), (21, 'wf_xtra_context_menu_item', 5), (30, 'other', 3);
                INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id) VALUES
                    (20, 0, 'furni', 10), (21, 0, 'furni', 11), (30, 0, 'furni', 12);
                INSERT INTO wired_item_configurations (item_id, box_name, schema_version, configuration) VALUES
                    (1, 'wf_xtra_context_menu_item', 1, '{"NativeCode":9000}'), (2, 'wf_act_show_message', 1, '{}'),
                    (3, 'wf_trg_click_context_menu', 1, '{"NativeCode":9001}'), (4, 'wf_trg_click_context_menu', 1, '{"NativeCode":35}');
                """);
            connection.Execute(wiredPages
                ? """
                  INSERT INTO catalog_pages (id, caption, link, catalog_mode) VALUES
                      (1, 'New Additions', 'wired_new', 'NORMAL'), (2, 'New Additions', 'wired_new', 'BUILDERS_CLUB'),
                      (3, 'Wired Triggers', 'wired_triggers', 'NORMAL'), (4, 'Wired Add-Ons', 'wired_addons', 'NORMAL');
                  INSERT INTO catalog_page_offers (page_id, offer_id, position) VALUES (1, 30, 0), (3, 30, 4), (3, 20, 5), (4, 21, 13);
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
