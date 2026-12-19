using System.Text;

namespace Plus.HabboHotel.Rooms.Instance;

public class FilterComponent
{
    private const int MaxWordLength = 15;
    private const int MaxWords = 100;

    private Room _instance;
    private readonly IRoomFilterStore _store;

    internal FilterComponent(Room instance, IRoomFilterStore store)
    {
        _instance = instance;
        _store = store;
    }

    public bool AddFilter(string word)
    {
        var words = _instance.WordFilterList;

        if (word.Length is 0 or > MaxWordLength || words.Count >= MaxWords || words.Contains(word, StringComparer.OrdinalIgnoreCase)) {
            return false;
        }

        _store.Add(_instance.Id, word);
        _instance.WordFilterList = [.. words, word];

        return true;
    }

    public bool RemoveFilter(string word)
    {
        var words = _instance.WordFilterList;

        if (!words.Contains(word)) {
            return false;
        }

        _store.Remove(_instance.Id, word);
        _instance.WordFilterList = [.. words.Where(existing => existing != word)];

        return true;
    }

    // Words match the original text only, so a replacement is never matched again.
    public string CheckMessage(string message)
    {
        var words = _instance.WordFilterList;
        var result = new StringBuilder(message.Length);

        for (var i = 0; i < message.Length;) {
            var match = 0;

            foreach (var word in words) {
                if (word.Length > match && message.AsSpan(i).StartsWith(word, StringComparison.OrdinalIgnoreCase)) {
                    match = word.Length;
                }
            }

            if (match > 0) {
                result.Append("Bobba");
                i += match;
            }
            else {
                result.Append(message[i++]);
            }
        }

        return result.ToString().TrimEnd(' ');
    }

    public void Cleanup()
    {
        _instance = null;
    }
}
