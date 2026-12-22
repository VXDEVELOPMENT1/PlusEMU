using System.Data;
using Dapper;
using MySqlConnector;
using Plus.Database;
using Plus.HabboHotel.Navigator;
using Xunit;

namespace Plus.Tests;

public sealed class NavigatorPreferenceStoreMariaDbTests
{
    private const string Migration = "Database/Migrations/201_NavigatorPreferences.sql";
    private static readonly string[] Tables =
        ["user_navigator_settings", "user_navigator_collapsed_categories", "user_navigator_view_modes", "user_navigator_saved_searches"];

    [Fact]
    public void TheFreshInstallHasEveryNavigatorPreferenceTable()
    {
        var fresh = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));

        foreach (var table in Tables) {
            Assert.Contains($"CREATE TABLE `{table}` (", fresh);
        }
    }

    [FoundationSchemaDatabaseFact]
    public void PreferencesRoundTripPerUserAfterTheMigrationRunsTwice()
    {
        var serverConnection = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "navigator_preference_tests_" + Guid.NewGuid().ToString("N");
        using var server = new MySqlConnection(serverConnection);
        server.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");

        try {
            var database = new RawDatabase(new MySqlConnectionStringBuilder(serverConnection) { Database = schema, AllowUserVariables = true }.ConnectionString);

            using (var connection = database.Connection()) {
                connection.Execute("CREATE TABLE users (id INT(11) NOT NULL PRIMARY KEY) ENGINE=InnoDB; INSERT INTO users VALUES (7), (8);");
                var sql = File.ReadAllText(HabbiconPacketTests.Repo(Migration));
                connection.Execute(sql);
                connection.Execute(sql);
            }

            var store = new NavigatorPreferenceStore(database);

            Assert.Null(store.GetWindow(7));
            store.SaveWindow(7, new(10, 20, 425, 640, true, 1));
            store.SaveWindow(7, new(-5, 30, 430, 650, false, 0));
            Assert.Equal(new NavigatorWindowPreferences(-5, 30, 430, 650, false, 0), store.GetWindow(7));
            Assert.Null(store.GetWindow(8));

            store.AddCollapsedCategory(7, "popular");
            store.AddCollapsedCategory(7, "popular");
            store.AddCollapsedCategory(7, "my_rooms");
            store.AddCollapsedCategory(8, "other");
            store.RemoveCollapsedCategory(7, "my_rooms");
            store.RemoveCollapsedCategory(7, "missing");
            Assert.Equal(new[] { "popular" }, store.GetCollapsedCategories(7));

            store.SetViewMode(7, "popular", 1);
            store.SetViewMode(7, "popular", 0);
            store.SetViewMode(7, "official-root", 1);
            store.SetViewMode(8, "popular", 1);
            Assert.Equal(new Dictionary<string, int> { ["popular"] = 0, ["official-root"] = 1 }, store.GetViewModes(7).ToDictionary());

            store.AddSavedSearch(7, "hotel_view", "owner:Alice");
            store.AddSavedSearch(7, "popular", "");
            store.AddSavedSearch(8, "hotel_view", "theirs");
            var searches = store.GetSavedSearches(7);
            Assert.Equal(new[] { ("hotel_view", "owner:Alice"), ("popular", "") }, searches.Select(search => (search.SearchCode, search.Filter)));
            Assert.True(searches[0].Id < searches[1].Id);

            store.DeleteSavedSearch(7, store.GetSavedSearches(8)[0].Id);
            store.DeleteSavedSearch(7, searches[0].Id);
            Assert.Equal(new[] { "popular" }, store.GetSavedSearches(7).Select(search => search.SearchCode));
            Assert.Single(store.GetSavedSearches(8));
        }
        finally {
            server.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }

    [FoundationSchemaDatabaseFact]
    public void TheMigrationCopiesTheOlderSavedSearchesOnce()
    {
        var serverConnection = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "navigator_preference_tests_" + Guid.NewGuid().ToString("N");
        using var server = new MySqlConnection(serverConnection);
        server.Execute($"CREATE DATABASE `{schema}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");

        try {
            var database = new RawDatabase(new MySqlConnectionStringBuilder(serverConnection) { Database = schema, AllowUserVariables = true }.ConnectionString);

            using (var connection = database.Connection()) {
                connection.Execute("""
                    CREATE TABLE users (id INT(11) NOT NULL PRIMARY KEY) ENGINE=InnoDB;
                    INSERT INTO users VALUES (7), (8);
                    CREATE TABLE user_saved_searches (id INT(11) NOT NULL AUTO_INCREMENT PRIMARY KEY, user_id INT(11) NOT NULL,
                        filter VARCHAR(65) NOT NULL DEFAULT '', search_code VARCHAR(65) NOT NULL DEFAULT '');
                    INSERT INTO user_saved_searches (user_id, filter, search_code) VALUES (7, 'cafe', 'hotel_view'), (8, '', 'popular'), (7, 'none', '');
                    """);
                var sql = File.ReadAllText(HabbiconPacketTests.Repo(Migration));
                connection.Execute(sql);
                connection.Execute(sql);
            }

            var store = new NavigatorPreferenceStore(database);

            Assert.Equal(new[] { ("hotel_view", "cafe") }, store.GetSavedSearches(7).Select(search => (search.SearchCode, search.Filter)));
            Assert.Equal(new[] { ("popular", "") }, store.GetSavedSearches(8).Select(search => (search.SearchCode, search.Filter)));
        }
        finally {
            server.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }

    private sealed class RawDatabase(string connectionString) : IDatabase
    {
        public IDbConnection Connection() => new MySqlConnection(connectionString);
        public bool IsConnected() => true;
    }
}
