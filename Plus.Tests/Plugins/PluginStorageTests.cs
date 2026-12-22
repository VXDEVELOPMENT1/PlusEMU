using System.Data;
using System.Reflection;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using MySqlConnector;
using Plus.Database;
using Plus.Database.Migrator;
using Plus.Plugin.Protocol;
using Plus.Plugins;
using Plus.Plugins.Storage;
using Xunit;

namespace Plus.Tests.Plugins;

/// <summary>Plugin storage against a real MariaDB. Each test has its own schema with the plugin storage migration.</summary>
public sealed class PluginStorageTests : IDisposable
{
    private const string Shop = "shop";
    private const string Game = "game";
    private const string NoTables = "Only new tables, columns and indexes are applied.";

    private static readonly TableSchema Scores = new("scores", false,
    [
        Col("Name", ColumnType.Text, 32, key: 1), Col("Season", ColumnType.Int, key: 2), Col("Points", ColumnType.Long, index: true),
        Col("Note", ColumnType.Text, 10), Col("Ratio", ColumnType.Double), Col("Active", ColumnType.Bool), Col("At", ColumnType.Time),
        Col("Visits", ColumnType.Int),
    ]);

    private static readonly TableSchema Progress = new("progress", true,
        [Col("PlayerId", ColumnType.Int, key: 1), Col("Xp", ColumnType.Int), Col("Title", ColumnType.Text)]);

    private static readonly TableSchema Pets = new("pets", true, [Col("PlayerId", ColumnType.Int, key: 1), Col("Count", ColumnType.Int)]);

    private static readonly DateTime Epoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime When = new DateTime(2026, 12, 1, 10, 30, 15, DateTimeKind.Utc).AddTicks(1_234_560);

    private readonly string? _server = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE");
    private readonly string _schema = "plugin_storage_tests_" + Guid.NewGuid().ToString("N");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    public PluginStorageTests()
    {
        if (_server == null) {
            return;
        }

        using var server = new MySqlConnection(_server);
        server.Execute($"CREATE DATABASE `{_schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        var migration = MigrationScripts.Load(typeof(SchemaMigrator).Assembly).Single(s => s.Id == "180_PluginStorage.sql");
        using var db = Db();

        foreach (var statement in SqlScript.Split(migration.Sql)) {
            db.Execute(statement);
        }
    }

    public void Dispose()
    {
        if (_server == null) {
            return;
        }

        MySqlConnection.ClearAllPools();
        using var server = new MySqlConnection(_server);
        server.Execute($"DROP DATABASE IF EXISTS `{_schema}`");
    }

    [Fact]
    public void ATextKeyWithTheDefaultLengthIsRefused()
    {
        // 255 is the length that the plugin process sends for a text column without [MaxLength].
        var error = Assert.Throws<PluginStorageException>(() => PluginTable.Parse("proof",
            [new("names", false, [new Column("Name", ColumnType.Text, 255, 1, false), new Column("Count", ColumnType.Int, 0, 0, false)])]));

        Assert.Equal("The text column `Name` of the table `names` is a key or has an index, so it can hold at most 191 characters.", error.Message);
    }

    [Fact]
    public void AnIndexedTextColumnWithTheDefaultLengthIsRefused()
    {
        var error = Assert.Throws<PluginStorageException>(() => PluginTable.Parse("proof",
            [new("tags", false, [new Column("PlayerId", ColumnType.Int, 0, 1, false), new Column("Tag", ColumnType.Text, 255, 0, true)])]));

        Assert.Contains("at most 191 characters", error.Message);
    }

    [Fact]
    public void TwoTablesWithOneNameAndAColumnNameWithOtherLettersAreRefused()
    {
        var key = new Column("PlayerId", ColumnType.Int, 0, 1, false);

        Assert.Contains("declared twice", Assert.Throws<PluginStorageException>(() => PluginTable.Parse("proof", [new("scores", false, [key]), new("scores", false, [key])])).Message);
        Assert.Contains("1 to 48 letters", Assert.Throws<PluginStorageException>(() =>
            PluginTable.Parse("proof", [new("sizes", false, [key, new Column("Gr\u00f6\u00dfe", ColumnType.Int, 0, 0, false)])])).Message);
    }

    /// <summary>MariaDB allows 65,535 bytes for all columns of one row. A text takes 4 bytes per character and 1 or 2 bytes for its length.</summary>
    [Fact]
    public void ATableWhoseRowIsWiderThanTheDatabaseAllowsIsRefused()
    {
        // 4 + (63 * 4 + 1) + (16,000 * 4 + 2) + (318 * 4 + 2) = 65,535 bytes.
        PluginTable.Parse("proof", [Widest(318)]);

        var error = Assert.Throws<PluginStorageException>(() => PluginTable.Parse("proof", [Widest(319)]));

        Assert.Equal("A row of the table `wide` needs 65537 bytes. The database allows 65535 bytes in one row, and a text column takes 4 bytes for each character. " +
                     "Make the text columns shorter.", error.Message);
    }

    [FoundationSchemaDatabaseFact]
    public async Task DeclareCreatesTheWidestTableThatTheDatabaseAllows()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [Widest(318)]);

        await storage.QueryAsync(Shop, Upsert("wide", N(1), T(new string('a', 63)), T(new string('b', 16_000)), T(new string('c', 318))));

        Assert.Equal(1, (await storage.QueryAsync(Shop, Query("wide", TableOp.Count))).Number);
        Assert.Contains("65535 bytes in one row", await Refused(() => Storage().DeclareAsync(Game, [Widest(319)])));
    }

    private static TableSchema Widest(int note) =>
        new("wide", false, [Col("Id", ColumnType.Int, key: 1), Col("Title", ColumnType.Text, 63), Col("Body", ColumnType.Text, 16_000), Col("Note", ColumnType.Text, note)]);

    [Fact]
    public void ATimeColumnOfANewRowStartsIn1970() =>
        Assert.Equal("`First` DATETIME(6) NOT NULL DEFAULT '1970-01-01 00:00:00'", new PluginColumn("First", ColumnType.Time, 0, false).Sql);

    [FoundationSchemaDatabaseFact]
    public async Task DeclareCreatesTheTableWithItsColumnsKeyAndIndex()
    {
        await Storage().DeclareAsync(Shop, [Scores]);

        using var db = Db();
        var columns = db.Query<(string Name, string Type, string Nullable, string? Default)>(
            "SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_DEFAULT FROM information_schema.COLUMNS " +
            "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'plg_shop_scores' ORDER BY ORDINAL_POSITION").ToList();
        Assert.Equal(new[] { "Name", "Season", "Points", "Note", "Ratio", "Active", "At", "Visits" }, columns.Select(c => c.Name));
        Assert.Equal(new[] { "varchar(32)", "int(11)", "bigint(20)", "varchar(10)", "double", "tinyint(1)", "datetime(6)", "int(11)" },
            columns.Select(c => c.Type));
        Assert.All(columns, c => Assert.Equal("NO", c.Nullable));
        Assert.All(columns, c => Assert.NotNull(c.Default));

        var table = db.QuerySingle<(string Engine, string Collation)>(
            "SELECT ENGINE, TABLE_COLLATION FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'plg_shop_scores'");
        Assert.Equal("InnoDB", table.Engine);
        Assert.StartsWith("utf8mb4", table.Collation);
        Assert.Equal(new[] { "Name", "Season" }, KeyColumns(db, "plg_shop_scores"));
        Assert.True(HasIndexOn(db, "plg_shop_scores", "Points"));
    }

    [FoundationSchemaDatabaseFact]
    public async Task DeclareAgainAddsNewColumnsAndIndexesAndKeepsColumnsThatAreGone()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [new("items", false, [Col("Id", ColumnType.Int, key: 1), Col("Old", ColumnType.Int)])]);
        await storage.QueryAsync(Shop, Upsert("items", N(1), N(5)));

        await storage.DeclareAsync(Shop, [new("items", false, [Col("Id", ColumnType.Int, key: 1), Col("Tag", ColumnType.Text, 20, index: true)])]);
        await storage.QueryAsync(Shop, Upsert("items", N(2), T("blue")));

        using var db = Db();
        Assert.Equal(5, db.ExecuteScalar<int>("SELECT Old FROM plg_shop_items WHERE Id = 1"));
        Assert.Equal(0, db.ExecuteScalar<int>("SELECT Old FROM plg_shop_items WHERE Id = 2"));
        Assert.True(HasIndexOn(db, "plg_shop_items", "Tag"));
        Assert.Equal(new[] { N(1), T("") }, Single(await storage.QueryAsync(Shop, Get("items", N(1)))).Cells);
        Assert.Equal(new[] { N(2), T("blue") }, Single(await storage.QueryAsync(Shop, Where("items", "Tag", T("blue"), 10))).Cells);
    }

    [FoundationSchemaDatabaseFact]
    public async Task DeclareRefusesAChangedColumnTypeAndAppliesNothing()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [new("progress", false, [Col("Id", ColumnType.Int, key: 1), Col("Xp", ColumnType.Int)])]);

        var error = await Refused(() => storage.DeclareAsync(Shop,
        [
            new("progress", false, [Col("Id", ColumnType.Int, key: 1), Col("Xp", ColumnType.Long), Col("Extra", ColumnType.Int)]),
            new("fresh", false, [Col("Id", ColumnType.Int, key: 1)]),
        ]));

        Assert.Equal("The column `Xp` of the table `progress` changed from Int to Long. " + NoTables, error);
        using var db = Db();
        Assert.Equal(0, db.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'plg_shop_progress' AND COLUMN_NAME = 'Extra'"));
        Assert.Equal(0, db.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'plg_shop_fresh'"));
    }

    [FoundationSchemaDatabaseFact]
    public async Task DeclareRefusesAChangedTextLength()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [new("notes", false, [Col("Id", ColumnType.Int, key: 1), Col("Body", ColumnType.Text, 20)])]);

        var error = await Refused(() => storage.DeclareAsync(Shop, [new("notes", false, [Col("Id", ColumnType.Int, key: 1), Col("Body", ColumnType.Text, 30)])]));

        Assert.Contains("`Body`", error);
        Assert.Contains("`notes`", error);
        Assert.EndsWith(NoTables, error);
    }

    [FoundationSchemaDatabaseFact]
    public async Task DeclareRefusesAChangedKey()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [new("days", false, [Col("Id", ColumnType.Int, key: 1), Col("Day", ColumnType.Int)])]);

        var error = await Refused(() => storage.DeclareAsync(Shop, [new("days", false, [Col("Id", ColumnType.Int, key: 1), Col("Day", ColumnType.Int, key: 2)])]));

        Assert.Contains("key", error);
        Assert.Contains("`days`", error);
        Assert.EndsWith(NoTables, error);
        using var db = Db();
        Assert.Equal(new[] { "Id" }, KeyColumns(db, "plg_shop_days"));
    }

    [FoundationSchemaDatabaseTheory]
    [InlineData("Shop", "scores", "Id")]
    [InlineData("1shop", "scores", "Id")]
    [InlineData("shop-x", "scores", "Id")]
    [InlineData("", "scores", "Id")]
    [InlineData("shop\n", "scores", "Id")]
    [InlineData("abcdefghijklmnopqrstuvwxy", "scores", "Id")]
    [InlineData("shop", "Scores", "Id")]
    [InlineData("shop", "a b", "Id")]
    [InlineData("shop", "s`x", "Id")]
    [InlineData("shop", "abcdefghijklmnopqrstuvwxy", "Id")]
    [InlineData("shop", "scores", "1x")]
    [InlineData("shop", "scores", "x-y")]
    [InlineData("shop", "scores", "x`y")]
    [InlineData("shop", "scores", "")]
    [InlineData("shop", "scores", "Abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvw")]
    public async Task DeclareRefusesBadNames(string pluginId, string table, string column)
    {
        await Refused(() => Storage().DeclareAsync(pluginId, [new(table, false, [Col(column, ColumnType.Int, key: 1)])]));

        using var db = Db();
        Assert.Equal(0, db.ExecuteScalar<int>("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME LIKE 'plg%'"));
    }

    [FoundationSchemaDatabaseFact]
    public async Task DeclareAcceptsTheLongestNames()
    {
        var storage = Storage();
        var column = "A" + new string('b', 47);
        await storage.DeclareAsync("abcdefghijklmnopqrstuvwx", [new("abcdefghijklmnopqrstuvwx", false, [Col(column, ColumnType.Int, key: 1)])]);

        await storage.QueryAsync("abcdefghijklmnopqrstuvwx", Upsert("abcdefghijklmnopqrstuvwx", N(3)));

        Assert.Equal(1, (await storage.QueryAsync("abcdefghijklmnopqrstuvwx", new TableQuery(0, "abcdefghijklmnopqrstuvwx", TableOp.Count, "", [], 0, false, []))).Number);
    }

    public static TheoryData<string> BadDeclarations() =>
    [
        "text too long", "text key too long", "text index too long", "same column twice", "no key", "key order twice",
        "player data without PlayerId", "player data PlayerId is Long", "player data with two keys", "same table twice", "unknown type", "no columns",
    ];

    [FoundationSchemaDatabaseTheory]
    [MemberData(nameof(BadDeclarations))]
    public async Task DeclareRefusesBadColumns(string declaration)
    {
        TableSchema[] tables = declaration switch
        {
            "text too long" => [new("t", false, [Col("Id", ColumnType.Int, key: 1), Col("Body", ColumnType.Text, 16_001)])],
            "text key too long" => [new("t", false, [Col("Id", ColumnType.Text, 192, key: 1)])],
            "text index too long" => [new("t", false, [Col("Id", ColumnType.Int, key: 1), Col("Tag", ColumnType.Text, 192, index: true)])],
            "same column twice" => [new("t", false, [Col("Id", ColumnType.Int, key: 1), Col("Xp", ColumnType.Int), Col("xp", ColumnType.Int)])],
            "no key" => [new("t", false, [Col("Id", ColumnType.Int)])],
            "key order twice" => [new("t", false, [Col("Id", ColumnType.Int, key: 1), Col("Day", ColumnType.Int, key: 1)])],
            "player data without PlayerId" => [new("t", true, [Col("Id", ColumnType.Int, key: 1)])],
            "player data PlayerId is Long" => [new("t", true, [Col("PlayerId", ColumnType.Long, key: 1)])],
            "player data with two keys" => [new("t", true, [Col("PlayerId", ColumnType.Int, key: 1), Col("Day", ColumnType.Int, key: 2)])],
            "same table twice" => [new("t", false, [Col("Id", ColumnType.Int, key: 1)]), new("t", false, [Col("Id", ColumnType.Int, key: 1)])],
            "unknown type" => [new("t", false, [Col("Id", ColumnType.Int, key: 1), Col("Odd", (ColumnType)42)])],
            "no columns" => [new("t", false, [])],
            _ => throw new ArgumentOutOfRangeException(nameof(declaration)),
        };

        await Refused(() => Storage().DeclareAsync(Shop, tables));

        using var db = Db();
        Assert.Equal(0, db.ExecuteScalar<int>("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME LIKE 'plg%'"));
    }

    [FoundationSchemaDatabaseFact]
    public async Task APluginReachesOnlyTheTablesOfItsLastDeclaration()
    {
        var storage = Storage();
        await Refused(() => storage.QueryAsync(Shop, Count("scores")));

        await storage.DeclareAsync(Shop, [Scores, new("extra", false, [Col("Id", ColumnType.Int, key: 1)])]);
        Assert.Equal(0, (await storage.QueryAsync(Shop, Count("extra"))).Number);

        await storage.DeclareAsync(Shop, [Scores]);
        await Refused(() => storage.QueryAsync(Shop, Count("extra")));
        Assert.Equal(0, (await storage.QueryAsync(Shop, Count("scores"))).Number);
        await Refused(() => storage.QueryAsync(Game, Count("scores")));
    }

    [FoundationSchemaDatabaseFact]
    public async Task GetReturnsTheRowWithItsCellsInDeclaredOrder()
    {
        var storage = await Declared();
        var row = ScoreRow("ann", 1, 1L << 40, "hi \U0001F600", 2.5, true, When, -7);
        await storage.QueryAsync(Shop, Upsert(row));

        var result = await storage.QueryAsync(Shop, Get("scores", T("ann"), N(1)));

        Assert.Equal(row.Cells, Single(result).Cells);
        Assert.Empty((await storage.QueryAsync(Shop, Get("scores", T("ann"), N(2)))).Rows);
        Assert.Empty((await storage.QueryAsync(Shop, Get("scores", T("ANN"), N(1)))).Rows);
    }

    [FoundationSchemaDatabaseFact]
    public async Task GetRefusesAKeyWithTheWrongNumberOfCells()
    {
        var storage = await Declared();

        await Refused(() => storage.QueryAsync(Shop, Get("scores", T("ann"))));
        await Refused(() => storage.QueryAsync(Shop, Get("scores", T("ann"), N(1), N(2))));
        await Refused(() => storage.QueryAsync(Shop, Get("scores", T("ann"), N(1L + int.MaxValue))));
    }

    [FoundationSchemaDatabaseFact]
    public async Task GetManyReturnsTheRowsThatExist()
    {
        var storage = await Declared();
        await storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10)));
        await storage.QueryAsync(Shop, Upsert(ScoreRow("bob", 1, 20)));
        await storage.QueryAsync(Shop, Upsert(ScoreRow("bob", 2, 30)));

        var result = await storage.QueryAsync(Shop, Query("scores", TableOp.GetMany, rows: [Key(T("ann"), N(1)), Key(T("bob"), N(2)), Key(T("cid"), N(1))]));

        Assert.Equal(new long[] { 10, 30 }, result.Rows.Select(r => r.Cells[2].Number).Order());
        Assert.Empty((await storage.QueryAsync(Shop, Query("scores", TableOp.GetMany, rows: []))).Rows);
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.GetMany, rows: [Key(T("ann"))])));
        var tooMany = Enumerable.Range(0, 1001).Select(i => Key(T("p" + i), N(1))).ToArray();
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.GetMany, rows: tooMany)));
        Assert.Single((await storage.QueryAsync(Shop, Query("scores", TableOp.GetMany, rows: [.. tooMany.Take(999), Key(T("ann"), N(1))]))).Rows);
    }

    [FoundationSchemaDatabaseFact]
    public async Task RangeReturnsRowsInTheOrderOfTheColumn()
    {
        var storage = await FourScores();

        var up = await storage.QueryAsync(Shop, Query("scores", TableOp.Range, "Points", [N(15), N(40)], limit: 2));
        var down = await storage.QueryAsync(Shop, Query("scores", TableOp.Range, "Points", [N(15), N(40)], limit: 10, descending: true));
        var bySeason = await storage.QueryAsync(Shop, Query("scores", TableOp.Range, "Season", [N(2), N(3)], limit: 10));

        Assert.Equal(new long[] { 20, 30 }, up.Rows.Select(r => r.Cells[2].Number));
        Assert.Equal(new long[] { 40, 30, 20 }, down.Rows.Select(r => r.Cells[2].Number));
        Assert.Equal(new long[] { 20, 30 }, bySeason.Rows.Select(r => r.Cells[2].Number));
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Range, "Visits", [N(0), N(9)], limit: 10)));
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Range, "Points", [N(0)], limit: 10)));
    }

    [FoundationSchemaDatabaseTheory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1001)]
    public async Task ALimitOutsideOneToOneThousandIsRefused(int limit)
    {
        var storage = await FourScores();

        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Range, "Points", [N(0), N(100)], limit: limit)));
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Where, "Points", [N(10)], limit: limit)));
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Top, "Points", limit: limit)));
        Assert.Equal(4, (await storage.QueryAsync(Shop, Query("scores", TableOp.Top, "Points", limit: 1000))).Rows.Length);
    }

    [FoundationSchemaDatabaseFact]
    public async Task WhereReturnsTheRowsWithTheValue()
    {
        var storage = await FourScores();

        var points = await storage.QueryAsync(Shop, Query("scores", TableOp.Where, "Points", [N(20)], limit: 10));
        var names = await storage.QueryAsync(Shop, Query("scores", TableOp.Where, "Name", [T("bob")], limit: 10));

        Assert.Equal("bob", Single(points).Cells[0].Text);
        Assert.Equal(new long[] { 20, 40 }, names.Rows.Select(r => r.Cells[2].Number).Order());
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Where, "Visits", [N(0)], limit: 10)));
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Where, "Nope", [N(0)], limit: 10)));
    }

    [FoundationSchemaDatabaseFact]
    public async Task TopReturnsTheHighestValuesFirst()
    {
        var storage = await FourScores();

        var top = await storage.QueryAsync(Shop, Query("scores", TableOp.Top, "Points", limit: 2));

        Assert.Equal(new long[] { 40, 30 }, top.Rows.Select(r => r.Cells[2].Number));
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Top, "Visits", limit: 2)));
    }

    [FoundationSchemaDatabaseFact]
    public async Task CountReturnsTheNumberOfRows()
    {
        var storage = await FourScores();

        Assert.Equal(4, (await storage.QueryAsync(Shop, Count("scores"))).Number);
    }

    [FoundationSchemaDatabaseFact]
    public async Task UpsertReplacesEveryColumnOfTheRowWithThatKey()
    {
        var storage = await Declared();
        await storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10, "first", 1.5, true, When, 5)));

        var second = ScoreRow("ann", 1, 11);
        await storage.QueryAsync(Shop, Upsert(second));

        Assert.Equal(second.Cells, Single(await storage.QueryAsync(Shop, Get("scores", T("ann"), N(1)))).Cells);
        Assert.Equal(1, (await storage.QueryAsync(Shop, Count("scores"))).Number);
    }

    [FoundationSchemaDatabaseFact]
    public async Task UpsertRefusesValuesThatDoNotFit()
    {
        var storage = await Declared();

        await Refused(() => storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10, "12345678901"))));
        await Refused(() => storage.QueryAsync(Shop, Upsert(ScoreRow(new string('a', 33), 1, 10))));
        await Refused(() => storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1L + int.MaxValue, 10))));
        await Refused(() => storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10, ratio: double.NaN))));
        await Refused(() => storage.QueryAsync(Shop, Upsert("scores", T("ann"), N(1))));
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Upsert, rows: [ScoreRow("ann", 1, 1), ScoreRow("bob", 1, 1)])));
        Assert.Equal(0, (await storage.QueryAsync(Shop, Count("scores"))).Number);

        await storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10, string.Concat(Enumerable.Repeat("\U0001F600", 10)))));
        Assert.Equal(1, (await storage.QueryAsync(Shop, Count("scores"))).Number);
    }

    [FoundationSchemaDatabaseFact]
    public async Task AddCreatesTheRowAndReturnsTheNewValue()
    {
        var storage = await Declared();

        Assert.Equal(3, (await storage.QueryAsync(Shop, Add("Visits", T("ann"), N(1), N(3)))).Number);
        Assert.Equal(-1, (await storage.QueryAsync(Shop, Add("Visits", T("ann"), N(1), N(-4)))).Number);
        Assert.Equal(1L << 40, (await storage.QueryAsync(Shop, Add("Points", T("ann"), N(1), N(1L << 40)))).Number);

        Assert.Equal(ScoreRow("ann", 1, 1L << 40, visits: -1).Cells, Single(await storage.QueryAsync(Shop, Get("scores", T("ann"), N(1)))).Cells);
    }

    [FoundationSchemaDatabaseFact]
    public async Task AddRefusesKeysAndColumnsThatAreNotWholeNumbers()
    {
        var storage = await Declared();

        await Refused(() => storage.QueryAsync(Shop, Add("Season", T("ann"), N(1), N(1))));
        await Refused(() => storage.QueryAsync(Shop, Add("Note", T("ann"), N(1), N(1))));
        await Refused(() => storage.QueryAsync(Shop, Add("Ratio", T("ann"), N(1), N(1))));
        await Refused(() => storage.QueryAsync(Shop, Add("Visits", T("ann"), N(1))));
        await Refused(() => storage.QueryAsync(Shop, Add("Nope", T("ann"), N(1), N(1))));
        Assert.Equal(0, (await storage.QueryAsync(Shop, Count("scores"))).Number);
    }

    [FoundationSchemaDatabaseFact]
    public async Task AddsAtTheSameTimeAllCount()
    {
        var storage = await Declared();

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => storage.QueryAsync(Shop, Add("Visits", T("ann"), N(1), N(1))))));

        Assert.Equal(Enumerable.Range(1, 20).Select(i => (long)i), results.Select(r => r.Number).Order());
        Assert.Equal(20, Single(await storage.QueryAsync(Shop, Get("scores", T("ann"), N(1)))).Cells[7].Number);
    }

    [FoundationSchemaDatabaseFact]
    public async Task DeleteRemovesTheRow()
    {
        var storage = await FourScores();

        Assert.Equal(1, (await storage.QueryAsync(Shop, Query("scores", TableOp.Delete, args: [T("ann"), N(1)]))).Number);
        Assert.Equal(0, (await storage.QueryAsync(Shop, Query("scores", TableOp.Delete, args: [T("ann"), N(1)]))).Number);
        Assert.Equal(3, (await storage.QueryAsync(Shop, Count("scores"))).Number);
        await Refused(() => storage.QueryAsync(Shop, Query("scores", TableOp.Delete, args: [T("ann")])));
    }

    [FoundationSchemaDatabaseFact]
    public async Task ACommittedTransactionKeepsItsWritesAndARolledBackOneDoesNot()
    {
        var storage = await Declared();

        var kept = await storage.BeginAsync(Shop);
        await storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10)) with { Transaction = kept });
        await storage.QueryAsync(Shop, Add("Visits", T("ann"), N(1), N(2)) with { Transaction = kept });
        Assert.Equal(0, (await storage.QueryAsync(Shop, Count("scores"))).Number);
        Assert.Equal(1, (await storage.QueryAsync(Shop, Count("scores") with { Transaction = kept })).Number);
        await storage.CommitAsync(Shop, kept);

        var dropped = await storage.BeginAsync(Shop);
        await storage.QueryAsync(Shop, Upsert(ScoreRow("bob", 1, 20)) with { Transaction = dropped });
        await storage.RollbackAsync(Shop, dropped);

        Assert.NotEqual(0u, kept);
        Assert.NotEqual(kept, dropped);
        Assert.Equal(ScoreRow("ann", 1, 10, visits: 2).Cells, Single(await storage.QueryAsync(Shop, Get("scores", T("ann"), N(1)))).Cells);
        Assert.Equal(1, (await storage.QueryAsync(Shop, Count("scores"))).Number);
        await Refused(() => storage.QueryAsync(Shop, Count("scores") with { Transaction = kept }));
        await Refused(() => storage.CommitAsync(Shop, kept));
        await Refused(() => storage.RollbackAsync(Shop, dropped));
        await Refused(() => storage.QueryAsync(Shop, Count("scores") with { Transaction = 12345 }));
    }

    [FoundationSchemaDatabaseFact]
    public async Task APluginHasAtMostFourOpenTransactions()
    {
        var storage = await Declared();
        var open = new List<uint>();

        for (var i = 0; i < 4; i++) {
            open.Add(await storage.BeginAsync(Shop));
        }

        await Refused(() => storage.BeginAsync(Shop));
        await storage.CommitAsync(Game, await storage.BeginAsync(Game));
        await storage.RollbackAsync(Shop, open[0]);
        open[0] = await storage.BeginAsync(Shop);

        Assert.Equal(4, open.Distinct().Count());
        await Refused(() => storage.BeginAsync(Shop));
    }

    [FoundationSchemaDatabaseFact]
    public async Task ATransactionOpenLongerThanTenSecondsIsRolledBack()
    {
        var storage = await Declared();
        var transaction = await storage.BeginAsync(Shop);
        await storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10)) with { Transaction = transaction });

        _clock.Advance(TimeSpan.FromSeconds(9));
        await storage.QueryAsync(Shop, Upsert(ScoreRow("bob", 1, 10)) with { Transaction = transaction });
        _clock.Advance(TimeSpan.FromSeconds(2));

        var error = await Refused(() => storage.QueryAsync(Shop, Count("scores") with { Transaction = transaction }));
        Assert.Contains("10 seconds", error);
        Assert.Equal(0, (await storage.QueryAsync(Shop, Count("scores"))).Number);
        await Refused(() => storage.CommitAsync(Shop, transaction));

        for (var i = 0; i < 4; i++) {
            await storage.BeginAsync(Shop);
        }
    }

    [FoundationSchemaDatabaseFact]
    public async Task AbandonRollsBackEveryTransactionOfThePlugin()
    {
        var storage = await Declared();
        await storage.DeclareAsync(Game, [Scores]);
        var first = await storage.BeginAsync(Shop);
        var second = await storage.BeginAsync(Shop);
        var other = await storage.BeginAsync(Game);
        await storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10)) with { Transaction = first });
        await storage.QueryAsync(Shop, Upsert(ScoreRow("bob", 1, 10)) with { Transaction = second });
        await storage.QueryAsync(Game, Upsert(ScoreRow("cid", 1, 10)) with { Transaction = other });

        storage.Abandon(Shop);

        await Refused(() => storage.QueryAsync(Shop, Count("scores") with { Transaction = first }));
        await Refused(() => storage.CommitAsync(Shop, second));
        await storage.CommitAsync(Game, other);
        Assert.Equal(1, (await storage.QueryAsync(Game, Count("scores"))).Number);

        for (var i = 0; i < 4; i++) {
            await storage.BeginAsync(Shop);
        }

        storage.Abandon(Shop);
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (DateTime.UtcNow < deadline && Db().ExecuteScalar<int>("SELECT COUNT(*) FROM information_schema.INNODB_TRX") > 0) {
            // The server refreshes this table only after 100 ms without a read, and other tests read it too.
            await Task.Delay(250);
        }

        Assert.Equal(0, (await storage.QueryAsync(Shop, Count("scores"))).Number);
        Assert.Equal(0, Db().ExecuteScalar<int>("SELECT COUNT(*) FROM plg_shop_scores"));
    }

    [FoundationSchemaDatabaseFact]
    public async Task ATransactionNumberBelongsToOnePlugin()
    {
        var storage = await Declared();
        await storage.DeclareAsync(Game, [Scores]);
        var transaction = await storage.BeginAsync(Shop);

        await Refused(() => storage.QueryAsync(Game, Upsert(ScoreRow("ann", 1, 10)) with { Transaction = transaction }));
        await Refused(() => storage.CommitAsync(Game, transaction));
        await Refused(() => storage.RollbackAsync(Game, transaction));
        storage.Abandon(Game);

        await storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 10)) with { Transaction = transaction });
        await storage.CommitAsync(Shop, transaction);
        Assert.Equal(1, (await storage.QueryAsync(Shop, Count("scores"))).Number);
        Assert.Equal(0, (await storage.QueryAsync(Game, Count("scores"))).Number);
    }

    [FoundationSchemaDatabaseFact]
    public async Task LoadPlayerDataGivesEveryPlayerARowForEveryPlayerDataTable()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [Scores, Progress, Pets]);
        await storage.SavePlayerDataAsync(Shop, 1, [new PlayerDataRow(1, 7, true, [N(7), N(50), T("hero")])]);

        var rows = await storage.LoadPlayerDataAsync(Shop, [7, 8]);

        Assert.Equal(4, rows.Length);
        var found = Assert.Single(rows, r => r is { Table: 1, PlayerId: 7 });
        Assert.True(found.Exists);
        Assert.Equal(new[] { N(7), N(50), T("hero") }, found.Cells);
        Assert.All(rows.Where(r => r != found), r => Assert.False(r.Exists));
        Assert.All(rows.Where(r => r != found), r => Assert.Empty(r.Cells));
        Assert.Equal(new[] { (1, 7), (1, 8), (2, 7), (2, 8) }, rows.Select(r => ((int)r.Table, r.PlayerId)).Order());
    }

    [FoundationSchemaDatabaseFact]
    public async Task LoadPlayerDataReadsManyPlayers()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [Progress]);
        var ids = Enumerable.Range(1, 1200).ToArray();
        await storage.SavePlayerDataAsync(Shop, 3, ids.Select(id => new PlayerDataRow(0, id, true, [N(id), N(id * 2), T("p" + id)])).ToArray());

        var rows = await storage.LoadPlayerDataAsync(Shop, ids);

        Assert.Equal(1200, rows.Length);
        Assert.All(rows, r => Assert.Equal(new[] { N(r.PlayerId), N(r.PlayerId * 2), T("p" + r.PlayerId) }, r.Cells));
        Assert.Equal(ids, rows.Select(r => r.PlayerId).Order());
    }

    [FoundationSchemaDatabaseFact]
    public async Task SavePlayerDataStoresTheRowsAndTheLastEvent()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [Progress, Pets]);
        Assert.Equal(0ul, await storage.LastEventAsync(Shop));

        await storage.SavePlayerDataAsync(Shop, 7, [new PlayerDataRow(0, 1, true, [N(1), N(10), T("a")]), new PlayerDataRow(1, 1, false, [])]);
        await storage.SavePlayerDataAsync(Shop, ulong.MaxValue - 1, [new PlayerDataRow(0, 1, true, [N(1), N(11), T("b")])]);

        Assert.Equal(ulong.MaxValue - 1, await storage.LastEventAsync(Shop));
        Assert.Equal(0ul, await storage.LastEventAsync(Game));
        var rows = await storage.LoadPlayerDataAsync(Shop, [1]);
        Assert.Equal(new[] { N(1), N(11), T("b") }, Assert.Single(rows, r => r.Table == 0).Cells);
        Assert.False(Assert.Single(rows, r => r.Table == 1).Exists);
    }

    [FoundationSchemaDatabaseFact]
    public async Task AFailedSaveStoresNeitherTheRowsNorTheEventNumber()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [Progress, Pets]);
        await storage.SavePlayerDataAsync(Shop, 5, [new PlayerDataRow(0, 1, true, [N(1), N(10), T("a")])]);
        Db().Execute("DROP TABLE plg_shop_pets");

        await Refused(() => storage.SavePlayerDataAsync(Shop, 6, [new PlayerDataRow(0, 1, true, [N(1), N(99), T("z")]), new PlayerDataRow(1, 1, true, [N(1), N(3)])]));

        Assert.Equal(5ul, await storage.LastEventAsync(Shop));
        Assert.Equal(10, Db().ExecuteScalar<int>("SELECT Xp FROM plg_shop_progress WHERE PlayerId = 1"));
    }

    [FoundationSchemaDatabaseFact]
    public async Task SavePlayerDataRefusesRowsThatDoNotMatchTheTables()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [Scores, Progress]);

        await Refused(() => storage.SavePlayerDataAsync(Shop, 1, [new PlayerDataRow(0, 1, true, ScoreRow("ann", 1, 1).Cells)]));
        await Refused(() => storage.SavePlayerDataAsync(Shop, 1, [new PlayerDataRow(2, 1, true, [N(1), N(1), T("")])]));
        await Refused(() => storage.SavePlayerDataAsync(Shop, 1, [new PlayerDataRow(1, 1, true, [N(1), N(1)])]));

        Assert.Equal(0ul, await storage.LastEventAsync(Shop));
    }

    [FoundationSchemaDatabaseFact]
    public async Task SavePlayerDataLeavesOutARowWithAValueThatDoesNotFitAndNamesIt()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [Progress]);

        var refused = await storage.SavePlayerDataAsync(Shop, 4,
        [
            new PlayerDataRow(0, 1, true, [N(1), N(10), T(new string('x', 256))]),
            new PlayerDataRow(0, 2, true, [N(2), N(20), T("fine")]),
            new PlayerDataRow(0, 3, true, [N(3), N(long.MaxValue), T("")]),
        ]);

        Assert.Equal([(0, 1), (0, 3)], refused.Select(row => ((int)row.Table, row.PlayerId)));
        Assert.Contains("`Title`", refused[0].Reason);
        Assert.Contains("`Xp`", refused[1].Reason);
        Assert.Equal(4ul, await storage.LastEventAsync(Shop));
        Assert.Equal([false, true, false], (await storage.LoadPlayerDataAsync(Shop, [1, 2, 3])).Select(row => row.Exists));
    }

    [FoundationSchemaDatabaseFact]
    public async Task ASaveWithALowerEventNumberDoesNotTurnTheNumberBack()
    {
        var storage = Storage();
        await storage.DeclareAsync(Shop, [Progress]);

        await storage.SavePlayerDataAsync(Shop, 9, [new PlayerDataRow(0, 1, true, [N(1), N(10), T("a")])]);
        await storage.SavePlayerDataAsync(Shop, 0, [new PlayerDataRow(0, 1, true, [N(1), N(11), T("b")])]);

        Assert.Equal(9ul, await storage.LastEventAsync(Shop));
    }

    [FoundationSchemaDatabaseFact]
    public async Task OpenTransactionsOfPluginsDoNotBlockTheRowsOfPlayers()
    {
        var pooled = new MySqlConnectionStringBuilder(Connection()) { Pooling = true }.ConnectionString;
        var storage = new PluginStorage(pooled, new PluginOptions { StoragePoolSize = 2 }, NullLogger<PluginStorage>.Instance, _clock);
        await storage.DeclareAsync(Shop, [Progress]);

        // Two open transactions hold every connection that the queries of plugins may use.
        var open = new[] { await storage.BeginAsync(Shop), await storage.BeginAsync(Shop) };
        var started = System.Diagnostics.Stopwatch.StartNew();

        await storage.SavePlayerDataAsync(Shop, 1, [new PlayerDataRow(0, 1, true, [N(1), N(10), T("a")])]);
        var rows = await storage.LoadPlayerDataAsync(Shop, [1]);

        Assert.True(Assert.Single(rows).Exists);
        Assert.InRange(started.ElapsedMilliseconds, 0, 3000);

        foreach (var transaction in open) {
            await storage.RollbackAsync(Shop, transaction);
        }
    }

    [FoundationSchemaDatabaseFact]
    public async Task AChangeOfATableMayTakeLongerThanAQuery()
    {
        var storage = Storage(new PluginOptions { StorageStatementSeconds = 1, StorageSchemaSeconds = 30 });
        await storage.DeclareAsync(Shop, [Scores]);

        // Another session uses the table for two seconds. The new index has to wait for it, longer than a query may run.
        await using var holder = Db();
        await holder.OpenAsync();
        await using var reading = await holder.BeginTransactionAsync();
        await holder.ExecuteAsync("SELECT COUNT(*) FROM plg_shop_scores", transaction: reading);
        var release = Task.Delay(2000).ContinueWith(_ => reading.Rollback());

        var withIndex = Scores with { Columns = Scores.Columns.Select(column => column.Name == "Visits" ? column with { Index = true } : column).ToArray() };
        await storage.DeclareAsync(Shop, [withIndex]);
        await release;

        Assert.Equal(1, Db().ExecuteScalar<int>(
            "SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'plg_shop_scores' AND COLUMN_NAME = 'Visits'"));
    }

    [FoundationSchemaDatabaseFact]
    public async Task AOnceOnlyKeyIsTakenOnceUntilItIsGivenBack()
    {
        var storage = Storage();

        Assert.True(await storage.TryClaimAsync(Shop, "reward:42:level10", false));
        Assert.False(await storage.TryClaimAsync(Shop, "reward:42:level10", true));
        Assert.True(await storage.TryClaimAsync(Game, "reward:42:level10", false));
        await storage.ReleaseAsync(Shop, "reward:42:level10");
        Assert.True(await storage.TryClaimAsync(Shop, "reward:42:level10", false));

        var start = "reward:" + new string('x', 300);
        Assert.True(await storage.TryClaimAsync(Shop, start + "a", false));
        Assert.True(await storage.TryClaimAsync(Shop, start + "b", false));
        Assert.False(await storage.TryClaimAsync(Shop, start + "a", false));
        Assert.All(Db().Query<string>("SELECT key_text FROM plugin_once_keys WHERE key_text LIKE 'reward:x%'"), text => Assert.Equal(start[..191], text));
    }

    [FoundationSchemaDatabaseFact]
    public async Task ClaimsAtTheSameTimeLetExactlyOneWin()
    {
        var storage = Storage();

        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => storage.TryClaimAsync(Shop, "daily:7", false))));

        Assert.Single(results, won => won);
    }

    [FoundationSchemaDatabaseFact]
    public async Task OldOnceOnlyKeysAreDeletedUnlessKeptForever()
    {
        var storage = Storage();
        await storage.TryClaimAsync(Shop, "old", false);
        await storage.TryClaimAsync(Shop, "forever", true);
        _clock.Advance(TimeSpan.FromDays(91));
        await storage.TryClaimAsync(Shop, "new", false);

        Assert.Equal(1, await storage.DeleteOldOnceKeysAsync());

        Assert.True(await storage.TryClaimAsync(Shop, "old", false));
        Assert.False(await storage.TryClaimAsync(Shop, "forever", false));
        Assert.False(await storage.TryClaimAsync(Shop, "new", false));
    }

    [FoundationSchemaDatabaseFact]
    public async Task ADatabaseErrorBecomesAPlainTextWithoutSql()
    {
        var storage = await Declared();
        Db().Execute("DROP TABLE plg_shop_scores");

        var errors = new[]
        {
            await Refused(() => storage.QueryAsync(Shop, Get("scores", T("ann"), N(1)))),
            await Refused(() => storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 1)))),
            await Refused(() => storage.QueryAsync(Shop, Add("Visits", T("ann"), N(1), N(1)))),
        };

        Assert.All(errors, error =>
        {
            Assert.NotEmpty(error);

            foreach (var word in new[] { "SELECT", "INSERT", "FROM", "plg_", "MySql", "Exception", " at ", _schema }) {
                Assert.DoesNotContain(word, error, StringComparison.OrdinalIgnoreCase);
            }
        });
    }

    [FoundationSchemaDatabaseFact]
    public async Task AQueryThatTakesTooLongSaysSo()
    {
        var storage = await Declared(new PluginOptions { StorageStatementSeconds = 1 });
        await storage.QueryAsync(Shop, Upsert(ScoreRow("ann", 1, 1)));
        using var holder = Db();
        holder.Open();
        using var hold = holder.BeginTransaction();
        holder.Execute("SELECT * FROM plg_shop_scores FOR UPDATE", transaction: hold);

        var error = await Refused(() => storage.QueryAsync(Shop, Add("Visits", T("ann"), N(1), N(1))));

        Assert.Contains("too long", error);
    }

    [Fact]
    public void TheServiceScanRegistersPluginStorage()
    {
        using var services = Services();

        Assert.IsType<PluginStorage>(services.GetRequiredService<IPluginStorage>());
    }

    private PluginStorage Storage(PluginOptions? options = null) =>
        new(Connection(), options ?? new PluginOptions(), NullLogger<PluginStorage>.Instance, _clock);

    private async Task<PluginStorage> Declared(PluginOptions? options = null)
    {
        var storage = Storage(options);
        await storage.DeclareAsync(Shop, [Scores]);

        return storage;
    }

    private async Task<PluginStorage> FourScores()
    {
        var storage = await Declared();

        foreach (var row in new[] { ScoreRow("ann", 1, 10), ScoreRow("bob", 2, 20), ScoreRow("cid", 3, 30), ScoreRow("bob", 4, 40) }) {
            await storage.QueryAsync(Shop, Upsert(row));
        }

        return storage;
    }

    private string Connection() => new MySqlConnectionStringBuilder(_server!) { Database = _schema }.ConnectionString;

    private MySqlConnection Db() => new(Connection());

    private static async Task<string> Refused(Func<Task> action) => (await Assert.ThrowsAsync<PluginStorageException>(action)).Message;

    private static Row Single(TableResult result) => Assert.Single(result.Rows);

    private static List<string> KeyColumns(IDbConnection db, string table) =>
        db.Query<string>("SELECT COLUMN_NAME FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @table " +
                         "AND INDEX_NAME = 'PRIMARY' ORDER BY SEQ_IN_INDEX", new { table }).ToList();

    private static bool HasIndexOn(IDbConnection db, string table, string column) =>
        db.ExecuteScalar<int>("SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @table " +
                              "AND COLUMN_NAME = @column AND SEQ_IN_INDEX = 1 AND INDEX_NAME <> 'PRIMARY'", new { table, column }) > 0;

    private static Column Col(string name, ColumnType type, int length = 0, byte key = 0, bool index = false) => new(name, type, length, key, index);

    private static Cell N(long number) => new(number, "");

    private static Cell T(string text) => new(0, text);

    private static Row Key(params Cell[] cells) => new(cells);

    private static Row ScoreRow(string name, long season, long points, string note = "", double ratio = 0, bool active = false, DateTime? at = null, long visits = 0) =>
        new([T(name), N(season), N(points), T(note), N(BitConverter.DoubleToInt64Bits(ratio)), N(active ? 1 : 0), N((at ?? Epoch).Ticks), N(visits)]);

    private static TableQuery Query(string table, TableOp op, string column = "", Cell[]? args = null, int limit = 0, bool descending = false, Row[]? rows = null) =>
        new(0, table, op, column, args ?? [], limit, descending, rows ?? []);

    private static TableQuery Get(string table, params Cell[] key) => Query(table, TableOp.Get, args: key);

    private static TableQuery Where(string table, string column, Cell value, int limit) => Query(table, TableOp.Where, column, [value], limit);

    private static TableQuery Count(string table) => Query(table, TableOp.Count);

    private static TableQuery Upsert(Row row) => Query("scores", TableOp.Upsert, rows: [row]);

    private static TableQuery Upsert(string table, params Cell[] cells) => Query(table, TableOp.Upsert, rows: [new Row(cells)]);

    private static TableQuery Add(string column, params Cell[] keyAndAmount) => Query("scores", TableOp.Add, column, keyAndAmount);

    private static ServiceProvider Services()
    {
        var collection = new ServiceCollection();
        var defaults = typeof(Program).GetField("_defaultTypes", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previous = defaults.GetValue(null);

        try {
            defaults.SetValue(null, new Dictionary<ServiceLifetime, IEnumerable<Type>> { [ServiceLifetime.Singleton] = [], [ServiceLifetime.Scoped] = [] });
            typeof(Program).GetMethod("AddDefaultRules", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [collection, typeof(Program).Assembly]);
        }
        finally {
            defaults.SetValue(null, previous);
        }

        collection.RemoveAll<IDatabase>();
        collection.AddSingleton(TimeProvider.System);
        collection.AddOptions();
        collection.AddLogging();

        return collection.BuildServiceProvider();
    }
}

public sealed class FoundationSchemaDatabaseTheoryAttribute : TheoryAttribute
{
    public FoundationSchemaDatabaseTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE") == null) {
            Skip = "Opt-in GUID schema foundation boundary probe.";
        }
    }
}
