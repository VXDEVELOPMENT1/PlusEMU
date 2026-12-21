namespace Plus.HabboHotel.Navigator;

public sealed record NavigatorWindowPreferences(int X, int Y, int Width, int Height, bool LeftPaneHidden, int ResultsMode)
{
    public static readonly NavigatorWindowPreferences Default = new(68, 42, 425, 592, false, 0);
}

public sealed record NavigatorSavedSearch(int Id, string SearchCode, string Filter);

public sealed record NavigatorCategoryUserCount(int CategoryId, int UsersNow, int UsersMax);
