using Dapper;
using Plus.Database;
using Plus.HabboHotel.GameClients;

namespace Plus.HabboHotel.Users;

public interface IUserPersistenceService
{
    void Save(Habbo habbo);

    /// <summary>Marks the account online for a session that just registered, unless it already closed or was replaced.</summary>
    void MarkOnline(GameClient session, int userId);

    void SetProfileValue(int userId, string column, object? value);
}

public sealed class UserPersistenceService(IDatabase database, TimeProvider clock, IGameClientManager clients) : IUserPersistenceService
{
    // A replaced session logs out off-thread while its successor logs in. The online flag is written under one lock
    // per account together with the registered-session check, so the older logout never clears the newer login.
    private readonly object[] _presence = Enumerable.Range(0, 64).Select(_ => new object()).ToArray();

    public void Save(Habbo habbo)
    {
        lock (Presence(habbo.Id)) {
            SaveCore(habbo);
        }
    }

    public void MarkOnline(GameClient session, int userId)
    {
        lock (Presence(userId)) {
            if (session.Closed.IsCancellationRequested || !ReferenceEquals(clients.GetClientByUserId(userId), session)) {
                return;
            }

            using var connection = database.Connection();
            connection.Execute("UPDATE `users` SET `online` = true WHERE `id` = @userId", new { userId });
        }
    }

    private object Presence(int userId) => _presence[(uint)userId % (uint)_presence.Length];

    private void SaveCore(Habbo habbo)
    {
        // A session whose statistics never loaded must not overwrite the saved row with nothing.
        var stats = habbo.HabboStats ?? throw new InvalidOperationException($"User {habbo.Id} has no loaded statistics to save.");
        // A newer session of this account owns the online flag; its own logout clears it.
        var replaced = clients.GetClientByUserId(habbo.Id) is { } current && !ReferenceEquals(current, habbo.Client);
        var now = clock.GetUtcNow();
        using var connection = database.Connection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            "UPDATE `users` SET `online` = `online` AND @replaced, `last_online` = @now, `credits` = IF(@uncertain, `credits`, @Credits), " +
            "`time_muted` = @TimeMuted, `bubble_id` = @CustomBubbleId WHERE `id` = @Id; " +
            "UPDATE `users_settings` SET `home_room` = @HomeRoom, `friend_bar_state` = @UiFlags WHERE `user_id` = @Id; " +
            "UPDATE `user_statistics` SET `roomvisits` = @RoomVisits, `onlineTime` = `onlineTime` + @SessionSeconds, " +
            "`respect` = @Respect, `respectGiven` = @RespectGiven, " +
            "`dailyRespectPoints` = @DailyRespectPoints, `dailyPetRespectPoints` = @DailyPetRespectPoints, " +
            "`AchievementScore` = @AchievementPoints, `quest_id` = @QuestId, " +
            "`groupid` = @FavouriteGroupId WHERE `id` = @Id",
            new
            {
                habbo.Id,
                habbo.Credits,
                uncertain = habbo.CurrencyPersistenceUncertain,
                habbo.TimeMuted,
                habbo.CustomBubbleId,
                habbo.HomeRoom,
                habbo.UiFlags,
                stats.RoomVisits,
                SessionSeconds = Math.Max(0L, (long)(now - habbo.SessionStartedAt).TotalSeconds),
                stats.Respect,
                stats.RespectGiven,
                stats.DailyRespectPoints,
                stats.DailyPetRespectPoints,
                stats.AchievementPoints,
                stats.QuestId,
                stats.FavouriteGroupId,
                now = now.UtcDateTime,
                replaced
            }, transaction);

        if (!habbo.CurrencyPersistenceUncertain) {
            UserCurrencyStore.SetMany(connection, habbo.Id, habbo.Currencies.Snapshot(), transaction);
        }

        // Achievement progress without a level-up is only kept in memory until the session is saved; levels are written when unlocked.
        var achievements = habbo.Achievements.Values.Where(achievement => achievement.ProgressUnsaved).ToList();

        if (achievements.Count > 0) {
            connection.Execute(
                "INSERT INTO `user_achievements` (`userid`,`group`,`level`,`progress`) VALUES (@UserId, @Group, @Level, @Progress) " +
                "ON DUPLICATE KEY UPDATE `progress` = VALUES(`progress`)",
                achievements.Select(achievement => new { UserId = habbo.Id, Group = achievement.AchievementGroup, achievement.Level, achievement.Progress }),
                transaction);
        }

        transaction.Commit();

        foreach (var achievement in achievements) {
            achievement.ProgressUnsaved = false;
        }
    }

    public void SetProfileValue(int userId, string column, object? value)
    {
        if (column is not ("username" or "last_change" or "bubble_id")) {
            throw new ArgumentOutOfRangeException(nameof(column));
        }

        using var connection = database.Connection();
        connection.Execute($"UPDATE `users` SET `{column}` = @value WHERE `id` = @userId", new { value, userId });
    }
}
