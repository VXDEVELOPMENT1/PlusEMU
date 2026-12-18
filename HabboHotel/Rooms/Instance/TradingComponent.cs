using System.Diagnostics.CodeAnalysis;
using System.Collections.Concurrent;
using Plus.HabboHotel.Rooms.Trading;
using Plus.Core.Settings;

namespace Plus.HabboHotel.Rooms.Instance;

public class TradingComponent
{
    private readonly ConcurrentDictionary<int, Trade> _activeTrades;
    private readonly Room _instance;
    private int _currentId;
    private readonly Lock _startSync = new();

    internal TradingComponent(Room instance, ITradeStore store, ISettingsManager settings)
    {
        _currentId = 1;
        _instance = instance;
        _activeTrades = new();
        _store = store;
        _settings = settings;
    }
    private readonly ITradeStore _store;
    private readonly ISettingsManager _settings;

    public bool StartTrade(RoomUser player1, RoomUser player2, [NotNullWhen(true)] out Trade? trade)
    {
        lock (_startSync) {
            if (player1.IsTrading || player2.IsTrading) {
                trade = null;

                return false;
            }

            trade = new(++_currentId, player1, player2, _instance, _store, _settings);

            return _activeTrades.TryAdd(trade.Id, trade);
        }
    }

    public bool TryGetTrade(int tradeId, [NotNullWhen(true)] out Trade? trade) => _activeTrades.TryGetValue(tradeId, out trade);

    public bool RemoveTrade(int id)
    {
        Trade? trade = null;

        return _activeTrades.TryRemove(id, out trade);
    }

    public void Cleanup()
    {
        foreach (var trade in _activeTrades.Values) {
            foreach (var user in trade.Users) {
                if (user == null || user.RoomUser == null) {
                    continue;
                }

                trade.EndTrade(user.RoomUser.HabboId);
            }
        }
    }
}
