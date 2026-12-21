using Plus.HabboHotel.Navigator;

namespace Plus.Tests;

internal sealed class MemoryNavigatorPreferenceStore : INavigatorPreferenceStore
{
    private readonly Dictionary<int, NavigatorWindowPreferences> _windows = [];
    private readonly Dictionary<int, List<string>> _collapsed = [];
    private readonly Dictionary<int, Dictionary<string, int>> _viewModes = [];
    private readonly List<(int UserId, NavigatorSavedSearch Search)> _searches = [];
    private int _nextSearchId = 1;

    public NavigatorWindowPreferences? GetWindow(int userId) => _windows.GetValueOrDefault(userId);

    public void SaveWindow(int userId, NavigatorWindowPreferences window) => _windows[userId] = window;

    public IReadOnlyList<string> GetCollapsedCategories(int userId) => _collapsed.GetValueOrDefault(userId)?.ToList() ?? [];

    public void AddCollapsedCategory(int userId, string searchCode)
    {
        var codes = _collapsed.TryGetValue(userId, out var existing) ? existing : _collapsed[userId] = [];

        if (!codes.Contains(searchCode)) {
            codes.Add(searchCode);
        }
    }

    public void RemoveCollapsedCategory(int userId, string searchCode) => _collapsed.GetValueOrDefault(userId)?.Remove(searchCode);

    public IReadOnlyDictionary<string, int> GetViewModes(int userId) => new Dictionary<string, int>(_viewModes.GetValueOrDefault(userId) ?? []);

    public void SetViewMode(int userId, string searchCode, int viewMode) =>
        (_viewModes.TryGetValue(userId, out var modes) ? modes : _viewModes[userId] = [])[searchCode] = viewMode;

    public IReadOnlyList<NavigatorSavedSearch> GetSavedSearches(int userId) => _searches.Where(entry => entry.UserId == userId).Select(entry => entry.Search).ToList();

    public void AddSavedSearch(int userId, string searchCode, string filter) => _searches.Add((userId, new(_nextSearchId++, searchCode, filter)));

    public void DeleteSavedSearch(int userId, int searchId) => _searches.RemoveAll(entry => entry.UserId == userId && entry.Search.Id == searchId);
}
