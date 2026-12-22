using System.Text.RegularExpressions;
using Dapper;
using MySqlConnector;
using Xunit;

namespace Plus.Tests;

/// <summary>
/// Migration 204: Habbo's furnidata rows for the cinematic boxes, Play Trax Sound, Trax packs 80 and 81 and the Camera Disabler, and their
/// places in both catalogues: the Cinematic Wired page, New Additions, Wired Effects, Extras and Configuration Items.
/// </summary>
public sealed class CinematicWiredFurniMigrationTests
{
    private const string Migration = "Database/Migrations/204_CinematicWiredFurni.sql";

    // item_name, sprite_id, public_name, interaction_type, custom_params, special_type, can_stand_on, is_walkable, height, furni_line, category.
    private static readonly (string, int, string, string, string?, int, int, int, double, string, string)[] Expected =
    [
        ("conf_camera_disable", 19653, "Camera Disabler", "camera_disable", null, 1, 0, 0, 1.0, "configuration", "other"),
        ("sound_set_80", 19655, "Video Game Sounds, Vol. 1", "default", "80", 7, 0, 0, 0.2, "traxpax", "music"),
        ("sound_set_81", 19656, "Video Game Sounds, Vol. 2", "default", "81", 7, 0, 0, 0.2, "traxpax", "music"),
        Box("wf_act_cine_camera_fx", 19657, "WIRED Effect: Camera FX", "wired_effect", "75"),
        Box("wf_act_cine_camera_shake", 19658, "WIRED Effect: Camera Shake", "wired_effect", "71"),
        Box("wf_act_cine_close_speech", 19659, "WIRED Effect: Close Cinematic Speech", "wired_effect", "86"),
        Box("wf_act_cine_control_camera", 19660, "WIRED Effect: Control User Camera", "wired_effect", "76"),
        Box("wf_act_cine_darkness", 19661, "WIRED Effect: Darkness & Spotlight", "wired_effect", "79"),
        Box("wf_act_cine_follow_object", 19662, "WIRED Effect: Camera Follows Object", "wired_effect", "73"),
        Box("wf_act_cine_move_camera", 19663, "WIRED Effect: Move Camera to Location", "wired_effect", "72"),
        Box("wf_act_cine_speech", 19664, "WIRED Effect: Cinematic Speech", "wired_effect", "80"),
        Box("wf_act_cine_stop_camera", 19665, "WIRED Effect: Stop Camera Control", "wired_effect", "70"),
        Box("wf_act_cine_zoom_camera", 19666, "WIRED Effect: Zoom Camera", "wired_effect", "74"),
        Box("wf_act_play_trax_sound", 19674, "WIRED Effect: Play Trax Sound", "wired_effect", "85"),
        Box("wf_act_user_walk_to_furni", 19677, "WIRED Effect: User walks to Furni", "wired_effect", "78", standOn: 0),
        Box("wf_cnd_cine_camera_controlled", 19678, "WIRED Condition: Camera is Controlled", "wired_condition", "48"),
        Box("wf_cnd_cine_no_camera_control", 19679, "WIRED Negative Condition: Camera Is Not Controlled", "wired_condition", "51"),
        Box("wf_trg_cine_skip_camera", 19684, "WIRED Trigger: User Skips Camera Control", "wired_trigger", "34")
    ];

    private static (string, int, string, string, string?, int, int, int, double, string, string) Box(string name, int sprite, string publicName,
        string interaction, string code, int standOn = 1) => (name, sprite, publicName, interaction, code, 1, standOn, standOn, 0.65, "wired", "wired");

    // Offer id, localization key, item name and credits, in the order of Habbo's Cinematic Wired page.
    private static readonly (int Id, string Key, string Item, int Credits)[] CinematicOffers =
    [
        Sold(35638, "wf_act_cine_control_camera", 8), Sold(35643, "wf_act_cine_stop_camera", 5), Sold(35641, "wf_act_cine_move_camera", 7),
        Sold(35640, "wf_act_cine_follow_object", 7), Sold(35644, "wf_act_cine_zoom_camera", 7), Sold(35639, "wf_act_cine_darkness", 7),
        Sold(35635, "wf_act_cine_camera_fx", 8), Sold(35636, "wf_act_cine_camera_shake", 7), Sold(35642, "wf_act_cine_speech", 6),
        Sold(35637, "wf_act_cine_close_speech", 5), Sold(35656, "wf_cnd_cine_camera_controlled", 5), Sold(35657, "wf_cnd_cine_no_camera_control", 5),
        Sold(35662, "wf_trg_cine_skip_camera", 5), Sold(35668, "wf_ui_cutscene_options", 6), Sold(35655, "wf_act_user_walk_to_furni", 8)
    ];

    private static readonly (int Id, string Key, string Item, int Credits)[] OtherOffers =
    [
        Sold(35652, "wf_act_play_trax_sound", 7), (35633, "A0 sound_set_80", "sound_set_80", 5), (35634, "A0 sound_set_81", "sound_set_81", 5),
        Sold(35631, "conf_camera_disable", 7)
    ];

    private static readonly int[] TraxPacks = [35633, 35634];
    private static readonly int[] CinematicPage = CinematicOffers.Select(offer => offer.Id).ToArray();

    // Habbo's whole New Additions page: the new offers, then the context menu, pet movement and Wired UI offers a hotel already has.
    private static readonly int[] NewAdditions =
    [
        35652, 35633, 35634, .. CinematicPage, 35631, 35669, 35672, 35663, 35651, 35632, 35666, 35665, 35659, 35660, 35650, 35645, 35670, 35671, 35667
    ];

    private static (int, string, string, int) Sold(int id, string item, int credits) => (id, item, item, credits);

    [RoomComponentDatabaseFact]
    public void TheFurniGetHabboRowsAndARerunChangesNothing()
    {
        WithFurniture(connection =>
        {
            Assert.Equal(Expected, Furni(connection));
            var before = Snapshot(connection);

            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));

            Assert.Equal(before, Snapshot(connection));
        }, Catalogue);
    }

    [RoomComponentDatabaseFact]
    public void AnUpgradedHotelSellsTheFurniLikeHabbo()
    {
        WithFurniture(connection =>
        {
            AssertSoldLikeHabbo(connection);
            Assert.Equal([.. NewAdditions, 35257], Page(connection, "NORMAL", "wired_new"));
            Assert.Equal([.. NewAdditions.Except(TraxPacks), 35257], Page(connection, "BUILDERS_CLUB", "wired_new"));
            Assert.Equal([9120, 9116, 35652, 13132, 28197, 35655, 35651, 34242], Page(connection, "NORMAL", "wired_effects"));
            Assert.Equal([28805, 28804, 35246, 35632, 35631], Page(connection, "NORMAL", "configitems"));
            Assert.Equal([28113, 35253, 35633, 35634], Page(connection, "NORMAL", "wired_extras"));
            Assert.Equal([28113, 35253], Page(connection, "BUILDERS_CLUB", "wired_extras"));
        }, Catalogue);
    }

    [RoomComponentDatabaseFact]
    public void ANewHotelSellsTheFurniLikeHabbo()
    {
        WithFurniture(AssertSoldLikeHabbo, FreshRows(), migrate: false);
    }

    [RoomComponentDatabaseFact]
    public void AHotelKeepsItsOwnPagesOffersAndOrder()
    {
        WithFurniture(connection =>
        {
            Assert.Equal(("Movie Wired", 12, 9), connection.QuerySingle<(string, int, int)>(
                "SELECT caption, icon, position FROM catalog_pages WHERE link = 'wired_cine' AND catalog_mode = 'NORMAL'"));
            Assert.Equal(("Wired UI", 20), connection.QuerySingle<(string, int)>("SELECT caption, position FROM catalog_pages WHERE id = 11"));
            Assert.Equal([.. CinematicPage.Except([35638, 35643]), 35643], Page(connection, "NORMAL", "wired_cine"));
            Assert.Equal(99, connection.ExecuteScalar<int>("SELECT cost_credits FROM catalog_offers WHERE id = 35643"));
            Assert.Equal(("own_offer", 3), connection.QuerySingle<(string, int)>("SELECT localization_key, cost_credits FROM catalog_offers WHERE id = 35638"));
            Assert.Equal([9116, 35652, 35651, 34242, 28197, 35655], Page(connection, "NORMAL", "wired_effects"));
            Assert.Equal([28804, 35632, 35246, 35631], Page(connection, "NORMAL", "configitems"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_page_offers WHERE offer_id = 35666 AND page_id = 10"));
        }, Catalogue + """
           SET FOREIGN_KEY_CHECKS = 1;
           INSERT INTO catalog_pages (id, parent_id, caption, icon, position, link, catalog_mode) VALUES (90, 1, 'Movie Wired', 12, 9, 'wired_cine', 'NORMAL');
           UPDATE catalog_pages SET position = 20 WHERE id = 11;
           INSERT INTO catalog_offers (id, localization_key, cost_credits) VALUES (35638, 'own_offer', 3), (35643, 'wf_act_cine_stop_camera', 99);
           INSERT INTO catalog_page_offers (page_id, offer_id, position) VALUES (90, 35643, 0), (12, 35651, 3), (13, 35632, 1);
           DELETE FROM catalog_offers WHERE id IN (35666, 9120, 13132, 28805);
           UPDATE catalog_page_offers SET position = 9 WHERE page_id = 12 AND offer_id = 28197;
           UPDATE catalog_page_offers SET position = 2 WHERE page_id = 13 AND offer_id = 35246;
           UPDATE catalog_page_offers SET position = 0 WHERE page_id = 13 AND offer_id = 28804;
           """);
    }

    [RoomComponentDatabaseFact]
    public void AHotelsOwnOfferOnAnOlderHabboIdIsNotPutOnThePages()
    {
        WithFurniture(connection =>
        {
            Assert.Equal([.. NewAdditions.Except([35669, 35671]), 35257], Page(connection, "NORMAL", "wired_new"));
            Assert.Equal([28805, 28804, 35246, 35631], Page(connection, "NORMAL", "configitems"));
            Assert.Equal(("own_offer", 8), connection.QuerySingle<(string, int)>("SELECT localization_key, cost_credits FROM catalog_offers WHERE id = 35669"));
        }, Catalogue + """
           UPDATE catalog_offers SET localization_key = 'own_offer' WHERE id IN (35669, 35632);
           UPDATE catalog_offer_products SET furniture_id = 5000 WHERE offer_id = 35671;
           """);
    }

    [RoomComponentDatabaseFact]
    public void AHotelWithoutAPageGetsTheRest()
    {
        WithFurniture(connection =>
        {
            Assert.Equal(CinematicPage, Page(connection, "NORMAL", "wired_cine"));
            Assert.Equal(("Cinematic Wired", 11), connection.QuerySingle<(string, int)>(
                "SELECT caption, position FROM catalog_pages WHERE link = 'wired_cine' AND catalog_mode = 'NORMAL'"));
            Assert.Equal([28805, 28804, 35246, 35632, 35631], Page(connection, "NORMAL", "configitems"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_offers WHERE id IN @TraxPacks", new { TraxPacks }));
        }, Catalogue + "SET FOREIGN_KEY_CHECKS = 1; DELETE FROM catalog_pages WHERE id IN (10, 11, 12, 14);");
    }

    [RoomComponentDatabaseFact]
    public void AHotelWithoutWiredPagesGetsTheFurniOnly()
    {
        WithFurniture(connection =>
        {
            Assert.Equal(Expected.Length, Furni(connection).Length);
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_offers"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM catalog_pages"));
        });
    }

    private static void AssertSoldLikeHabbo(MySqlConnection connection)
    {
        Assert.Equal(CinematicOffers.Concat(OtherOffers).OrderBy(offer => offer.Id).Select(offer => (offer.Id, offer.Key, offer.Item, offer.Credits, 0, 0, 1, 1)),
            connection.Query<(int, string, string, int, int, int, int, int)>(
                "SELECT o.id, o.localization_key, f.item_name, o.cost_credits, o.cost_points, o.club_level, op.amount, o.enabled FROM catalog_offers o " +
                "JOIN catalog_offer_products op ON op.offer_id = o.id JOIN furniture f ON f.id = op.furniture_id WHERE o.id IN @ids ORDER BY o.id",
                new { ids = CinematicOffers.Concat(OtherOffers).Select(offer => offer.Id) }));

        foreach (var mode in new[] { "NORMAL", "BUILDERS_CLUB" }) {
            var page = connection.QuerySingle<(int, string, int, string, bool, bool)>(
                "SELECT id, caption, icon, layout, visible, enabled FROM catalog_pages WHERE link = 'wired_cine' AND catalog_mode = @mode", new { mode });
            Assert.Equal((page.Item1, "Cinematic Wired", 375, "default_3x3", true, true), page);
            Assert.Equal(new[] { (0, "catalog_wired_header1"), (1, "catalog_teaser_new"), (2, "") }, connection.Query<(int, string)>(
                "SELECT slot, image FROM catalog_page_images WHERE page_id = @id ORDER BY slot", new { id = page.Item1 }));
            Assert.Equal(new[] { (0, ""), (1, ""), (2, "") }, connection.Query<(int, string)>(
                "SELECT slot, text FROM catalog_page_texts WHERE page_id = @id ORDER BY slot", new { id = page.Item1 }));
            Assert.Equal(new[] { ("Wired UI", 8), ("Cinematic Wired", 9), ("Extras", 10) }, connection.Query<(string, int)>(
                "SELECT s.caption, s.position FROM catalog_pages s JOIN catalog_pages c ON c.parent_id = s.parent_id " +
                "WHERE c.id = @id AND s.position BETWEEN 8 AND 10 ORDER BY s.position", new { id = page.Item1 }));

            var added = mode == "NORMAL" ? NewAdditions : NewAdditions.Except(TraxPacks).ToArray();
            Assert.Equal(CinematicPage, Page(connection, mode, "wired_cine"));
            Assert.Equal(added, Page(connection, mode, "wired_new").Take(added.Length));
            Assert.Equal(35652, After(Page(connection, mode, "wired_effects"), 9116));
            Assert.Equal(35655, After(Page(connection, mode, "wired_effects"), 28197));
            Assert.Equal(35651, After(Page(connection, mode, "wired_effects"), 35655));
            Assert.Equal(35632, After(Page(connection, mode, "configitems"), 35246));
            Assert.Equal(35631, Page(connection, mode, "configitems")[^1]);
        }

        Assert.Equal([35253, .. TraxPacks], Page(connection, "NORMAL", "wired_extras")[^3..]);
        Assert.Equal(HabboPlaces().Order(), connection.Query<(int, string, string)>(
            "SELECT po.offer_id, p.catalog_mode, p.link FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id WHERE po.offer_id IN @ids",
            new { ids = CinematicOffers.Concat(OtherOffers).Select(offer => offer.Id) }).Order());
    }

    // Every page Habbo lists each new offer on.
    private static IEnumerable<(int Offer, string Mode, string Link)> HabboPlaces()
    {
        foreach (var mode in new[] { "NORMAL", "BUILDERS_CLUB" }) {
            foreach (var offer in CinematicPage) {
                yield return (offer, mode, "wired_cine");
                yield return (offer, mode, "wired_new");
            }

            yield return (35652, mode, "wired_new");
            yield return (35652, mode, "wired_effects");
            yield return (35655, mode, "wired_effects");
            yield return (35631, mode, "wired_new");
            yield return (35631, mode, "configitems");
        }

        foreach (var pack in TraxPacks) {
            yield return (pack, "NORMAL", "wired_new");
            yield return (pack, "NORMAL", "wired_extras");
        }
    }

    private static int After(int[] page, int offer) => page[Array.IndexOf(page, offer) + 1];

    private static int[] Page(MySqlConnection connection, string mode, string link) => connection.Query<int>(
        "SELECT po.offer_id FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id WHERE p.catalog_mode = @mode AND p.link = @link " +
        "ORDER BY po.position, po.offer_id", new { mode, link }).ToArray();

    private static string Snapshot(MySqlConnection connection) => string.Join("\n", Tables.SelectMany(table => connection.Query($"SELECT * FROM {table} ORDER BY 1, 2")
        .Select(row => string.Join("|", ((IDictionary<string, object?>)row).Values)).Prepend(table)));

    // The catalogue as migration 196 left it, with a few of the older offers.
    private static readonly string Catalogue = """
        INSERT INTO catalog_pages (id, parent_id, caption, position, link, catalog_mode) VALUES
            (1, NULL, 'Wired', 10, 'wired2', 'NORMAL'), (2, NULL, 'Wired', 7, 'wired2', 'BUILDERS_CLUB');
        INSERT INTO catalog_pages (id, parent_id, caption, position, link, catalog_mode) VALUES
            (10, 1, 'New Additions', 0, 'wired_new', 'NORMAL'), (11, 1, 'Wired UI', 8, 'wired_ui', 'NORMAL'), (12, 1, 'Wired Effects', 2, 'wired_effects', 'NORMAL'),
            (13, NULL, 'Configuration Items', 2, 'configitems', 'NORMAL'), (14, 1, 'Extras', 9, 'wired_extras', 'NORMAL'),
            (15, 1, 'Wired Archive', 10, 'wired_archive', 'NORMAL'),
            (20, 2, 'New Additions', 0, 'wired_new', 'BUILDERS_CLUB'), (21, 2, 'Wired UI', 8, 'wired_ui', 'BUILDERS_CLUB'),
            (22, 2, 'Wired Effects', 2, 'wired_effects', 'BUILDERS_CLUB'), (23, NULL, 'Configuration Items', 2, 'configitems', 'BUILDERS_CLUB'),
            (24, 2, 'Extras', 9, 'wired_extras', 'BUILDERS_CLUB');
        INSERT INTO furniture (id, item_name, sprite_id, interaction_type) VALUES (5000, 'wf_ui_cutscene_options', 19690, 'wired_ui');
        INSERT INTO catalog_offers (id, localization_key, cost_credits) VALUES
            (35669, 'wf_ui_keyboard', 8), (35672, 'wf_xtra_context_menu_item', 8), (35663, 'wf_trg_click_context_menu', 7), (35651, 'wf_act_pet_move', 8),
            (35632, 'conf_pet_movement_disable', 5), (35666, 'wf_trg_ui_input', 4), (35665, 'wf_trg_ui_closed', 4), (35659, 'wf_cnd_ui_is_open', 4),
            (35660, 'wf_cnd_ui_not_open', 4), (35650, 'wf_act_open_ui', 6), (35645, 'wf_act_close_ui', 6), (35670, 'wf_ui_notification', 4),
            (35671, 'wf_ui_warning', 4), (35667, 'wf_ui_confirmation', 4), (35257, 'wf_trg_room_initializes', 5), (9120, 'wf_act_toggle_state', 4),
            (9116, 'wf_act_show_message', 4), (13132, 'wf_act_toggle_to_rnd', 7), (28197, 'wf_act_unfreeze', 7), (34242, 'wf_act_click_conf', 8),
            (28805, 'conf_queue_speed', 7), (28804, 'conf_wired_disable', 7), (35246, 'conf_chooser_disable', 5),
            (28113, 'wf_antenna2', 3), (35253, 'wf_label', 3);
        INSERT INTO furniture (item_name, sprite_id, interaction_type)
        SELECT localization_key, id, 'default' FROM catalog_offers
        WHERE id IN (35632, 35645, 35650, 35651, 35659, 35660, 35665, 35666, 35667, 35669, 35670, 35671);
        INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id, amount, extra_param)
        SELECT sprite_id, 0, 'furni', id, 1, '' FROM furniture WHERE interaction_type = 'default';
        INSERT INTO catalog_page_offers (page_id, offer_id, position)
        SELECT p.id, v.offer_id, v.position FROM catalog_pages p JOIN (
            SELECT 'wired_new' AS link, 35672 AS offer_id, 0 AS position UNION ALL SELECT 'wired_new', 35663, 1 UNION ALL SELECT 'wired_new', 35651, 2
            UNION ALL SELECT 'wired_new', 35632, 3 UNION ALL SELECT 'wired_new', 35257, 4
            UNION ALL SELECT 'wired_effects', 9120, 0 UNION ALL SELECT 'wired_effects', 9116, 1 UNION ALL SELECT 'wired_effects', 13132, 2
            UNION ALL SELECT 'wired_effects', 28197, 3 UNION ALL SELECT 'wired_effects', 34242, 4
            UNION ALL SELECT 'configitems', 28805, 0 UNION ALL SELECT 'configitems', 28804, 1 UNION ALL SELECT 'configitems', 35246, 2
            UNION ALL SELECT 'wired_extras', 28113, 0 UNION ALL SELECT 'wired_extras', 35253, 1) v ON v.link = p.link;

        """;

    [RoomComponentDatabaseFact]
    public void AHotelThatHasTheClassnameOrTheSpriteKeepsItsOwnRow()
    {
        WithFurniture(connection =>
        {
            Assert.Equal("Old Speech", connection.ExecuteScalar<string>("SELECT public_name FROM furniture WHERE item_name = 'wf_act_cine_speech'"));
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM furniture WHERE item_name = 'sound_set_81'"));
            Assert.Equal(1, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM furniture WHERE item_name = 'wf_act_cine_speech'"));
        }, """
           INSERT INTO furniture (item_name, public_name, sprite_id, interaction_type, has_furnidata, stack_height, height) VALUES
               ('wf_act_cine_speech', 'Old Speech', 19664, 'wired_effect', 1, 0.65, 0.65),
               ('custom_pack', 'Custom', 19656, 'default', 1, 0.2, 0.2);
           """);
    }

    [Fact]
    public void FreshInstallHasEveryRowOfTheMigration()
    {
        var fresh = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));

        Assert.All(Expected, row => Assert.Contains($",'{row.Item1}','{row.Item3}','s',", fresh));
    }

    private static (string, int, string, string, string?, int, int, int, double, string, string)[] Furni(MySqlConnection connection) =>
        connection.Query<(string, int, string, string, string?, int, int, int, double, string, string)>(
            "SELECT item_name, sprite_id, public_name, interaction_type, custom_params, special_type, can_stand_on, is_walkable, height, furni_line, " +
            "category FROM furniture WHERE has_furnidata = 1 ORDER BY item_name").ToArray();

    private static void WithFurniture(Action<MySqlConnection> body, string? before = null, bool migrate = true)
    {
        var server = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "cinematic_204_" + Guid.NewGuid().ToString("N");

        using (var setup = new MySqlConnection(server)) {
            setup.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        }

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(server) { Database = schema }.ConnectionString);
            connection.Open();
            var fresh = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));

            connection.Execute("SET FOREIGN_KEY_CHECKS = 0");

            foreach (var table in Tables) {
                connection.Execute(Table(fresh, table));
            }

            if (before != null) {
                connection.Execute(before);
            }

            connection.Execute("SET FOREIGN_KEY_CHECKS = 1");

            if (migrate) {
                connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));
            }

            body(connection);
        }
        finally {
            using var cleanup = new MySqlConnection(server);
            cleanup.Execute($"DROP DATABASE `{schema}`");
        }
    }

    private static readonly string[] Tables =
        ["furniture", "catalog_pages", "catalog_page_images", "catalog_page_texts", "catalog_offers", "catalog_offer_products", "catalog_page_offers"];

    // The rows a new hotel gets for these tables.
    private static string FreshRows()
    {
        var dump = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));

        return "SET SESSION sql_mode = 'NO_AUTO_VALUE_ON_ZERO';\n" + string.Join("\n", Tables.SelectMany(table => Regex.Matches(dump, $@"^INSERT INTO `{table}` VALUES\n.*?;$", RegexOptions.Multiline | RegexOptions.Singleline))
            .Select(match => match.Value));
    }

    private static string Table(string dump, string table)
    {
        var start = dump.IndexOf($"CREATE TABLE `{table}` (", StringComparison.Ordinal);
        var end = dump.IndexOf(';', dump.IndexOf("ENGINE=", start, StringComparison.Ordinal));

        return dump[start..(end + 1)];
    }
}
