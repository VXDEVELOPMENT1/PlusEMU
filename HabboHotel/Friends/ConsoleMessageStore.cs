using Dapper;
using Plus.Database;

namespace Plus.HabboHotel.Friends;

public interface IConsoleMessageStore
{
    /// <summary>Logs the message and, for an offline recipient, queues it in the same transaction. Returns the log id.</summary>
    Task<int> Record(int senderId, int recipientId, ConsoleContent content, bool queueOffline);

    /// <summary>Up to <paramref name="limit"/> messages between both users with an id below <paramref name="beforeId"/> (0 for the newest), oldest first.</summary>
    Task<IReadOnlyList<ConsoleMessage>> History(int userId, int friendId, int beforeId, int limit);

    /// <summary>Removes and returns the messages queued for the user, oldest first.</summary>
    Task<IReadOnlyList<ConsoleMessage>> TakeOffline(int userId);
}

public sealed class ConsoleMessageStore(IDatabase database, TimeProvider clock) : IConsoleMessageStore
{
    public async Task<int> Record(int senderId, int recipientId, ConsoleContent content, bool queueOffline)
    {
        using var connection = database.Connection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        var row = new { senderId, recipientId, text = content.Text, habbiconId = content.HabbiconId, sentAt = clock.GetUtcNow().UtcDateTime };
        var id = await connection.QuerySingleAsync<int>(
            "INSERT INTO chatlogs_console (from_id, to_id, message, habbicon_id, timestamp) VALUES (@senderId, @recipientId, @text, @habbiconId, @sentAt); SELECT LAST_INSERT_ID();",
            row, transaction);

        if (queueOffline) {
            await connection.ExecuteAsync(
                "INSERT INTO messenger_offline_messages (to_id, from_id, message, timestamp, message_id) VALUES (@recipientId, @senderId, @text, @sentAt, @id)",
                new { row.recipientId, row.senderId, row.text, row.sentAt, id }, transaction);
        }

        transaction.Commit();

        return id;
    }

    // Each direction reads its own index range, so the page never scans the rest of the log.
    public async Task<IReadOnlyList<ConsoleMessage>> History(int userId, int friendId, int beforeId, int limit)
    {
        using var connection = database.Connection();
        var rows = await connection.QueryAsync<Row>("""
            SELECT c.id AS Id, c.from_id AS SenderId, u.username AS SenderName, u.look AS SenderFigure, c.message AS Text, c.habbicon_id AS HabbiconId, c.timestamp AS SentAt
            FROM (
                (SELECT id, from_id, message, habbicon_id, timestamp FROM chatlogs_console WHERE from_id = @userId AND to_id = @friendId AND id < @beforeId ORDER BY id DESC LIMIT @limit)
                UNION ALL
                (SELECT id, from_id, message, habbicon_id, timestamp FROM chatlogs_console WHERE from_id = @friendId AND to_id = @userId AND id < @beforeId ORDER BY id DESC LIMIT @limit)
            ) c
            LEFT JOIN users u ON u.id = c.from_id
            ORDER BY c.id DESC
            LIMIT @limit
            """, new { userId, friendId, beforeId = beforeId > 0 ? beforeId : int.MaxValue, limit });

        return Messages(rows.Reverse());
    }

    public async Task<IReadOnlyList<ConsoleMessage>> TakeOffline(int userId)
    {
        using var connection = database.Connection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        // Only the queue rows are locked, so a message that arrives during the read stays queued for the next login.
        var ids = (await connection.QueryAsync<int>("SELECT id FROM messenger_offline_messages WHERE to_id = @userId ORDER BY id FOR UPDATE", new { userId }, transaction)).ToArray();

        if (ids.Length == 0) {
            return [];
        }

        var rows = await connection.QueryAsync<Row>("""
            SELECT COALESCE(o.message_id, 0) AS Id, o.from_id AS SenderId, u.username AS SenderName, u.look AS SenderFigure, o.message AS Text, COALESCE(c.habbicon_id, 0) AS HabbiconId, o.timestamp AS SentAt
            FROM messenger_offline_messages o
            LEFT JOIN chatlogs_console c ON c.id = o.message_id
            LEFT JOIN users u ON u.id = o.from_id
            WHERE o.id IN @ids
            ORDER BY o.id
            """, new { ids }, transaction);
        await connection.ExecuteAsync("DELETE FROM messenger_offline_messages WHERE id IN @ids", new { ids }, transaction);
        transaction.Commit();

        return Messages(rows);
    }

    private IReadOnlyList<ConsoleMessage> Messages(IEnumerable<Row> rows)
    {
        var now = clock.GetUtcNow();

        return rows.Select(row => new ConsoleMessage(row.Id, row.SenderId, row.SenderName ?? string.Empty, row.SenderFigure ?? string.Empty,
            new ConsoleContent(row.Text, row.HabbiconId), MessengerTime.SecondsBetween(now, row.SentAt))).ToList();
    }

    private sealed class Row
    {
        public int Id { get; init; }
        public int SenderId { get; init; }
        public string? SenderName { get; init; }
        public string? SenderFigure { get; init; }
        public string Text { get; init; } = string.Empty;
        public int HabbiconId { get; init; }
        public DateTimeOffset? SentAt { get; init; }
    }
}
