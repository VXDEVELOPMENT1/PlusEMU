using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;
using Plus.HabboHotel.Catalog;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms.Chat.Commands;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Authentication;
using Plus.HabboHotel.Users.Grants;
using Plus.HabboHotel.Users.Inventory.Furniture;
using Xunit;

namespace Plus.Tests;

/// <summary>Self donation over the real schema, roles, grant service and staff log; only furni definitions and the catalog are faked.</summary>
[Collection("RconGrantDatabase")]
public sealed class SelfDonationDatabaseTests : IDisposable
{
    private const string Migration = "Database/Migrations/200_SelfDonationPermission.sql";
    private const int Staff = 963001, Player = 963002;
    private const uint Chair = 963201, Poster = 963202, Rare = 963203, Collector = 963204;
    private const int ChairSprite = 9632, PosterSprite = 9633, RareSprite = 9634, CollectorSprite = 9635;
    private readonly HabbiconDatabaseTests.TestDatabase _database;
    private readonly Dictionary<uint, ItemDefinition> _definitions;
    private readonly AccessControl _access;

    public SelfDonationDatabaseTests()
    {
        var connection = Environment.GetEnvironmentVariable(RconGrantDatabaseFactAttribute.Variable);

        if (connection == null) {
            _database = null!;
            _definitions = null!;
            _access = null!;

            return;
        }

        if (!new MySqlConnectionStringBuilder(connection).Database.StartsWith("task_rcon_grants_tests_", StringComparison.Ordinal)) {
            throw new InvalidOperationException("Disposable database required.");
        }

        _database = new(connection);
        _definitions = new Dictionary<uint, ItemDefinition>
        {
            [Chair] = Definition(Chair, "donation_chair", ChairSprite, ItemType.Floor),
            [Poster] = Definition(Poster, "poster", PosterSprite, ItemType.Wall),
            [Rare] = Definition(Rare, "donation_rare_ltd", RareSprite, ItemType.Floor),
            [Collector] = Definition(Collector, "donation_collector", CollectorSprite, ItemType.Floor)
        };
        Clean();
        Sql(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));
        Sql("INSERT INTO users (id, username, auth_ticket, credits) VALUES (963001, 'donation_staff', '', 0), (963002, 'donation_player', '', 0); " +
            "INSERT INTO furniture (id, item_name) VALUES (963201, 'donation_chair'), (963202, 'poster_donation'), (963203, 'donation_rare_ltd'), (963204, 'donation_collector'); " +
            "INSERT INTO user_roles (user_id, role_id) SELECT 963001, id FROM roles WHERE security_level = 7 ORDER BY id LIMIT 1; " +
            "INSERT INTO user_roles (user_id, role_id) SELECT 963002, id FROM roles WHERE slug = 'default'");
        _access = new AccessControl(_database, new GameClientManager(null!, null!), NullLogger<AccessControl>.Instance, TimeProvider.System);
        _access.Init();
    }

    [RconGrantDatabaseFact]
    public async Task APlayerIsNotAllowedAndNothingIsCreated()
    {
        Assert.Equal(SelfDonationResult.NotAllowed, await Donate(Player, false, ChairSprite, "", 5));

        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM items WHERE user_id = 963002"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM logs_client_staff WHERE user_id = 963002"));
    }

    [RconGrantDatabaseFact]
    public async Task ASecurityLevelSevenRoleGetsTheFurniAndOneStaffLogEntry()
    {
        Assert.Equal(SelfDonationResult.Success, await Donate(Staff, false, ChairSprite, "", 5));

        Assert.Equal(5, Scalar("SELECT COUNT(*) FROM items WHERE user_id = 963001 AND base_item = 963201 AND room_id = 0"));
        var data = Assert.Single(Query("SELECT data_string FROM logs_client_staff WHERE user_id = 963001 AND `timestamp` IS NOT NULL"));
        Assert.Contains("donation_chair", data);
        Assert.Contains("5", data);
    }

    [RconGrantDatabaseFact]
    public async Task APosterIsStoredWithItsPosterId()
    {
        Assert.Equal(SelfDonationResult.Success, await Donate(Staff, true, PosterSprite, "12", 3));

        Assert.Equal(["12", "12", "12"], Query("SELECT extra_data FROM items WHERE user_id = 963001 AND base_item = 963202"));
    }

    [RconGrantDatabaseFact]
    public async Task BadAmountsUnknownFurniAndLimitedEditionsCreateNothing()
    {
        foreach (var amount in new[] { 0, -1, 501 }) {
            Assert.Equal(SelfDonationResult.Failed, await Donate(Staff, false, ChairSprite, "", amount));
        }

        Assert.Equal(SelfDonationResult.Failed, await Donate(Staff, false, 1, "", 1));
        Assert.Equal(SelfDonationResult.Failed, await Donate(Staff, false, RareSprite, "", 1));
        Assert.Equal(SelfDonationResult.Failed, await Donate(Staff, true, PosterSprite, "1');--", 1));

        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM items WHERE user_id = 963001"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM logs_client_staff WHERE user_id = 963001"));
    }

    [RconGrantDatabaseFact]
    public async Task FurniWithALimitedItemInTheHotelCreatesNothing()
    {
        Sql("INSERT INTO items (user_id, room_id, base_item, extra_data, limited_number, limited_stack) VALUES " +
            "(963002, 0, 963204, '', 1, 10), (963002, 0, 963201, '', 0, 0)");

        Assert.Equal(SelfDonationResult.Failed, await Donate(Staff, false, CollectorSprite, "", 1));

        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM items WHERE user_id = 963001"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM logs_client_staff WHERE user_id = 963001"));

        Assert.Equal(SelfDonationResult.Success, await Donate(Staff, false, ChairSprite, "", 1));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM items WHERE user_id = 963001 AND base_item = 963201"));
    }

    [SchemaMigrationDatabaseFact]
    public void TheMigrationGrantsThePermissionOnlyToSecurityLevelSevenRoles()
    {
        InScratchSchema(connection =>
        {
            connection.Execute("""
                CREATE TABLE acl_permissions (`key` VARCHAR(191) NOT NULL PRIMARY KEY, category VARCHAR(64) NOT NULL, description VARCHAR(255) NOT NULL,
                    is_orphan TINYINT(1) NOT NULL DEFAULT 0) ENGINE=InnoDB;
                CREATE TABLE roles (id INT NOT NULL PRIMARY KEY, slug VARCHAR(100) NOT NULL, security_level INT NOT NULL) ENGINE=InnoDB;
                CREATE TABLE role_permissions (role_id INT NOT NULL, permission_key VARCHAR(191) NOT NULL, PRIMARY KEY (role_id, permission_key)) ENGINE=InnoDB;
                INSERT INTO roles VALUES (1, 'default', 0), (2, 'vip', 1), (3, 'moderator', 3), (4, 'admin', 5), (5, 'manager', 6), (6, 'developer', 7), (7, 'owner', 7);
                """);
            var sql = File.ReadAllText(HabbiconPacketTests.Repo(Migration));

            connection.Execute(sql);
            connection.Execute(sql);

            Assert.Equal([6, 7], connection.Query<int>("SELECT role_id FROM role_permissions WHERE permission_key = 'catalog.self_donation' ORDER BY role_id"));
            Assert.Equal(1, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM acl_permissions WHERE `key` = 'catalog.self_donation'"));
        });
    }

    [SchemaMigrationDatabaseFact]
    public void AFreshInstallGivesThePermissionOnlyToSecurityLevelSevenRoles()
    {
        InScratchSchema(connection =>
        {
            var install = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));
            connection.Execute("SET FOREIGN_KEY_CHECKS = 0");

            foreach (var table in new[] { "acl_permissions", "roles", "role_permissions", "user_permissions" }) {
                connection.Execute(Statement(install, $"CREATE TABLE `{table}` ("));

                if (install.Contains($"INSERT INTO `{table}` VALUES", StringComparison.Ordinal)) {
                    connection.Execute(Statement(install, $"INSERT INTO `{table}` VALUES"));
                }
            }

            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(Migration)));

            var holders = connection.Query<int>("SELECT role_id FROM role_permissions WHERE permission_key = 'catalog.self_donation' ORDER BY role_id").ToList();
            Assert.NotEmpty(holders);
            Assert.Equal(connection.Query<int>("SELECT id FROM roles WHERE security_level = 7 ORDER BY id"), holders);
            Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM user_permissions WHERE permission_key = 'catalog.self_donation'"));
        });
    }

    private static string Statement(string sql, string head)
    {
        var start = sql.IndexOf(head, StringComparison.Ordinal);

        return sql[start..(sql.IndexOf(";\n", start, StringComparison.Ordinal) + 1)];
    }

    public void Dispose()
    {
        if (_database != null) {
            _access.Dispose();
            Clean();
        }
    }

    private Task<SelfDonationResult> Donate(int userId, bool isWallItem, int spriteId, string posterId, int amount)
    {
        var habbo = new Habbo { Id = userId, Username = userId == Staff ? "donation_staff" : "donation_player", MachineId = "machine", Access = _access.Resolve(userId) };
        var client = HabbiconTestSupport.Client(habbo).Client;
        var items = CatalogSnapshotTestSupport.Proxy<IItemDataManager>((name, _) => name == "get_Items" ? _definitions : throw new InvalidOperationException(name));
        var grantAccess = CatalogSnapshotTestSupport.Proxy<IAccessControl>((name, _) => throw new InvalidOperationException(name));
        var grants = new UserGrantService(new UserGrantStore(_database), new AccountSessionGate(TimeSpan.FromSeconds(20)), new GameClientManager(null!, null!),
            items, grantAccess, TestRoomSettings.Empty, new ItemFactory(_database));
        var pages = new List<CatalogPage>
        {
            new()
            {
                Offers =
                {
                    [1] = new CatalogOffer { Id = 1, LimitedStack = 5, Products = [new CatalogProduct { Type = CatalogProductType.Furni, Definition = _definitions[Rare] }] }
                }
            }
        };
        var catalog = CatalogSnapshotTestSupport.Proxy<ICatalogManager>((name, _) => name == "get_Pages" ? pages : throw new InvalidOperationException(name));
        var commands = new CommandManager([], null!, _database, TimeProvider.System, NullLogger<CommandManager>.Instance);

        return new SelfDonationService(grants, items, catalog, commands, new SelfDonationStore(_database)).Donate(client, isWallItem, spriteId, posterId, amount);
    }

    private static ItemDefinition Definition(uint id, string name, int sprite, ItemType type) => new()
    {
        Id = id,
        ItemName = name,
        SpriteId = sprite,
        Type = type,
        ProductType = type == ItemType.Wall ? "i" : "s",
        AllowGift = true,
        InteractionType = InteractionType.None
    };

    private static void InScratchSchema(Action<MySqlConnection> run)
    {
        var server = Environment.GetEnvironmentVariable(SchemaMigrationDatabaseFactAttribute.Variable)!;
        using var admin = new MySqlConnection(server);
        admin.Open();
        var schema = "self_donation_" + Guid.NewGuid().ToString("N")[..12];
        admin.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(server) { Database = schema }.ConnectionString);
            connection.Open();
            run(connection);
        }
        finally {
            admin.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }

    private void Clean() => Sql("DELETE FROM items WHERE user_id IN (963001, 963002); DELETE FROM logs_client_staff WHERE user_id IN (963001, 963002); " +
        "DELETE FROM user_roles WHERE user_id IN (963001, 963002); DELETE FROM furniture WHERE id IN (963201, 963202, 963203, 963204); " +
        "DELETE FROM users WHERE id IN (963001, 963002)");

    private void Sql(string sql)
    {
        using var connection = _database.Connection();
        connection.Execute(sql);
    }

    private int Scalar(string sql)
    {
        using var connection = _database.Connection();

        return connection.QuerySingle<int>(sql);
    }

    private List<string> Query(string sql)
    {
        using var connection = _database.Connection();

        return connection.Query<string>(sql).ToList();
    }
}
