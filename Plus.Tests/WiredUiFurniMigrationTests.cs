using Dapper;
using MySqlConnector;
using Xunit;

namespace Plus.Tests;

/// <summary>
/// Migration 193: the Wired UI furni with their furnidata, and a Wired UI page after Wired Chests in both catalogues. Habbo sells no
/// cutscene furni, so it gets no offer.
/// </summary>
public sealed class WiredUiFurniMigrationTests
{
    private const string Migration = "Database/Migrations/193_WiredUiFurni.sql";

    private static readonly (int Id, string Key, int Credits)[] HabboOffers =
    [
        (35666, "wf_trg_ui_input", 4), (35665, "wf_trg_ui_closed", 4), (35659, "wf_cnd_ui_is_open", 4), (35660, "wf_cnd_ui_not_open", 4),
        (35650, "wf_act_open_ui", 6), (35645, "wf_act_close_ui", 6), (35670, "wf_ui_notification", 4), (35671, "wf_ui_warning", 4),
        (35667, "wf_ui_confirmation", 4), (35669, "wf_ui_keyboard", 8)
    ];

    [RoomComponentDatabaseFact]
    public void TheElevenFurniGetTheirHabboFurnidataRows()
    {
        WithCatalogue(true, connection =>
        {
            var rows = connection.Query<Furni>(
                "SELECT item_name AS ItemName, type AS Type, sprite_id AS SpriteId, interaction_type AS Interaction, width AS Width, length AS Length, " +
                "xdim AS XDim, ydim AS YDim, can_stand_on AS StandOn, is_walkable AS Walkable, stack_height AS StackHeight, custom_params AS CustomParams, " +
                "has_furnidata AS Furnidata, revision AS Revision, public_name AS PublicName, name AS Name, description AS Description " +
                "FROM furniture WHERE item_name LIKE 'wf_%' ORDER BY item_name").ToArray();

            Assert.Equal(new[]
            {
                Box("wf_act_close_ui", 19667, "wired_effect", "68", "WIRED Effect: Close UI"),
                Box("wf_act_open_ui", 19672, "wired_effect", "67", "WIRED Effect: Open UI"),
                Box("wf_cnd_ui_is_open", 19681, "wired_condition", "47", "WIRED Condition: UI is open"),
                Box("wf_cnd_ui_not_open", 19682, "wired_condition", "50", "WIRED Negative Condition: UI Is Not Open"),
                Box("wf_trg_ui_closed", 19687, "wired_trigger", "32", "WIRED Trigger: UI Closed"),
                Box("wf_trg_ui_input", 19688, "wired_trigger", "33", "WIRED Trigger: UI Input received"),
                Ui("wf_ui_confirmation", 19689, "WIRED UI: Confirmation"),
                Ui("wf_ui_cutscene_options", 19690, "WIRED UI: Cutscene Options"),
                Ui("wf_ui_keyboard", 19691, "WIRED UI: Keyboard"),
                Ui("wf_ui_notification", 19692, "WIRED UI: Notification"),
                Ui("wf_ui_warning", 19693, "WIRED UI: Warning")
            }, rows);
        });
    }

    [RoomComponentDatabaseFact]
    public void TheBuildersClubGetsAWiredUiPageRightAfterWiredChests() => AssertWiredUiPage("BUILDERS_CLUB", 2, new[]
    {
        ("Wired Chests", 7), ("Wired UI", 8), ("Extras", 9), ("Wired Archive", 10)
    });

    [RoomComponentDatabaseFact]
    public void TheNormalCatalogueGetsTheSameWiredUiPageRightAfterWiredChests() => AssertWiredUiPage("NORMAL", 1, new[]
    {
        ("New Additions", 0), ("Wired Chests", 7), ("Wired UI", 8), ("Extras", 9), ("Wired Archive", 10), ("More Wired", 11)
    });

    [RoomComponentDatabaseFact]
    public void EachOfferSellsOneOfItsFurniAtHabbosPrice()
    {
        WithCatalogue(true, connection =>
        {
            var offers = connection.Query<(int, string, int, int, int)>(
                "SELECT o.id, o.localization_key, o.cost_credits, o.cost_points, o.enabled FROM catalog_offers o WHERE o.localization_key LIKE 'wf_%' ORDER BY o.id").ToArray();
            var products = connection.Query<(int, string, string, int)>(
                "SELECT op.offer_id, op.product_type, f.item_name, op.amount FROM catalog_offer_products op JOIN furniture f ON f.id = op.furniture_id " +
                "WHERE f.item_name LIKE 'wf_%' ORDER BY op.offer_id, op.position").ToArray();

            Assert.Equal(HabboOffers.OrderBy(offer => offer.Id).Select(offer => (offer.Id, offer.Key, offer.Credits, 0, 1)), offers);
            Assert.Equal(HabboOffers.OrderBy(offer => offer.Id).Select(offer => (offer.Id, "furni", offer.Key, 1)), products);
        });
    }

    [RoomComponentDatabaseFact]
    public void TheCutsceneFurniTakesTheIdAfterTheOtherTen()
    {
        WithCatalogue(true, connection =>
        {
            var names = connection.Query<string>("SELECT item_name FROM furniture WHERE item_name LIKE 'wf_%' ORDER BY id").ToArray();

            Assert.Equal("wf_ui_cutscene_options", names[^1]);
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_offers WHERE localization_key = 'wf_ui_cutscene_options'"));
        });
    }

    [RoomComponentDatabaseFact]
    public void ARerunChangesNothing()
    {
        WithCatalogue(true, connection =>
        {
            var before = Snapshot(connection);

            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));

            Assert.Equal(before, Snapshot(connection));
            Assert.Equal(11, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM furniture WHERE item_name LIKE 'wf_%'"));
            Assert.Equal(2, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_pages WHERE link = 'wired_ui'"));
            Assert.Equal(20, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_page_offers"));
        });
    }

    [RoomComponentDatabaseFact]
    public void AHotelWithoutWiredChestsGetsTheFurniButNoPagesOrOffers()
    {
        WithCatalogue(false, connection =>
        {
            Assert.Equal(11, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM furniture WHERE item_name LIKE 'wf_%'"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_pages WHERE link = 'wired_ui'"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_offers"));
        });
    }

    private static void AssertWiredUiPage(string mode, int wiredId, (string Caption, int Position)[] siblings)
    {
        WithCatalogue(true, connection =>
        {
            var page = connection.QuerySingle<(int, string, int, string, string, string, bool, bool, int)>(
                "SELECT id, caption, icon, link, layout, catalog_mode, visible, enabled, parent_id FROM catalog_pages WHERE link = 'wired_ui' AND catalog_mode = @mode",
                new { mode });
            var pageId = page.Item1;

            Assert.Equal((pageId, "Wired UI", 376, "wired_ui", "default_3x3", mode, true, true, wiredId), page);
            Assert.Equal(siblings, connection.Query<(string, int)>(
                "SELECT caption, position FROM catalog_pages WHERE parent_id = @wiredId ORDER BY position", new { wiredId }).ToArray());
            Assert.Equal(new[] { ("Other", 8) }, connection.Query<(string, int)>("SELECT caption, position FROM catalog_pages WHERE link = 'other'").ToArray());
            Assert.Equal(new[] { (0, "catalog_wired_header1"), (1, "catalog_teaser_new"), (2, "") }, connection.Query<(int, string)>(
                "SELECT slot, image FROM catalog_page_images WHERE page_id = @pageId ORDER BY slot", new { pageId }).ToArray());
            Assert.Equal(new[] { (0, ""), (1, ""), (2, "") }, connection.Query<(int, string)>(
                "SELECT slot, text FROM catalog_page_texts WHERE page_id = @pageId ORDER BY slot", new { pageId }).ToArray());
            Assert.Equal(HabboOffers.Select((offer, position) => (position, offer.Id, offer.Key, offer.Credits)), connection.Query<(int, int, string, int)>(
                "SELECT po.position, o.id, o.localization_key, o.cost_credits FROM catalog_page_offers po JOIN catalog_offers o ON o.id = po.offer_id " +
                "WHERE po.page_id = @pageId ORDER BY po.position", new { pageId }).ToArray());
        });
    }

    private static string Snapshot(MySqlConnection connection) => string.Join("\n",
        new[]
        {
            "SELECT id, item_name, sprite_id, interaction_type FROM furniture ORDER BY id",
            "SELECT id, parent_id, caption, position, link, catalog_mode FROM catalog_pages ORDER BY id",
            "SELECT page_id, slot, image FROM catalog_page_images ORDER BY page_id, slot",
            "SELECT page_id, slot, text FROM catalog_page_texts ORDER BY page_id, slot",
            "SELECT id, localization_key, cost_credits FROM catalog_offers ORDER BY id",
            "SELECT offer_id, position, furniture_id FROM catalog_offer_products ORDER BY offer_id, position",
            "SELECT page_id, offer_id, position FROM catalog_page_offers ORDER BY page_id, offer_id"
        }.SelectMany(sql => connection.Query(sql).Select(row => string.Join("|", ((IDictionary<string, object?>)row).Values)).Prepend(sql)));

    private static Furni Box(string itemName, int spriteId, string interaction, string code, string name) =>
        new(itemName, "s", spriteId, interaction, 1, 1, 1, 1, true, true, 0.65, code, true, 76351, name, name, itemName + " desc");

    private static Furni Ui(string itemName, int spriteId, string name) =>
        new(itemName, "s", spriteId, "wired_ui", 1, 1, 1, 1, false, false, 0.25, null, true, 76351, name, name, itemName + " desc");

    private sealed record Furni(string ItemName, string Type, int SpriteId, string Interaction, int Width, int Length, int XDim, int YDim,
        bool StandOn, bool Walkable, double StackHeight, string? CustomParams, bool Furnidata, int Revision, string PublicName, string Name, string Description);

    private static void WithCatalogue(bool wiredSection, Action<MySqlConnection> body)
    {
        var server = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "wired_ui_furni_" + Guid.NewGuid().ToString("N");

        using (var setup = new MySqlConnection(server)) {
            setup.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(server) { Database = schema }.ConnectionString);
            connection.Open();
            var fresh = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));
            connection.Execute("SET FOREIGN_KEY_CHECKS = 0");

            foreach (var table in new[] { "furniture", "catalog_pages", "catalog_page_images", "catalog_page_texts", "catalog_offers", "catalog_offer_products", "catalog_page_offers" }) {
                connection.Execute(Table(fresh, table));
            }

            connection.Execute("SET FOREIGN_KEY_CHECKS = 1");
            connection.Execute("INSERT INTO catalog_pages (id, parent_id, caption, position, link, catalog_mode) VALUES (30, NULL, 'Other', 8, 'other', 'NORMAL')");

            if (wiredSection) {
                connection.Execute("""
                    INSERT INTO catalog_pages (id, parent_id, caption, position, link, catalog_mode, enabled) VALUES
                        (1, NULL, 'Wired', 10, 'wired2', 'NORMAL', 0), (2, NULL, 'Wired', 7, 'wired2', 'BUILDERS_CLUB', 0);
                    INSERT INTO catalog_pages (id, parent_id, caption, position, link, catalog_mode) VALUES
                        (10, 1, 'New Additions', 0, 'wired_new', 'NORMAL'), (11, 1, 'Wired Chests', 7, 'wired_chests_parent', 'NORMAL'),
                        (12, 1, 'Extras', 8, 'wired_extras', 'NORMAL'), (13, 1, 'Wired Archive', 9, 'wired_archive', 'NORMAL'),
                        (14, 1, 'More Wired', 10, 'plus_wired_more', 'NORMAL'),
                        (20, 2, 'Wired Chests', 7, 'wired_chests_parent', 'BUILDERS_CLUB'), (21, 2, 'Extras', 8, 'wired_extras', 'BUILDERS_CLUB'),
                        (22, 2, 'Wired Archive', 9, 'wired_archive', 'BUILDERS_CLUB');
                    """);
            }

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
