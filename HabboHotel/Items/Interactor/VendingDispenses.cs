using System.Runtime.CompilerServices;
using Plus.HabboHotel.Rooms;

namespace Plus.HabboHotel.Items.Interactor;

/// <summary>
/// A used vending machine runs on its own timer, not on the room tick: it hands its item or effect over 1250 ms after the use and goes back to 0
/// at 1500 ms. A machine with an avatar effect goes back to 0 at 1500 ms too. A machine with neither goes back to 0 at 1000 ms.
/// A use while the machine is busy only adds a hand-over 1250 ms after that use.
/// </summary>
public sealed class VendingDispenses
{
    public const long HandItemMilliseconds = 1250;
    public const long ResetMilliseconds = 1500;
    public const long ResetWithoutGiftMilliseconds = 1000;
    private static readonly ConditionalWeakTable<Room, VendingDispenses> Rooms = new();
    private readonly Lock _gate = new();
    private readonly List<HandOver> _handOvers = [];
    private readonly List<Reset> _resets = [];

    public static VendingDispenses For(Room room) => Rooms.GetValue(room, _ => new());

    public bool HasPending
    {
        get
        {
            lock (_gate) {
                return _handOvers.Count > 0 || _resets.Count > 0;
            }
        }
    }

    public void Start(Item machine, int habboId, long nowMs)
    {
        var gift = machine.Definition.VendingIds.Count > 0 || machine.Definition.EffectId > 0;

        lock (_gate) {
            _resets.RemoveAll(reset => reset.Machine == machine);
            _resets.Add(new(machine, nowMs + (gift ? ResetMilliseconds : ResetWithoutGiftMilliseconds)));

            if (gift) {
                _handOvers.Add(new(machine, habboId, nowMs + HandItemMilliseconds));
            }
        }
    }

    public void AddHandOver(Item machine, int habboId, long nowMs)
    {
        lock (_gate) {
            _handOvers.Add(new(machine, habboId, nowMs + HandItemMilliseconds));
        }
    }

    /// <summary>The hand-overs that are due, then the machines whose reset to 0 is due.</summary>
    public (HandOver[] HandOvers, Item[] Resets) TakeDue(long nowMs)
    {
        lock (_gate) {
            var handOvers = _handOvers.Where(handOver => nowMs >= handOver.DueMs).ToArray();
            _handOvers.RemoveAll(handOver => nowMs >= handOver.DueMs);
            var resets = _resets.Where(reset => nowMs >= reset.DueMs).ToArray();
            _resets.RemoveAll(reset => nowMs >= reset.DueMs);

            return (handOvers, [.. resets.Select(reset => reset.Machine)]);
        }
    }

    public sealed record HandOver(Item Machine, int HabboId, long DueMs);

    private sealed record Reset(Item Machine, long DueMs);
}
