using Plus.Communication.Packets.Outgoing.Rooms.Avatar;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired.Modern.Actions;

namespace Plus.HabboHotel.Rooms.PathFinding;

/// <summary>
/// The effect furni a user holds from the walk on to the walk off, with the hand item of the walk on.
/// Since is null when the furni was moved under the user, so the stay gives no achievement.
/// </summary>
internal sealed record EffectFurniStay(Item Furni, DateTimeOffset? Since, int HandItem, int HandItemTicks);

// A player on a standing effect furni, such as the Gym Trampoline, wears its effect, just like Habbo. The furni shows 1 from the last walk on
// to the next walk off, and the player carries the hand item of the walk on again at the walk off. Bots and pets change nothing.
internal static class EffectFurni
{
    private const string Treadmill = "olympics_c16_treadmill";
    private const string CrossTrainer = "olympics_c16_crosstrainer";

    private static readonly Dictionary<string, string> Achievements = new(StringComparer.Ordinal)
    {
        ["olympics_c16_trampoline"] = "ACH_Trampolinist",
        [Treadmill] = "ACH_Jogger",
        [CrossTrainer] = "ACH_CrossTrainer"
    };

    private static bool IsEffectFurni(Item item) => item.Definition.InteractionType == InteractionType.StandingEffect && item.Definition.EffectId > 0;

    private static bool IsPlayer(RoomUser user) => !user.IsBot && user.Temporary == null;

    // Runs in the tick that announces the step. A step that stays on the same furni is no walk off and no walk on.
    internal static void Step(Room room, RoomUser user, IReadOnlyCollection<Item> origin, IReadOnlyCollection<Item> landing)
        => Transfer(room, user, landing, origin);

    // A user put on another tile without a step walks off the held furni and onto the furni of the new tile.
    internal static void Placed(Room room, RoomUser user)
        => Transfer(room, user, SurfaceContacts.Of(room, user, room.GetGameMap().GetCoordinatedItems(new(user.X, user.Y))), []);

    // A Wired teleport changes the furni in the tick where the user leaves the old tile, before the landing.
    internal static void Teleporting(Room room, RoomUser user, int x, int y)
    {
        var map = room.GetGameMap();
        var grid = map.Navigation?.Grid;
        var slot = SurfaceContacts.ContactSlot(grid, x, y, null, map.SqAbsoluteHeight(x, y));
        Transfer(room, user, SurfaceContacts.Filter(grid, x, y, slot, map.GetCoordinatedItems(new(x, y))), []);
    }

    private static void Transfer(Room room, RoomUser user, IReadOnlyCollection<Item> landing, IReadOnlyCollection<Item> origin)
    {
        if (!IsPlayer(user)) {
            return;
        }

        var next = landing.FirstOrDefault(IsEffectFurni);

        if (user.EffectFurniStay is { } stay) {
            if (ReferenceEquals(stay.Furni, next)) {
                return;
            }

            WalkOff(room, user, stay);
        }

        if (next != null && !origin.Contains(next)) {
            WalkOn(room, user, next);
        }
    }

    private static void WalkOn(Room room, RoomUser user, Item item)
    {
        SetState(room, item, "1");
        user.EffectFurniStay = new(item, room.InteractionClock.GetUtcNow(), user.CarryItemId, user.CarryTimer);
        FaceConsole(user);

        if (user.CarryItemId > 0) {
            user.CarryItem(0);
        }

        user.EffectAfterStatus = item.Definition.EffectId;
    }

    // The data and the CarryObject change only when the furni still shows 1, or when the hand item changes.
    private static void WalkOff(Room room, RoomUser user, EffectFurniStay stay)
    {
        var item = stay.Furni;
        var handChanged = user.CarryItemId != stay.HandItem;
        user.EffectFurniStay = null;
        user.CarryItemId = stay.HandItem;
        user.CarryTimer = stay.HandItemTicks;

        if (item.LegacyDataString == "1") {
            SetState(room, item, "0");
            room.SendPacket(new CarryObjectComposer(user.VirtualId, user.CarryItemId));
        }
        else if (handChanged) {
            room.SendPacket(new CarryObjectComposer(user.VirtualId, user.CarryItemId));
        }

        EndEffect(room, user, item);

        if (stay.Since is { } since && Achievements.TryGetValue(item.Definition.ItemName, out var achievement)
            && (int)(room.InteractionClock.GetUtcNow() - since).TotalMinutes is var minutes and > 0) {
            user.AchievementAfterStatus = (achievement, minutes);
        }
    }

    // A player moved the furni, or Wired did. The users it leaves lose the hand item of the walk on and get no achievement.
    internal static void Moved(Room room, Item item, IReadOnlyCollection<RoomUser> before, IReadOnlyCollection<RoomUser> after)
    {
        if (!IsEffectFurni(item)) {
            return;
        }

        var left = room.GetRoomUserManager().GetUserList().Where(user => ReferenceEquals(user.EffectFurniStay?.Furni, item) && !after.Contains(user)).ToList();
        var reached = after.Where(user => IsPlayer(user) && !before.Contains(user) && user.EffectFurniStay == null).ToList();

        if (left.Count > 0) {
            SetState(room, item, "0");
        }

        foreach (var user in left) {
            user.EffectFurniStay = null;
            EndEffect(room, user, item);
        }

        if (reached.Count > 0) {
            SetState(room, item, "1");
        }

        foreach (var user in reached) {
            user.EffectFurniStay = new(item, null, user.CarryItemId, user.CarryTimer);

            if (user.CarryItemId > 0) {
                user.CarryItem(0);
            }

            user.EffectAfterStatus = item.Definition.EffectId;
        }
    }

    // Runs once the furni has left the room. It comes back at 0.
    internal static void PickedUp(Room room, Item item)
    {
        if (!IsEffectFurni(item)) {
            return;
        }

        foreach (var user in room.GetRoomUserManager().GetUserList().Where(user => ReferenceEquals(user.EffectFurniStay?.Furni, item))) {
            user.EffectFurniStay = null;
            EndEffect(room, user, item);
        }

        item.LegacyDataString = "0";
    }

    // The others see the furni go back to 0 and no hand item. The effect does not come back with the next room entry.
    internal static void Leave(Room room, RoomUser user)
    {
        if (user.EffectFurniStay is { } stay) {
            user.EffectFurniStay = null;

            if (stay.Furni.LegacyDataString == "1") {
                SetState(room, stay.Furni, "0");
                room.SendPacket(new CarryObjectComposer(user.VirtualId, 0));
            }

            if (user.GetClient()?.GetHabbo()?.Effects is { } effects && effects.CurrentEffect == stay.Furni.Definition.EffectId) {
                effects.CurrentEffect = 0;
            }
        }

        user.EffectAfterStatus = null;
        user.AchievementAfterStatus = null;
        user.EffectViewers.Clear();
    }

    internal static void FaceConsole(RoomUser user)
    {
        if (user.EffectFurniStay?.Furni is { Definition.ItemName: Treadmill or CrossTrainer } item
            && (user.RotHead != item.Rotation || user.RotBody != item.Rotation)) {
            user.RotHead = user.RotBody = item.Rotation;
            user.UpdateNeeded = true;
        }
    }

    // The effect goes out after the status update of the tick, and a dance goes on. During a Wired teleport it waits for the end of the glow.
    internal static void AfterStatus(Room room, RoomUser user)
    {
        var sent = false;

        if (user.EffectAfterStatus is { } effect) {
            user.EffectAfterStatus = null;

            if (!WiredTemporaryEffects.For(room).RestoreTo(user, effect) && user.GetClient()?.GetHabbo()?.Effects is { } effects
                && effects.CurrentEffect != effect) {
                effects.ApplyEffect(effect, 0, stopsDance: false);
                sent = true;
            }
        }

        while (user.EffectViewers.TryDequeue(out var viewer)) {
            if (!sent && user.CurrentEffect > 0) {
                viewer.Send(new AvatarEffectComposer(user.VirtualId, user.CurrentEffect));
            }
        }

        if (user.AchievementAfterStatus is { } achievement && user.GetClient() is { } client) {
            user.AchievementAfterStatus = null;
            room.Achievements.ProgressAchievement(client, achievement.Group, achievement.Amount);
        }
    }

    // A user on an effect furni who wears its effect cannot take the effect off.
    internal static bool HoldsEffect(RoomUser user)
        => user.EffectFurniStay is { } stay && user.CurrentEffect == stay.Furni.Definition.EffectId;

    internal static List<RoomUser> UsersOn(Room room, Item item)
        => [.. room.GetRoomUserManager().GetUserList().Where(user => user.X == item.GetX && user.Y == item.GetY
            || item.GetAffectedTiles.Values.Any(tile => tile.X == user.X && tile.Y == user.Y))];

    private static void SetState(Room room, Item item, string state)
    {
        if (item.LegacyDataString == state) {
            return;
        }

        item.LegacyDataString = state;
        room.SendObjectData(item, state, false);
    }

    // The effect ends only when the user still wears the effect of the furni, or will wear it once a teleport glow ends.
    private static void EndEffect(Room room, RoomUser user, Item item)
    {
        if ((user.EffectAfterStatus ?? WiredTemporaryEffects.For(room).RestoresTo(user) ?? user.CurrentEffect) == item.Definition.EffectId) {
            user.EffectAfterStatus = 0;
        }
    }
}
