using Dapper;
using Plus.Database;
using Plus.HabboHotel.Badges;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users.Badges;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Achievements;
using Plus.HabboHotel.Catalog.BuildersClub;

namespace Plus.HabboHotel.Users.UserData;

public class UserDataFactory : IUserDataFactory
{
    private readonly BadgeManager _badgeManager;
    private readonly IDatabase _database;
    private readonly IEnumerable<IUserDataLoadingTask> _userDataLoadingTasks;
    private readonly IRoomVisitRecorder _roomVisits;
    private readonly IUserPersistenceService _persistence;
    private readonly IUserComponentLoader _components;
    private readonly Clothing.IClothingStore _clothingStore;
    private readonly TimeProvider _time;
    private readonly IAchievementManager _achievements;
    private readonly IGameClientManager _clients;
    private readonly IRoomManager _rooms;
    private readonly IBuildersClubService? _buildersClub;
    private readonly IRoomEntryService? _roomEntry;
    private readonly IRoomDataLoader? _roomData;

    public UserDataFactory(BadgeManager badgeManager, IDatabase database, IEnumerable<IUserDataLoadingTask> userDataLoadingTasks, IUserPersistenceService persistence, IUserComponentLoader components, Clothing.IClothingStore clothingStore, IRoomVisitRecorder roomVisits, TimeProvider time, IAchievementManager achievements, IGameClientManager clients, IRoomManager rooms, IBuildersClubService? buildersClub = null, IRoomEntryService? roomEntry = null, IRoomDataLoader? roomData = null)
    {
        _badgeManager = badgeManager;
        _database = database;
        _userDataLoadingTasks = userDataLoadingTasks;
        _persistence = persistence;
        _components = components;
        _clothingStore = clothingStore;
        _roomVisits = roomVisits;
        _time = time;
        _achievements = achievements;
        _clients = clients;
        _rooms = rooms;
        _buildersClub = buildersClub;
        _roomEntry = roomEntry;
        _roomData = roomData;
    }

    public async Task<Habbo?> Create(int userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var habbo = await LoadHabboInfo(userId);

        if (habbo == null) {
            return null;
        }

        habbo.Persistence = _persistence;
        habbo.SessionStartedAt = _time.GetUtcNow();
        var components = _components.Load(userId);
        habbo.Clothing = new(components.Clothing, habbo, _clothingStore);
        habbo.Effects = new(components.Effects, habbo, _time);

        foreach (var task in _userDataLoadingTasks) {
            cancellationToken.ThrowIfCancellationRequested();
            await task.Load(habbo);
        }

        return habbo;
    }

    public async Task<string> GetUsernameForHabboById(int userId)
    {
        using var connection = _database.Connection();

        return await connection.ExecuteScalarAsync<string>("SELECT username FROM users WHERE id = @userId", new { userId });
    }

    public async Task<bool> HabboExists(int userId)
    {
        using var connection = _database.Connection();

        return await connection.ExecuteScalarAsync<int>("SELECT COUNT(0) FROM `users` WHERE `id` = @userId LIMIT 1", new { userId }) != 0;
    }

    public async Task<bool> HabboExists(string username)
    {
        using var connection = _database.Connection();

        return await connection.ExecuteScalarAsync<int>("SELECT COUNT(0) FROM `users` WHERE `username` = @username LIMIT 1", new { username }) != 0;
    }

    public async Task<Habbo?> GetUserDataByIdAsync(int userId) => await LoadHabboInfo(userId);

    private async Task<Habbo?> LoadHabboInfo(int userId)
    {
        using var connection = _database.Connection();
        var users = await connection.QueryAsync<Habbo, StoredSettings, Habbo>(
            "SELECT u.`id`, u.`username`, u.`motto`, u.`look`, u.`gender`, u.`last_online` AS LastOnlineAt, u.`credits`, us.`home_room`, us.`block_newfriends` as AllowFriendRequests, u.`account_created` AS AccountCreatedAt, u.`account_level` AS AccountLevel, us.`chat_preference`, us.`focus_preference`, us.`pets_muted` as AllowPetSpeech, us.`bots_muted` as AllowBotSpeech, u.`last_change` as LastNameChangedAt, us.`ignore_invites` as AllowMessengerInvites, u.`time_muted`, us.`allow_gifts`, us.`friend_bar_state` AS UiFlags, us.`disable_forced_effects`, us.`allow_mimic`, u.`bubble_id` as CustomBubbleId, s.`AchievementScore` as AchievementPoints, s.`groupid` as FavouriteGroupId, i.`trading_locked` AS TradingLockExpiresAt, us.`volume` AS Volume, us.`wired_menu_button` AS WiredMenuButton, us.`wired_inspect_button` AS WiredInspectButton, us.`wired_play_test` AS WiredPlayTest, us.`wired_whisper_disabled` AS WiredWhisperDisabled, us.`wired_show_all_notifications` AS WiredShowAllNotifications, us.`wired_ui_style` AS WiredUiStyle, us.`chat_font_size` AS ChatFontSize, us.`chat_mode` AS ChatMode, us.`chat_bubble_width` AS ChatBubbleWidth, us.`chat_scroll_speed` AS ChatScrollSpeed, us.`friend_online_indicator` AS FriendOnlineIndicator, us.`keyboard_layout` AS KeyboardLayout " +
            "FROM `users` u " +
            "INNER JOIN `users_settings` us ON us.user_id = u.id " +
            "LEFT JOIN `user_statistics` s ON u.id = s.id " +
            "LEFT JOIN `user_info` i ON u.id = i.user_id " +
            "WHERE u.`id` = @userId LIMIT 1",
            (user, settings) =>
            {
                user.ClientVolume = ParseVolumes(settings.Volume);
                user.WiredPreferences = new WiredAccountPreferences(settings.WiredMenuButton, settings.WiredInspectButton, settings.WiredPlayTest, settings.WiredWhisperDisabled, settings.WiredShowAllNotifications, settings.WiredUiStyle);
                user.ChatDisplay = new ChatDisplayPreferences(settings.ChatFontSize, settings.ChatMode, settings.ChatBubbleWidth, settings.ChatScrollSpeed, settings.FriendOnlineIndicator);
                user.KeyboardLayout = (KeyboardLayout)settings.KeyboardLayout;

                return user;
            },
            new { userId }, splitOn: "Volume");
        var habbo = users.SingleOrDefault();
        habbo?.Currencies.Load(UserCurrencyStore.Load(connection, userId));
        habbo?.SetRoomVisitRecorder(_roomVisits, _achievements);
        habbo?.SetHotelServices(_clients, _rooms, _buildersClub, _roomEntry, _roomData);

        return habbo;
    }

    private sealed record StoredSettings(string Volume, bool WiredMenuButton, bool WiredInspectButton, bool WiredPlayTest, bool WiredWhisperDisabled, bool WiredShowAllNotifications, string WiredUiStyle, sbyte ChatFontSize, sbyte ChatMode, sbyte ChatBubbleWidth, sbyte ChatScrollSpeed, sbyte FriendOnlineIndicator, sbyte KeyboardLayout);

    /// <summary>The system, furni and music volumes, then the wired volume only when the account has set one.</summary>
    internal static List<int> ParseVolumes(string? volume)
    {
        var stored = (volume ?? string.Empty).Split(',');

        return [.. stored.Take(4)
            .Select(value => int.TryParse(value, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed) && parsed is >= 0 and <= 100 ? parsed : 100)
            .Concat(Enumerable.Repeat(100, 3)).Take(Math.Max(3, Math.Min(4, stored.Length)))];
    }

    public async Task<List<Badge>> GetEquippedBadgesForUserAsync(int userId)
    {
        var allBadges = await _badgeManager.LoadBadgesForHabbo(userId);

        return allBadges.Where(b => b.Slot > 0).ToList();
    }
}
