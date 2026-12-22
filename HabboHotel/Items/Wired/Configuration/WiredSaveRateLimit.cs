using System.Runtime.CompilerServices;
using Plus.HabboHotel.GameClients;

namespace Plus.HabboHotel.Items.Wired.Configuration;

/// <summary>
/// Keeps one save per 200 ms slot for each session and each save type.
/// The slots sit on a fixed grid of Unix time, so a refused save does not move them.
/// </summary>
internal sealed class WiredSaveRateLimit(TimeProvider clock)
{
    private const long SlotMilliseconds = 200;

    private readonly ConditionalWeakTable<GameClient, Dictionary<WiredBoxCategory, long>> _lastSlots = new();

    /// <summary>True when the session already saved a box of this type in the current slot.</summary>
    public bool Refuse(GameClient session, WiredBoxCategory envelope)
    {
        var slot = clock.GetUtcNow().ToUnixTimeMilliseconds() / SlotMilliseconds;
        var lastSlots = _lastSlots.GetOrCreateValue(session);

        lock (lastSlots) {
            if (lastSlots.TryGetValue(envelope, out var last) && last == slot) {
                return true;
            }

            lastSlots[envelope] = slot;

            return false;
        }
    }
}
