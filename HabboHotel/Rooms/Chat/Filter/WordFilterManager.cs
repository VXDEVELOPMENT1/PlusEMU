using Dapper;
using Plus.Core;
using Plus.Database;
using Plus.Utilities;

namespace Plus.HabboHotel.Rooms.Chat.Filter;

public sealed class WordFilterManager : IWordFilterManager, IStartable
{
    private readonly IDatabase _database;
    private List<WordFilter> _filteredWords = [];

    public WordFilterManager(IDatabase database)
    {
        _database = database;
    }

    public int StartOrder => 20;
    public Task Start() => Load();
    public void Init() => Load().GetAwaiter().GetResult();

    private async Task Load()
    {
        using var connection = _database.Connection();
        var filters = await connection.QueryAsync<WordFilter>("SELECT word, replacement, strict, bannable FROM wordfilter");
        _filteredWords = filters.Where(filter => filter.Word.Length > 0).ToList();
    }

    public string CheckMessage(string message)
    {
        foreach (var filter in _filteredWords) {
            if (!message.Contains(filter.Word, StringComparison.OrdinalIgnoreCase)) {
                continue;
            }

            message = filter.IsStrict
                ? message.Replace(filter.Word, filter.Replacement, StringComparison.OrdinalIgnoreCase)
                : string.Join(' ', message.Split(' ').Select(word => word.Equals(filter.Word, StringComparison.OrdinalIgnoreCase) ? filter.Replacement : word));
        }

        return message.TrimEnd(' ');
    }

    public bool CheckBannedWords(string message)
    {
        message = message.Replace(" ", "").Replace(".", "").Replace("_", "").ToLower();

        foreach (var filter in _filteredWords) {
            if (!filter.IsBannable) {
                continue;
            }

            if (message.Contains(filter.Word, StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
        }

        return false;
    }

    public bool IsFiltered(string message)
    {
        foreach (var filter in _filteredWords) {
            if (message.Contains(filter.Word, StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
        }

        return false;
    }
}
