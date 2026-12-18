using Plus.HabboHotel.Rooms;

namespace Plus.HabboHotel.Items.Interactor;

// The near-click branch of OnTrigger, callable once the user has reached the approach tile.
public interface IApproachInteractor
{
    int ActionKind { get; }
    bool StartFromApproach(Item item, RoomUser user);

    /// <summary>True when a use by this user now only walks the user to the furni.</summary>
    bool Approaches(Item item, RoomUser user) => false;

    /// <summary>True when a walk to the furni still ends in a use after the furni's state changed during the walk.</summary>
    bool KeepsUseOnStateChange => false;
}
