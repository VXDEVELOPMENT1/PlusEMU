using System.Diagnostics.CodeAnalysis;
using Plus.HabboHotel.Permissions;
using System.Collections.Concurrent;
using System.Text;
using Dapper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plus.Communication.Packets;
using Plus.Core;
using Plus.Communication.Packets.Outgoing.Notifications;
using Plus.Database;
using Plus.HabboHotel.Users.Messenger;
using Plus.Utilities;

namespace Plus.HabboHotel.GameClients;

public class GameClientManager : IGameClientManager
{
    private readonly IDatabase _database;
    private readonly ILogger<GameClientManager> _logger;
    private readonly TimeProvider _clock;
    private readonly TimeSpan _pingInterval;
    private readonly int _maxUnansweredPings;
    private long _lastPingCheck;

    private readonly ConcurrentDictionary<Guid, GameClient> _clients;

    private readonly ConcurrentDictionary<int, GameClient> _userIdRegister;
    private readonly ConcurrentDictionary<string, GameClient> _usernameRegister;
    private readonly object _usernameSync = new();

    public GameClientManager(IDatabase database, ILogger<GameClientManager> logger, IOptions<ConnectionCheckConfiguration>? connectionCheck = null,
        TimeProvider? clock = null)
    {
        _database = database;
        _logger = logger;
        _clients = new();
        _userIdRegister = new();
        _usernameRegister = new();
        _clock = clock ?? TimeProvider.System;
        var defaults = new ConnectionCheckConfiguration();
        var check = connectionCheck?.Value ?? defaults;
        // A zero or negative setting would disconnect every client right after login.
        _pingInterval = TimeSpan.FromSeconds(check.PingIntervalSeconds >= 1 ? check.PingIntervalSeconds : defaults.PingIntervalSeconds);
        _maxUnansweredPings = check.MaxUnansweredPings >= 1 ? check.MaxUnansweredPings : defaults.MaxUnansweredPings;
        _lastPingCheck = _clock.GetTimestamp();
    }

    public int Count => _clients.Count;

    public ICollection<GameClient> GetClients => _clients.Values;

    public void OnCycle() => PingClients();

    public GameClient? GetClientByUserId(int userId) => _userIdRegister.TryGetValue(userId, out var client) ? client : null;

    public GameClient? GetClientByUsername(string username)
    {
        lock (_usernameSync) {
            return _usernameRegister.TryGetValue(username.ToLowerInvariant(), out var client) ? client : null;
        }
    }

    public bool TryGetClient(Guid clientId, [NotNullWhen(true)] out GameClient? client) => _clients.TryGetValue(clientId, out client);

    public bool TryChangeClientUsername(GameClient client, string oldUsername, string newUsername, Func<bool> persist)
    {
        var oldKey = oldUsername.ToLowerInvariant();
        var newKey = newUsername.ToLowerInvariant();

        lock (_usernameSync) {
            if (!_usernameRegister.TryGetValue(oldKey, out var registered) || !ReferenceEquals(registered, client)) {
                return false;
            }

            if (oldKey == newKey) {
                return persist();
            }

            if (_usernameRegister.ContainsKey(newKey)) {
                return false;
            }

            if (!_usernameRegister.TryAdd(newKey, client)) {
                return false;
            }

            try {
                if (!persist()) {
                    _usernameRegister.TryRemove(new KeyValuePair<string, GameClient>(newKey, client));

                    return false;
                }
            }
            catch {
                _usernameRegister.TryRemove(new KeyValuePair<string, GameClient>(newKey, client));
                throw;
            }

            return _usernameRegister.TryRemove(new KeyValuePair<string, GameClient>(oldKey, client));
        }
    }

    public async Task<string> GetNameById(int id)
    {
        var client = GetClientByUserId(id);

        if (client != null) {
            return client.GetHabbo().Username;
        }

        using var connection = _database.Connection();

        return await connection.QuerySingleOrDefaultAsync<string>("SELECT username FROM users WHERE id = @id LIMIT 1", new { id });
    }

    public IEnumerable<GameClient> GetClientsById(Dictionary<int, MessengerBuddy>.KeyCollection users)
    {
        foreach (var id in users) {
            var client = GetClientByUserId(id);

            if (client != null) {
                yield return client;
            }
        }
    }

    public void StaffAlert(IServerPacket message, int exclude = 0)
    {
        foreach (var client in GetClients.ToList()) {
            if (client == null || client.GetHabbo() == null) {
                continue;
            }

            if (!client.GetHabbo().Access.Can(PermissionKeys.StaffReceiveAlerts) || client.GetHabbo().Id == exclude) {
                continue;
            }

            client.Send(message);
        }
    }

    public void ModAlert(string message)
    {
        foreach (var client in GetClients.ToList()) {
            if (client == null || client.GetHabbo() == null) {
                continue;
            }

            if (client.GetHabbo().Access.Can(PermissionKeys.ModerationTool) && !client.GetHabbo().Access.Can(PermissionKeys.StaffIgnoreModAlert)) {
                try {
                    //client.SendWhisper(message, 5);
                }
                catch { }
            }
        }
    }

    public void DoAdvertisingReport(GameClient reporter, GameClient target)
    {
        if (reporter == null || target == null || reporter.GetHabbo() == null || target.GetHabbo() == null) {
            return;
        }

        var builder = new StringBuilder();
        builder.Append("New report submitted!\r\r");
        builder.Append($"Reporter: {reporter.GetHabbo().Username}\r");
        builder.Append($"Reported User: {target.GetHabbo().Username}\r\r");
        builder.Append($"{target.GetHabbo().Username}s last 10 messages:\r\r");

        using (var connection = _database.Connection()) {
            var logs = connection.Query<string>(
                "SELECT message FROM chatlogs WHERE user_id=@userId ORDER BY id DESC LIMIT 10",
                new { userId = target.GetHabbo().Id });
            var number = 11;

            foreach (var message in logs) {
                number -= 1;
                builder.Append($"{number}: {message}\r");
            }
        }

        foreach (var client in GetClients.ToList()) {
            if (client == null || client.GetHabbo() == null) {
                continue;
            }

            if (client.GetHabbo().Access.Can(PermissionKeys.ModerationTool) && !client.GetHabbo().Access.Can(PermissionKeys.StaffIgnoreAdvertisementReports)) {
                client.Send(new MOTDNotificationComposer(StringCharFilter.WithoutMarkup(builder.ToString())));
            }
        }
    }


    public void SendPacket(IServerPacket packet, PermissionDefinition? permission = null)
    {
        foreach (var client in _clients.Values.ToList()) {
            if (client == null || client.GetHabbo() == null) {
                continue;
            }

            if (permission != null && !client.GetHabbo().Access.Can(permission.Key)) {
                continue;
            }

            client.Send(packet);
        }
    }

    public void LogClonesOut(int userId)
    {
        var client = GetClientByUserId(userId);

        if (client != null) {
            client.Disconnect();
        }
    }

    public void RegisterClient(GameClient client, int userId, string username)
    {
        lock (_usernameSync) {
            _usernameRegister[username.ToLowerInvariant()] = client;
        }

        if (_userIdRegister.ContainsKey(userId)) {
            _userIdRegister[userId] = client;
        }
        else {
            _userIdRegister.TryAdd(userId, client);
        }

        _clients[client.Id] = client;
    }

    public void UnregisterClient(GameClient? client, int userId, string username)
    {
        if (client != null) {
            _clients.TryRemove(client.Id, out _);
        }

        if (_userIdRegister.TryGetValue(userId, out var byId) && CanDropRegistration(client, byId)) {
            _userIdRegister.TryRemove(new KeyValuePair<int, GameClient>(userId, byId));
        }

        lock (_usernameSync) {
            if (username != null && _usernameRegister.TryGetValue(username.ToLowerInvariant(), out var byName) && CanDropRegistration(client, byName)) {
                _usernameRegister.TryRemove(new KeyValuePair<string, GameClient>(username.ToLowerInvariant(), byName));
            }
        }
    }

    private bool CanDropRegistration(GameClient? client, GameClient stored)
    {
        if (ReferenceEquals(stored, client)) {
            return true;
        }

        if (client != null) {
            return false;
        }

        return !_clients.TryGetValue(stored.Id, out var live) || !ReferenceEquals(live, stored);
    }

    public void CloseAll()
    {
        foreach (var client in GetClients.ToList()) {
            if (client.GetHabbo() != null) {
                try {
                    client.GetHabbo().Save();
                    ConsoleWindow.Clear();
                    _logger.LogInformation("<<- SERVER SHUTDOWN ->> IVNENTORY IS SAVING");
                }
                catch { }
            }
        }

        _logger.LogInformation("Done saving users inventory!");
        _logger.LogInformation("Closing server connections...");

        //try
        //{
        //    foreach (var client in GetClients.ToList())
        //    {
        //        try
        //        {
        //            client.Dispose();
        //        }
        //        catch { }
        //        Console.Clear();
        //        Log.Info("<<- SERVER SHUTDOWN ->> CLOSING CONNECTIONS");
        //    }
        //}
        //catch (Exception e)
        //{
        //    ExceptionLogger.LogException(e);
        //}
        if (_clients.Count > 0) {
            _clients.Clear();
        }

        _logger.LogInformation("Connections closed!");
    }

    /// <summary>
    /// Pings every logged-in client each interval and disconnects one that left too many pings unanswered,
    /// so a connection that died without a close does not keep the user online.
    /// </summary>
    private void PingClients()
    {
        if (_clock.GetElapsedTime(_lastPingCheck) < _pingInterval) {
            return;
        }

        foreach (var entry in _clients) {
            var client = entry.Value;

            try {
                if (!client.TryPing(_maxUnansweredPings)) {
                    _logger.LogInformation("Disconnecting user {UserId}: {Pings} pings got no answer", client.GetHabbo()?.Id, _maxUnansweredPings);
                    client.Disconnect();
                }
            }
            catch (Exception exception) {
                _logger.LogWarning(exception, "Failed to ping connection {ConnectionId}", client.Id);
            }
        }

        _lastPingCheck = _clock.GetTimestamp();
    }
}
