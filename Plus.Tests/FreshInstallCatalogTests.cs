using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;
using Plus.Database;
using Plus.Database.Migrator;
using Xunit;

namespace Plus.Tests;

/// <summary>
/// A new hotel and an upgraded hotel get the same catalogue, in Habbo's order. Migration 206 repairs the order on hotels whose first start
/// ran older migrations over a newer FreshInstall.sql. Migration 207 gives six credit furni their value.
/// </summary>
public sealed class FreshInstallCatalogTests
{
    private const int OrderMigration = 206;
    private const int ContextMenuItem = 35672;
    private const int GroupMembershipTrigger = 1900000391;

    private static readonly int[] TraxPacks = [35633, 35634];
    private static readonly int[] PetOffers = [35651, 35632];
    private static readonly int[] ContextMenuOffers = [ContextMenuItem, 35663];
    private static readonly int[] WiredUiOffers = [35666, 35665, 35659, 35660, 35650, 35645, 35670, 35671, 35667];
    private static readonly int[] CinematicOffers =
        [35638, 35643, 35641, 35640, 35644, 35639, 35635, 35636, 35642, 35637, 35656, 35657, 35662, 35668, 35655];
    private static readonly int[] MessageOffers = [35254, 35256, 35250, 35255, 35249, 35261];

    // Sold in the normal catalogue only: the Web API box and its deal.
    private static readonly int[] WebApiOffers = [1900000350, 35273];

    // Habbo took the message and the October offers off New Additions.
    private static readonly int[] OctoberOffers =
        [35257, 35252, 35251, 35264, 35262, 35259, .. WebApiOffers, 35246, 35263, 35253, 34996, 34999, 35000, 34997, 34998, 34995];

    // The pages as Habbo lists them.
    private static readonly int[] NewAdditions = [35652, .. TraxPacks, .. CinematicOffers, 35631, 35669, .. ContextMenuOffers, .. PetOffers, .. WiredUiOffers];
    private static readonly int[] WiredTriggers =
    [
        9138, 9113, 9110, 9103, 28109, 9118, 29886, 28107, 31820, 28808, 9106, 28195, 12506, 27634, 35663, 12514, 28108, 26581, 9115, 9137, 9108, 35257,
        35256, 35255
    ];
    private static readonly int[] WiredAddOns = [28116, 28114, 28104, 28106, 28198, 29906, 34243, 34244, 9104, 9105, 26129, 29899, 33989, ContextMenuItem];
    private static readonly int[] ConfigurationItems = [28803, 29681, 28805, 28806, 35246, 35632, 28804, 35631];
    private static readonly int[] DucketFurni = [35029, 35027, 35028, 35026, 35444, 35443, 35451, 35450];
    private static readonly int[] DucketDiamonds = [35300, 35301, 35302, 35303, 35513, 35510, 35512, 35511];
    private static readonly string[] ClubPages = ["hc_membership", "builders_club_frontpage", "loyalty_bc", "builders_upgrades", "bchc_boxes"];
    private static readonly string[] HotNowPages = ["xmas26themepark", "xmas26furni", "xmas26sc", "xmas16old", "hween26sc"];

    private enum FreshRelease
    {
        // v1.10.0 and v1.10.1 have the context menu offers but not the pet offers.
        ContextMenu,
        // v1.11.0 to v1.14.0 have both.
        PetMovement
    }

    [SchemaMigrationDatabaseFact]
    public async Task ANewHotelHasTheCatalogueOfAnUpgradedHotel()
    {
        await WithNewHotel(async hotel =>
        {
            Assert.Empty(hotel.Applied());
            AssertHabboOrder(hotel);
            var fresh = hotel.Places();

            hotel.RestoreUpgradedOrder();
            hotel.RemoveOffers([.. ContextMenuOffers, .. PetOffers, .. WiredUiOffers, 35669, .. CinematicOffers, 35652, .. TraxPacks, 35631],
                "wired_ui", "wired_cine");
            hotel.ForgetMigrationsFrom(193);
            Assert.NotEqual(fresh, hotel.Places());
            await hotel.Start();

            Assert.Equal(fresh, hotel.Places());
            hotel.ForgetMigrationsFrom(OrderMigration);
            await hotel.Start();
            Assert.Equal(fresh, hotel.Places());
        });
    }

    [SchemaMigrationDatabaseFact]
    public Task AHotelInstalledFreshWithTheContextMenuOffersGetsTheRightOrder() => AMixedHotelGetsTheRightOrder(FreshRelease.ContextMenu);

    [SchemaMigrationDatabaseFact]
    public Task AHotelInstalledFreshWithThePetOffersGetsTheRightOrder() => AMixedHotelGetsTheRightOrder(FreshRelease.PetMovement);

    private static async Task AMixedHotelGetsTheRightOrder(FreshRelease release)
    {
        await WithNewHotel(async hotel =>
        {
            var fresh = hotel.Places();

            await hotel.InstallFreshLike(release);
            Assert.NotEmpty(hotel.SharedPositions());
            Assert.Equal(["hween26sc", "xmas26themepark", "xmas26furni", "xmas26sc", "xmas16old"], hotel.Children("NORMAL", "2020_hotnow", HotNowPages));
            await hotel.Start();

            AssertHabboOrder(hotel);
            Assert.Equal(fresh, hotel.Places());
        });
    }

    [SchemaMigrationDatabaseFact]
    public async Task AHotelsOwnOfferAndPageKeepTheirPlaces()
    {
        await WithNewHotel(async hotel =>
        {
            await hotel.InstallFreshLike(FreshRelease.PetMovement);
            hotel.Execute("INSERT INTO catalog_offers (id, localization_key, cost_credits) VALUES (2100000077, 'own_first', 1), (2100000078, 'own_last', 1); " +
                          "INSERT INTO catalog_page_offers (page_id, offer_id, position) SELECT id, 2100000077, -1 FROM catalog_pages WHERE link IN ('wired_new', 'wired_triggers'); " +
                          "INSERT INTO catalog_page_offers (page_id, offer_id, position) SELECT id, 2100000078, 99 FROM catalog_pages WHERE link IN ('wired_new', 'wired_triggers'); " +
                          "INSERT INTO catalog_pages (parent_id, caption, position, link, layout, catalog_mode) " +
                          "SELECT id, 'Own', -1, 'own_page', 'default_3x3', 'NORMAL' FROM catalog_pages WHERE link = '2020_hotnow' AND catalog_mode = 'NORMAL'");

            await hotel.Start();

            Assert.Equal([2100000077, .. NewAdditions, 2100000078], hotel.Page("NORMAL", "wired_new"));
            Assert.Equal([2100000077, .. WiredTriggers, GroupMembershipTrigger, 2100000078], hotel.Page("NORMAL", "wired_triggers"));
            Assert.Equal(["own_page", .. HotNowPages], hotel.Children("NORMAL", "2020_hotnow", ["own_page", .. HotNowPages]));
            Assert.Empty(hotel.SharedPositions());
        });
    }

    [SchemaMigrationDatabaseFact]
    public async Task WhatTheHotelOrderedItselfStaysTheSame()
    {
        await WithNewHotel(async hotel =>
        {
            await hotel.InstallFreshLike(FreshRelease.PetMovement);
            hotel.Execute("UPDATE catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id SET po.position = -1 " +
                          "WHERE (p.link, po.offer_id) IN (('wired_new', 35253), ('wired_triggers', 9115), ('configitems', 28804)); " +
                          "UPDATE catalog_pages SET position = -1 WHERE link = 'xmas16old'; " +
                          "DELETE po FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id WHERE p.link = 'wired_extras' AND po.offer_id = 35254");
            string[] changed = ["|wired_new|", "|wired_triggers|", "|configitems|", "|2020_hotnow|", "|wired_extras|"];
            var own = hotel.Places().Where(place => changed.Any(place.Contains)).ToArray();

            await hotel.Start();

            Assert.Equal(own, hotel.Places().Where(place => changed.Any(place.Contains)));
        });
    }

    [SchemaMigrationDatabaseFact]
    public async Task AnOfferThatAPlayerCannotFindElsewhereStaysOnNewAdditions()
    {
        await WithUpgradedHotel(async hotel =>
        {
            hotel.Execute("UPDATE catalog_pages SET visible = 0 WHERE link IN ('wired_extras', 'wired_variables_parent'); " +
                          "UPDATE catalog_pages SET enabled = 0 WHERE link = 'configitems'; " +
                          "UPDATE catalog_pages SET required_club_level = 1 WHERE link = 'wired_triggers'; " +
                          "DELETE po FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id WHERE p.link = 'wired_effects' AND po.offer_id = 35249");

            await hotel.Start();

            // Only Wired Effects and Leaderboards are still open.
            int[] sold = [35250, 35252, 35251, 35263];
            Assert.Equal([.. NewAdditions, .. MessageOffers.Concat(OctoberOffers).Except(sold)], hotel.Page("NORMAL", "wired_new"));
        });
    }

    [SchemaMigrationDatabaseFact]
    public async Task AnOfferThatIsOnlyOnAStaffPageElsewhereStaysOnNewAdditions()
    {
        await WithUpgradedHotel(async hotel =>
        {
            hotel.Execute("UPDATE catalog_pages SET required_permission = 'catalog.pages.administrator' WHERE link IN ('wired_extras', 'wired_variables_parent')");

            await hotel.Start();

            // Wired Extras is a staff page itself, the variable pages are below one.
            Assert.Equal([.. NewAdditions, 35254, 35261, 35264, 35262, 35259, .. WebApiOffers, 35253, 34996, 34999, 35000, 34997, 34998, 34995],
                hotel.Page("NORMAL", "wired_new"));
        });
    }

    [SchemaMigrationDatabaseFact]
    public async Task ANewAdditionsPageTheHotelTrimmedStaysTheSame()
    {
        await WithUpgradedHotel(async hotel =>
        {
            hotel.Execute("DELETE po FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id " +
                          "WHERE p.link = 'wired_new' AND p.catalog_mode = 'NORMAL' AND po.offer_id = 35253");
            var own = hotel.Page("NORMAL", "wired_new");

            await hotel.Start();

            Assert.Equal(own, hotel.Page("NORMAL", "wired_new"));
            Assert.Equal(NewAdditions.Except(TraxPacks), hotel.Page("BUILDERS_CLUB", "wired_new"));
        });
    }

    [SchemaMigrationDatabaseFact]
    public async Task AContextMenuItemThatTheHotelTookOffSaleStaysOffSale()
    {
        await WithUpgradedHotel(async hotel =>
        {
            hotel.Execute("DELETE po FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id WHERE p.catalog_mode = 'NORMAL' AND po.offer_id = 35672");

            await hotel.Start();

            Assert.Equal(WiredAddOns[..^1], hotel.Page("NORMAL", "wired_addons"));
            Assert.Equal(WiredAddOns, hotel.Page("BUILDERS_CLUB", "wired_addons"));
        });
    }

    [SchemaMigrationDatabaseFact]
    public async Task CreditFurniGetTheirValueUnlessTheHotelSellsThemForLess()
    {
        await WithNewHotel(async hotel =>
        {
            Assert.Equal([("CF_250_butterfly", 250), ("CF_250_gradedcard", 250), ("CF_350_bottlecooler", 350), ("CF_350_gun", 350),
                ("CF_500_grandfatherclock", 500), ("CF_750_liquidgold", 750)], hotel.CreditFurni());
            hotel.Execute("UPDATE furniture SET behaviour_data = IF(item_name = 'CF_350_gun', 5, 0) " +
                          "WHERE item_name IN ('CF_250_butterfly', 'CF_250_gradedcard', 'CF_350_bottlecooler', 'CF_350_gun', 'CF_500_grandfatherclock', 'CF_750_liquidgold'); " +
                          "INSERT INTO catalog_offers (id, localization_key, cost_credits) VALUES (2100000077, 'cheap', 499), (2100000078, 'two', 499), (2100000079, 'fair', 750); " +
                          "INSERT INTO catalog_offer_products (offer_id, position, product_type, furniture_id, amount, extra_param) " +
                          "SELECT 2100000077, 0, 'furni', id, 1, '' FROM furniture WHERE item_name = 'CF_500_grandfatherclock' " +
                          "UNION ALL SELECT 2100000078, 0, 'furni', id, 2, '' FROM furniture WHERE item_name = 'CF_250_gradedcard' " +
                          "UNION ALL SELECT 2100000079, 0, 'furni', id, 1, '' FROM furniture WHERE item_name = 'CF_750_liquidgold'; " +
                          "INSERT INTO catalog_page_offers (page_id, offer_id, position) SELECT p.id, o.id, 99 FROM catalog_pages p JOIN catalog_offers o " +
                          "WHERE p.link = 'credit_exchange' AND p.catalog_mode = 'NORMAL' AND o.id BETWEEN 2100000077 AND 2100000079");
            hotel.ForgetMigrationsFrom(OrderMigration);

            await hotel.Start();

            Assert.Equal([("CF_250_butterfly", 250), ("CF_250_gradedcard", 0), ("CF_350_bottlecooler", 350), ("CF_350_gun", 5),
                ("CF_500_grandfatherclock", 0), ("CF_750_liquidgold", 750)], hotel.CreditFurni());
        });
    }

    private static void AssertHabboOrder(Hotel hotel)
    {
        Assert.Empty(hotel.SharedPositions());
        Assert.Equal(NewAdditions, hotel.Page("NORMAL", "wired_new"));
        Assert.Equal(NewAdditions.Except(TraxPacks), hotel.Page("BUILDERS_CLUB", "wired_new"));

        foreach (var mode in new[] { "NORMAL", "BUILDERS_CLUB" }) {
            Assert.Equal([.. WiredTriggers, GroupMembershipTrigger], hotel.Page(mode, "wired_triggers"));
            Assert.Equal(WiredAddOns, hotel.Page(mode, "wired_addons"));
            Assert.Equal(ConfigurationItems, hotel.Page(mode, "configitems"));
        }

        Assert.Equal(DucketFurni, hotel.Page("NORMAL", "ducket_furni").Take(DucketFurni.Length));
        Assert.Equal(DucketDiamonds, hotel.Page("NORMAL", "ducket_diamonds").Take(DucketDiamonds.Length));
        Assert.Equal(ClubPages, hotel.Children("NORMAL", "habbo_club_desktop", ClubPages));
        Assert.Equal(HotNowPages, hotel.Children("NORMAL", "2020_hotnow", HotNowPages));
        Assert.Equal(["xmas26furni", "xmas24old", "xmas16old"], hotel.Children("BUILDERS_CLUB", "2020_hotnow", ["xmas26furni", "xmas24old", "xmas16old"]));
    }

    // A hotel that has every migration before 206.
    private static Task WithUpgradedHotel(Func<Hotel, Task> body) => WithNewHotel(hotel =>
    {
        hotel.RestoreUpgradedOrder();
        hotel.ForgetMigrationsFrom(OrderMigration);

        return body(hotel);
    });

    private static async Task WithNewHotel(Func<Hotel, Task> body)
    {
        var server = new MySqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SchemaMigrationDatabaseFactAttribute.Variable)) { AllowUserVariables = true };
        var schema = "fresh_catalog_" + Guid.NewGuid().ToString("N");
        using var root = new MySqlConnection(server.ConnectionString);
        root.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");

        try {
            server.Database = schema;
            using var connection = new MySqlConnection(server.ConnectionString);
            connection.Open();
            var hotel = new Hotel(connection, server);
            await hotel.Start();
            await body(hotel);
        }
        finally {
            root.Execute($"DROP DATABASE `{schema}`");
        }
    }

    private sealed class Hotel(MySqlConnection connection, MySqlConnectionStringBuilder server)
    {
        private readonly IReadOnlyList<MigrationScript> _scripts = MigrationScripts.Load();

        public Task Start() => Start(_scripts);

        public void Execute(string sql) => connection.Execute(sql);

        public string[] Applied() => connection.Query<string>("SELECT migration FROM schema_migrations WHERE source = 'applied'").ToArray();

        public int[] Page(string mode, string link) => connection.Query<int>(
            "SELECT po.offer_id FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id WHERE p.catalog_mode = @mode AND p.link = @link " +
            "ORDER BY po.position, po.offer_id", new { mode, link }).ToArray();

        public string[] Children(string mode, string parent, string[] links) => connection.Query<string>(
            "SELECT p.link FROM catalog_pages p JOIN catalog_pages parent ON parent.id = p.parent_id " +
            "WHERE parent.catalog_mode = @mode AND parent.link = @parent AND p.link IN @links ORDER BY p.position, p.id", new { mode, parent, links }).ToArray();

        public (string, int)[] CreditFurni() => connection.Query<(string, int)>("SELECT item_name, behaviour_data FROM furniture " +
            "WHERE item_name IN ('CF_250_butterfly', 'CF_250_gradedcard', 'CF_350_bottlecooler', 'CF_350_gun', 'CF_500_grandfatherclock', 'CF_750_liquidgold') " +
            "ORDER BY item_name").ToArray();

        public string[] SharedPositions() => connection.Query<string>(
            "SELECT CONCAT_WS(' ', p.catalog_mode, p.link, po.position) FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id " +
            "LEFT JOIN catalog_pages parent ON parent.id = p.parent_id WHERE parent.link = 'wired2' OR p.link = 'configitems' " +
            "GROUP BY p.id, po.position HAVING COUNT(*) > 1").ToArray();

        // Every page and every offer with its place, without the row ids of the pages.
        public string[] Places() => connection.Query<string>(
            "SELECT CONCAT_WS('|', p.catalog_mode, COALESCE(parent.link, parent.caption), COALESCE(p.link, p.caption), p.position, po.position, o.id, o.localization_key) " +
            "FROM catalog_pages p LEFT JOIN catalog_pages parent ON parent.id = p.parent_id LEFT JOIN catalog_page_offers po ON po.page_id = p.id " +
            "LEFT JOIN catalog_offers o ON o.id = po.offer_id").Order(StringComparer.Ordinal).ToArray();

        public void ForgetMigrationsFrom(int number) => connection.Execute("DELETE FROM schema_migrations WHERE migration IN @ids",
            new { ids = _scripts.Where(script => script.Probe == null && MigrationScripts.Number(script.Id) >= number).Select(script => script.Id) });

        public void RemoveOffers(int[] offers, params string[] pages)
        {
            TakeOffPages(offers);
            connection.Execute("DELETE FROM catalog_offers WHERE id IN @offers", new { offers });

            foreach (var link in pages) {
                connection.Execute("UPDATE catalog_pages p JOIN catalog_pages gone ON gone.parent_id = p.parent_id AND gone.position < p.position " +
                                   "SET p.position = p.position - 1 WHERE gone.link = @link; DELETE FROM catalog_pages WHERE link = @link", new { link });
            }
        }

        // The order an upgraded hotel has before migration 206.
        public void RestoreUpgradedOrder()
        {
            TakeOffPage("wired_addons", ContextMenuItem);
            Order("wired_triggers", [.. WiredTriggers.Except([35663]), GroupMembershipTrigger, 35663]);
            Order("configitems", [28805, 28803, 28806, 28804, 29681, 35246, 35632, 35631]);
            Order("ducket_furni", [.. DucketFurni[4..], .. DucketFurni[..4]]);
            Order("ducket_diamonds", [.. DucketDiamonds[4..], .. DucketDiamonds[..4]]);
            OrderPages("NORMAL", "habbo_club_desktop",
                ["hc_membership", "bchc_boxes", "builders_club_frontpage", "builders_club_membership", "loyalty_bc", "builders_upgrades"]);

            foreach (var offer in MessageOffers.Concat(OctoberOffers)) {
                connection.Execute("INSERT INTO catalog_page_offers (page_id, offer_id, position) " +
                                   "SELECT p.id, @offer, (SELECT MAX(x.position) + 1 FROM catalog_page_offers x WHERE x.page_id = p.id) FROM catalog_pages p " +
                                   "WHERE p.link = 'wired_new' AND (p.catalog_mode = 'NORMAL' OR @offer NOT IN @WebApiOffers)", new { offer, WebApiOffers });
            }
        }

        // The state these releases left: their FreshInstall.sql had the newest offers but no migration list, so migrations 98 and up ran again.
        public Task InstallFreshLike(FreshRelease release)
        {
            RestoreUpgradedOrder();
            Order("ducket_furni", DucketFurni);
            Order("ducket_diamonds", DucketDiamonds);
            OrderPages("NORMAL", "2020_hotnow",
            [
                "nov26gamefurni", "nov26clothcrackb", "nov26furni", "nov26craft", "nov26crackb", "xmas12_mysterybox", "hween26sc", "xmas26themepark",
                "xmas26furni", "xmas26sc", "xmas16old"
            ]);
            OrderPages("BUILDERS_CLUB", "2020_hotnow", ["nov26gamefurni", "nov26furni", "xmas26furni", "xmas24old", "xmas16old"]);
            OrderPages("NORMAL", "2020_roombundles",
                ["anc_jungle_bundle2", "anc_jungle_bundle", "apr18army", "apr18army2", "xmas23cocoabundle", "xmas23cocoabundle2"]);
            OrderPages("NORMAL", "pets_info", ["pet_pigeon_white", "pet_pigeon_black", "pet_bunnyblack", "candyland15_obbah"]);

            RemoveOffers([.. CinematicOffers, 35652, .. TraxPacks, 35631, .. MessageOffers, .. release == FreshRelease.ContextMenu ? PetOffers : []], "wired_cine");
            TakeOffPages(PetOffers);
            var page = release == FreshRelease.ContextMenu ? [.. ContextMenuOffers, .. OctoberOffers] : (int[])[.. ContextMenuOffers, .. PetOffers, .. OctoberOffers];
            connection.Execute("DELETE po FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id WHERE p.link = 'wired_new'");
            connection.Execute("INSERT INTO catalog_page_offers (page_id, offer_id, position) SELECT p.id, @offer, @position FROM catalog_pages p " +
                               "WHERE p.link = 'wired_new' AND (p.catalog_mode = 'NORMAL' OR @offer NOT IN @WebApiOffers)",
                page.Select((offer, position) => new { offer, position, WebApiOffers }));
            ForgetMigrationsFrom(98);

            return Start(_scripts.Where(script => MigrationScripts.Number(script.Id) < OrderMigration).ToList());
        }

        // The listed offers or pages take the places they have now, in the given order.
        private void Order(string link, int[] offers)
        {
            foreach (var page in connection.Query<int>("SELECT id FROM catalog_pages WHERE link = @link", new { link }).ToArray()) {
                var positions = connection.Query<int>("SELECT position FROM catalog_page_offers WHERE page_id = @page AND offer_id IN @offers ORDER BY position", new { page, offers });
                connection.Execute("UPDATE catalog_page_offers SET position = @position WHERE page_id = @page AND offer_id = @offer",
                    positions.Zip(offers, (position, offer) => new { position, page, offer }));
            }
        }

        private void OrderPages(string mode, string parent, string[] links)
        {
            var id = connection.QuerySingle<int>("SELECT id FROM catalog_pages WHERE link = @parent AND catalog_mode = @mode", new { mode, parent });
            var positions = connection.Query<int>("SELECT position FROM catalog_pages WHERE parent_id = @id AND link IN @links ORDER BY position", new { id, links });
            connection.Execute("UPDATE catalog_pages SET position = @position WHERE parent_id = @id AND link = @link",
                positions.Zip(links, (position, link) => new { position, id, link }));
        }

        private void TakeOffPage(string link, int offer) => connection.Execute(
            "DELETE po FROM catalog_page_offers po JOIN catalog_pages p ON p.id = po.page_id WHERE p.link = @link AND po.offer_id = @offer", new { link, offer });

        private void TakeOffPages(int[] offers)
        {
            var pages = connection.Query<int>("SELECT DISTINCT page_id FROM catalog_page_offers WHERE offer_id IN @offers", new { offers }).ToArray();
            connection.Execute("DELETE FROM catalog_page_offers WHERE offer_id IN @offers", new { offers });
            connection.Execute("UPDATE catalog_page_offers po JOIN (SELECT page_id, offer_id, ROW_NUMBER() OVER (PARTITION BY page_id ORDER BY position) - 1 AS place " +
                               "FROM catalog_page_offers) r ON r.page_id = po.page_id AND r.offer_id = po.offer_id SET po.position = r.place WHERE po.page_id IN @pages",
                new { pages });
        }

        private async Task Start(IReadOnlyList<MigrationScript> scripts)
        {
            var configuration = new DatabaseConfiguration
            {
                Hostname = server.Server,
                Port = server.Port,
                Username = server.UserID,
                Password = server.Password,
                Name = server.Database,
                Migrations = new MigrationConfiguration { DumpCommand = string.Empty, Backup = false }
            };

            Assert.True(await new SchemaMigrator(configuration, NullLogger<SchemaMigrator>.Instance, scripts,
                () => File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"))).Run(MigrationMode.Startup));
        }
    }
}
