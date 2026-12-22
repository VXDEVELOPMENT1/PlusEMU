using Dapper;
using Plus.Database;

namespace Plus.HabboHotel.Navigator;

public interface INavigatorPreferenceStore
{
    NavigatorWindowPreferences? GetWindow(int userId);
    void SaveWindow(int userId, NavigatorWindowPreferences window);
    IReadOnlyList<string> GetCollapsedCategories(int userId);
    void AddCollapsedCategory(int userId, string searchCode);
    void RemoveCollapsedCategory(int userId, string searchCode);
    IReadOnlyDictionary<string, int> GetViewModes(int userId);
    void SetViewMode(int userId, string searchCode, int viewMode);
    IReadOnlyList<NavigatorSavedSearch> GetSavedSearches(int userId);
    void AddSavedSearch(int userId, string searchCode, string filter);
    void DeleteSavedSearch(int userId, int searchId);
}

public sealed class NavigatorPreferenceStore(IDatabase database) : INavigatorPreferenceStore
{
    public NavigatorWindowPreferences? GetWindow(int userId)
    {
        using var connection = database.Connection();

        var row = connection.QuerySingleOrDefault<WindowRow>(
            "SELECT window_x AS X, window_y AS Y, window_width AS Width, window_height AS Height, left_pane_hidden AS LeftPaneHidden, results_mode AS ResultsMode " +
            "FROM user_navigator_settings WHERE user_id=@userId LIMIT 1", new { userId });

        return row == null ? null : new NavigatorWindowPreferences(row.X, row.Y, row.Width, row.Height, row.LeftPaneHidden, row.ResultsMode);
    }

    public void SaveWindow(int userId, NavigatorWindowPreferences window)
    {
        using var connection = database.Connection();
        connection.Execute(
            "INSERT INTO user_navigator_settings (user_id, window_x, window_y, window_width, window_height, left_pane_hidden, results_mode) " +
            "VALUES (@userId, @X, @Y, @Width, @Height, @LeftPaneHidden, @ResultsMode) " +
            "ON DUPLICATE KEY UPDATE window_x=VALUES(window_x), window_y=VALUES(window_y), window_width=VALUES(window_width), " +
            "window_height=VALUES(window_height), left_pane_hidden=VALUES(left_pane_hidden), results_mode=VALUES(results_mode)",
            new { userId, window.X, window.Y, window.Width, window.Height, window.LeftPaneHidden, window.ResultsMode });
    }

    public IReadOnlyList<string> GetCollapsedCategories(int userId)
    {
        using var connection = database.Connection();

        return connection.Query<string>("SELECT search_code FROM user_navigator_collapsed_categories WHERE user_id=@userId ORDER BY search_code", new { userId }).ToArray();
    }

    public void AddCollapsedCategory(int userId, string searchCode)
    {
        using var connection = database.Connection();
        connection.Execute("INSERT IGNORE INTO user_navigator_collapsed_categories (user_id, search_code) VALUES (@userId, @searchCode)", new { userId, searchCode });
    }

    public void RemoveCollapsedCategory(int userId, string searchCode)
    {
        using var connection = database.Connection();
        connection.Execute("DELETE FROM user_navigator_collapsed_categories WHERE user_id=@userId AND search_code=@searchCode", new { userId, searchCode });
    }

    public IReadOnlyDictionary<string, int> GetViewModes(int userId)
    {
        using var connection = database.Connection();

        return connection.Query<ViewModeRow>("SELECT search_code AS SearchCode, view_mode AS ViewMode FROM user_navigator_view_modes WHERE user_id=@userId", new { userId })
            .ToDictionary(row => row.SearchCode, row => row.ViewMode);
    }

    public void SetViewMode(int userId, string searchCode, int viewMode)
    {
        using var connection = database.Connection();
        connection.Execute(
            "INSERT INTO user_navigator_view_modes (user_id, search_code, view_mode) VALUES (@userId, @searchCode, @viewMode) " +
            "ON DUPLICATE KEY UPDATE view_mode=VALUES(view_mode)", new { userId, searchCode, viewMode });
    }

    public IReadOnlyList<NavigatorSavedSearch> GetSavedSearches(int userId)
    {
        using var connection = database.Connection();

        return connection.Query<SavedSearchRow>("SELECT id AS Id, search_code AS SearchCode, filter AS Filter FROM user_navigator_saved_searches WHERE user_id=@userId ORDER BY id",
            new { userId }).Select(row => new NavigatorSavedSearch((int)row.Id, row.SearchCode, row.Filter)).ToArray();
    }

    public void AddSavedSearch(int userId, string searchCode, string filter)
    {
        using var connection = database.Connection();
        connection.Execute("INSERT INTO user_navigator_saved_searches (user_id, search_code, filter) VALUES (@userId, @searchCode, @filter)", new { userId, searchCode, filter });
    }

    public void DeleteSavedSearch(int userId, int searchId)
    {
        using var connection = database.Connection();
        connection.Execute("DELETE FROM user_navigator_saved_searches WHERE id=@searchId AND user_id=@userId", new { userId, searchId });
    }

    private sealed class WindowRow
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool LeftPaneHidden { get; set; }
        public int ResultsMode { get; set; }
    }

    private sealed class ViewModeRow
    {
        public string SearchCode { get; set; } = "";
        public int ViewMode { get; set; }
    }

    private sealed class SavedSearchRow
    {
        public uint Id { get; set; }
        public string SearchCode { get; set; } = "";
        public string Filter { get; set; } = "";
    }
}
