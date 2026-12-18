using System.Drawing;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.PathFinding;

namespace Plus.HabboHotel.Items.Interactor;

public class InteractorVendor : IFurniInteractor, IApproachInteractor
{
    public int ActionKind => ApproachActionKind.VendingMachine;

    public void OnPlace(GameClient? session, Item item)
    {
        var itemRoom = item.GetRoom();

        if (itemRoom == null) {
            return;
        }

        item.LegacyDataString = "0";
        item.UpdateNeeded = true;
    }

    public void OnRemove(GameClient? session, Item item)
    {
        var itemRoom = item.GetRoom();

        if (itemRoom == null) {
            return;
        }

        item.LegacyDataString = "0";
    }

    public void OnTrigger(GameClient? session, Item item, int request, bool hasRights)
    {
        var itemRoom = item.GetRoom();

        if (itemRoom == null) {
            return;
        }

        if (!Serves(item) || session == null) {
            return;
        }

        var user = itemRoom.GetRoomUserManager().GetRoomUserByHabbo(session.GetHabbo().Id);

        if (user == null) {
            return;
        }

        if (!Gamemap.TilesTouching(user.X, user.Y, item.GetX, item.GetY)) {
            if (ApproachTile(itemRoom, item, user) is { } tile) {
                user.ApproachItem(item, ActionKind, tile);
            }

            return;
        }

        Serve(itemRoom, item, user, session.GetHabbo().Id);
    }

    public bool Approaches(Item item, RoomUser user) => Serves(item) && !Gamemap.TilesTouching(user.X, user.Y, item.GetX, item.GetY)
        && item.GetRoom() is { } room && ApproachTile(room, item, user) != null;

    public bool KeepsUseOnStateChange => true;

    public bool StartFromApproach(Item item, RoomUser user)
    {
        if (!Serves(item) || user.GetClient()?.GetHabbo() is not { } habbo || item.GetRoom() is not { } room) {
            return false;
        }

        if (!Gamemap.TilesTouching(user.X, user.Y, item.GetX, item.GetY)) {
            return false;
        }

        Serve(room, item, user, habbo.Id);

        return true;
    }

    // The front tile when a user can stand on it, else the free neighbour tile nearest to the user.
    private static Point? ApproachTile(Room room, Item item, RoomUser user)
    {
        var map = room.GetGameMap();
        var front = item.SquareInFront;

        return map.ValidTile(front.X, front.Y) && map.SquareIsOpen(front.X, front.Y, false) && !map.SquareHasUsers(front.X, front.Y)
            ? front
            : map.NearestTouchingTile(item, user.X, user.Y, true);
    }

    private static bool IsIdle(Item item)
        => item.LegacyDataString != "1" && item.InteractingUser == 0;

    // A busy machine with a hand item still serves: the user gets the item and the running cycle does not change.
    private static bool Serves(Item item) => IsIdle(item) || item.Definition.VendingIds.Count > 0;

    private static void Serve(Room room, Item item, RoomUser user, int habboId)
    {
        if (IsIdle(item)) {
            StartDispensing(room, item, user, habboId);
        }
        else {
            room.GetWired().AddVendingHandOver(item, habboId);
        }
    }

    private static void StartDispensing(Room room, Item item, RoomUser user, int habboId)
    {
        item.InteractingUser = habboId;
        var towards = Rotation.Calculate(user.X, user.Y, item.GetX, item.GetY);

        // A user who stands still and faces the machine gets no status update.
        if (user.IsWalking || user.Movement.HasIntent) {
            user.ClearMovement(true);
        }

        if (user.RotBody != towards || user.RotHead != towards) {
            user.SetRot(towards, false);
        }

        item.LegacyDataString = "1";
        item.UpdateState(false, false);
        room.SendObjectData(item, "1", false);
        room.GetWired().StartVending(item, habboId);
    }

    public static void HandOver(Room room, Item item, int habboId)
    {
        if (room.GetRoomUserManager().GetRoomUserByHabbo(habboId) is not { } user) {
            return;
        }

        if (item.Definition.VendingIds.Count > 0) {
            user.CarryItem(item.Definition.VendingIds[Random.Shared.Next(item.Definition.VendingIds.Count)]);
        }
        else if (item.Definition.EffectId > 0) {
            user.PendingVendingEffect = item.Definition.EffectId;
        }
    }

    public static void Finish(Room room, Item item)
    {
        item.InteractingUser = 0;
        item.LegacyDataString = "0";
        item.UpdateState(false, false);
        room.SendObjectData(item, "0", false);
    }

    public void OnWiredTrigger(Item item) { }
}
