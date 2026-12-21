using System.Collections.Immutable;
using Plus.Communication.Packets.Outgoing.Navigator.New;
using Plus.HabboHotel.GameClients;

namespace Plus.HabboHotel.Navigator;

public interface INavigatorPreferenceService
{
    void AddSavedSearch(GameClient session, string searchCode, string filter);
    void DeleteSavedSearch(GameClient session, int searchId);
    void SaveWindow(GameClient session, NavigatorWindowPreferences window);
    void SetViewMode(GameClient session, string searchCode, int viewMode);
    void AddCollapsedCategory(GameClient session, string searchCode);
    void RemoveCollapsedCategory(GameClient session, string searchCode);
}

public sealed class NavigatorPreferenceService(INavigatorPreferenceStore store) : INavigatorPreferenceService
{
    private const int MaximumSearchCodeLength = 64;
    private const int MaximumFilterLength = 128;
    private const int MaximumSavedSearches = 50;
    private const int MaximumCodesPerUser = 100;
    private const int ListMode = 0;
    private const int ThumbnailMode = 1;

    public void AddSavedSearch(GameClient session, string searchCode, string filter)
    {
        if (!IsValidCode(searchCode) || filter.Length > MaximumFilterLength) {
            return;
        }

        var userId = session.GetHabbo().Id;
        var searches = store.GetSavedSearches(userId);

        if (searches.Count < MaximumSavedSearches && !searches.Any(search => search.SearchCode == searchCode && search.Filter == filter)) {
            store.AddSavedSearch(userId, searchCode, filter);
        }

        SendSavedSearches(session, userId);
    }

    public void DeleteSavedSearch(GameClient session, int searchId)
    {
        var userId = session.GetHabbo().Id;
        store.DeleteSavedSearch(userId, searchId);
        SendSavedSearches(session, userId);
    }

    public void SaveWindow(GameClient session, NavigatorWindowPreferences window)
    {
        var resultsMode = window.ResultsMode is ListMode or ThumbnailMode ? window.ResultsMode : ListMode;
        store.SaveWindow(session.GetHabbo().Id, window with { ResultsMode = resultsMode });
    }

    public void SetViewMode(GameClient session, string searchCode, int viewMode)
    {
        if (!IsValidCode(searchCode) || viewMode is not (ListMode or ThumbnailMode)) {
            return;
        }

        var userId = session.GetHabbo().Id;
        var modes = store.GetViewModes(userId);

        if (modes.ContainsKey(searchCode) || modes.Count < MaximumCodesPerUser) {
            store.SetViewMode(userId, searchCode, viewMode);
        }
    }

    public void AddCollapsedCategory(GameClient session, string searchCode)
    {
        if (!IsValidCode(searchCode)) {
            return;
        }

        var userId = session.GetHabbo().Id;
        var collapsed = store.GetCollapsedCategories(userId);

        if (collapsed.Count < MaximumCodesPerUser && !collapsed.Contains(searchCode)) {
            store.AddCollapsedCategory(userId, searchCode);
        }
    }

    public void RemoveCollapsedCategory(GameClient session, string searchCode) =>
        store.RemoveCollapsedCategory(session.GetHabbo().Id, searchCode);

    private void SendSavedSearches(GameClient session, int userId) =>
        session.Send(new NavigatorSavedSearchesComposer(store.GetSavedSearches(userId).ToImmutableArray()));

    private static bool IsValidCode(string searchCode) => searchCode.Length is > 0 and <= MaximumSearchCodeLength;
}
