using Dapper;
using Plus.Communication.Packets.Outgoing.Rooms.Engine;
using Plus.Communication.Packets.Outgoing.Rooms.Furni;
using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.Database;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items.Interactor;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms;
using Plus.Plugins;

namespace Plus.HabboHotel.Items;

public readonly record struct FurnitureUseRequest(uint ItemId, int Parameter);
public readonly record struct FurnitureClickRequest(uint ItemId, bool IsWall);

public interface IFurnitureUseStore
{
    void SetTonerEnabled(uint itemId, uint roomId, bool enabled);
}

public sealed class FurnitureUseStore(IDatabase database) : IFurnitureUseStore
{
    // items.extra_data mirrors the four values for the inventory.
    public void SetTonerEnabled(uint itemId, uint roomId, bool enabled)
    {
        using var connection = database.Connection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        var row = connection.Query<Plus.HabboHotel.Items.Data.Toner.TonerRecord>("""
            SELECT toner.data1 AS Hue,toner.data2 AS Saturation,toner.data3 AS Lightness FROM room_items_toner toner JOIN items item ON item.id=toner.id
            WHERE toner.id=@itemId AND item.room_id=@roomId FOR UPDATE
            """, new { itemId, roomId }, transaction).FirstOrDefault() ?? throw new InvalidOperationException("Toner state was not persisted.");
        var data = new Plus.HabboHotel.Items.Data.Toner.TonerRecord { Enabled = enabled, Hue = row.Hue, Saturation = row.Saturation, Lightness = row.Lightness }.Serialize();
        connection.Execute("UPDATE room_items_toner SET enabled=@enabled WHERE id=@itemId", new { itemId, enabled }, transaction);
        connection.Execute("UPDATE items SET extra_data=@data WHERE id=@itemId", new { itemId, data }, transaction);
        transaction.Commit();
    }
}

public interface IFurnitureUseService
{
    void Use(Room room, GameClient session, FurnitureUseRequest request);
    void Click(Room room, GameClient session, FurnitureClickRequest request);
    void TurnOffDice(Room room, GameClient session, uint itemId);
    void RollDice(Room room, GameClient session, FurnitureUseRequest request);
    void UseOneWayGate(Room room, GameClient session, uint itemId);
    void UseWall(Room room, GameClient session, FurnitureUseRequest request);
    void UseHabboWheel(Room room, GameClient session, uint itemId);
}

public sealed class FurnitureUseService(IFurnitureUseStore store, IQuestManager quests) : IFurnitureUseService
{
    public void TurnOffDice(Room room, GameClient session, uint itemId)
    {
        var item = FindPermanent(room, session, itemId);

        if (item == null) {
            return;
        }

        Trigger(room, session, item, -1, room.CheckRights(session));
    }

    public void RollDice(Room room, GameClient session, FurnitureUseRequest request)
    {
        var item = FindPermanent(room, session, request.ItemId);

        if (item == null) {
            return;
        }

        Trigger(room, session, item, request.Parameter, room.CheckRights(session, false, true));
    }

    public void UseOneWayGate(Room room, GameClient session, uint itemId)
    {
        var item = FindPermanent(room, session, itemId);

        if (item?.Definition.InteractionType != InteractionType.OneWayGate) {
            return;
        }

        Trigger(room, session, item, -1, room.CheckRights(session));
    }

    internal static bool FurniUseBlockedByCamera(Room room, GameClient session) =>
        room.GetRoomUserManager()?.GetRoomUserByHabbo(session.GetHabbo().Id) is { } user && room.GetWired().FurniUseBlockedByCamera(user);

    public void UseWall(Room room, GameClient session, FurnitureUseRequest request)
    {
        if (!ReferenceEquals(session.GetHabbo().CurrentRoom, room) || FurniUseBlockedByCamera(room, session)) {
            return;
        }

        var item = room.GetRoomItemHandler().GetItem(request.ItemId);

        if (item == null || !item.IsWallItem) {
            return;
        }

        if (item.IsTemporary) {
            Use(room, session, request);

            return;
        }

        // The writes are reported before the use runs its stacks, which may write the state again.
        if (!Trigger(room, session, item, request.Parameter, room.CheckRights(session, false, true))) {
            return;
        }

        room.GetWired().TriggerEvent(WiredBoxType.TriggerStateChanges, session.GetHabbo(), item);
        quests.ProgressUserQuest(session, QuestType.ExploreFindItem, (int)item.Definition.Id);
    }

    // The client sends a Habbo wheel use as its own message with only the id.
    public void UseHabboWheel(Room room, GameClient session, uint itemId)
    {
        if (FindPermanent(room, session, itemId)?.Definition.InteractionType != InteractionType.HabboWheel) {
            return;
        }

        UseWall(room, session, new(itemId, 0));
    }

    // A use that waited for the user to walk up to the furni: the same writes and state-change trigger as a use from next to it.
    // The plugins were asked where the walk ended.
    internal static void UseApproached(Room room, GameClient session, Item item)
    {
        Run(room, session, item, 0, room.CheckRights(session, false, true), tellPlugins: false);
        room.GetWired().TriggerEvent(WiredBoxType.TriggerStateChanges, session.GetHabbo(), item);
    }

    /// <summary>Uses the furni unless a plugin stops the use. False when a plugin stopped it.</summary>
    private static bool Trigger(Room room, GameClient session, Item item, int request, bool hasRights)
    {
        if (!MayUse(room, session, item)) {
            return false;
        }

        Run(room, session, item, request, hasRights, tellPlugins: true);

        return true;
    }

    // A click that only sends the player to the furni is not a use, so the plugins are asked when the player arrives.
    private static bool MayUse(Room room, GameClient session, Item item) =>
        room.Plugins is not { } plugins || session.GetHabbo() is not { } habbo || !plugins.Asks(PluginQuestion.FurniUsing)
        || item.Interactor is IApproachInteractor approach && room.GetRoomUserManager().GetRoomUserByHabbo(habbo.Id) is { } user && approach.Approaches(item, user)
        || plugins.FurniUsing(habbo, room, item);

    // The state writes the interactor makes for this request are the user's, reported once each, in order,
    // also when the interactor then fails: its exception still propagates.
    private static void Run(Room room, GameClient session, Item item, int request, bool hasRights, bool tellPlugins)
    {
        var actor = FurnitureStateEvents.Actor(room, session);
        var capture = FurnitureStateEvents.Capture(room);
        var approaches = actor?.ApproachRequests;

        try {
            item.Interactor.OnTrigger(session, item, request, hasRights);
        }
        finally {
            capture.Dispose();
            FurnitureStateEvents.Publish(room, actor, capture.Transitions);
        }

        // A click that only sends the player to the furni is not a use yet. A use at the end of that walk is told where the walk ends.
        if (tellPlugins && actor != null && actor.ApproachRequests == approaches && session.GetHabbo() is { } habbo) {
            room.Plugins?.FurniUsed(habbo, room, item);
        }
    }

    private static Item? FindPermanent(Room room, GameClient session, uint itemId)
    {
        if (!ReferenceEquals(session.GetHabbo().CurrentRoom, room) || FurniUseBlockedByCamera(room, session)) {
            return null;
        }

        var item = room.GetRoomItemHandler().GetItem(itemId);

        return item is { IsTemporary: false } ? item : null;
    }

    public void Click(Room room, GameClient session, FurnitureClickRequest request)
    {
        var actor = room.GetRoomUserManager().GetRoomUserByHabbo(session.GetHabbo().Id);

        if (actor == null || actor.IsBot) {
            return;
        }

        var item = room.GetRoomItemHandler().GetItem(request.ItemId);

        if (item == null || request.IsWall && !item.IsWallItem || !request.IsWall && !item.IsFloorItem) {
            return;
        }

        if (item.IsTemporary && !room.GetRoomItemHandler().OwnsTemporary(item)) {
            return;
        }

        room.GetWired().Dispatch(new(WiredEventKind.ClickFurni) { Actor = actor, EventItem = item });

        // A wall item's menu carries its negative id.
        if (room.GetWired().ContextMenu(new(WiredEventKind.ContextMenu) { Actor = actor, EventItem = item }) is { Count: > 0 } menu) {
            var wireId = unchecked((int)BuildersClubItemIds.ToWire(item.Id));
            session.Send(new WiredClickFurniResponseComposer(item.IsWallItem ? -wireId : wireId, menu));
        }
    }

    public void Use(Room room, GameClient session, FurnitureUseRequest request)
    {
        var habbo = session.GetHabbo();

        if (habbo.CurrentRoom != room || FurniUseBlockedByCamera(room, session)) {
            return;
        }

        var item = room.GetRoomItemHandler().GetItem(request.ItemId);

        if (item == null || item.RoomId != room.Id || item.Definition == null) {
            return;
        }

        // A user with rights uses a Place Furni copy (its state goes 0 to 1);
        // without rights it does nothing. Only a plain state switch is used, since a copy never reaches storage.
        if (item.IsTemporary) {
            if (room.GetRoomItemHandler().OwnsTemporary(item) && room.CheckRights(session, false, true)
                && item.Interactor is Plus.HabboHotel.Items.Interactor.InteractorGenericSwitch or Plus.HabboHotel.Items.Interactor.InteractorWiredAntenna
                && Trigger(room, session, item, request.Parameter, true)) {
                room.GetWired().TriggerEvent(WiredBoxType.TriggerStateChanges, habbo, item);
            }

            return;
        }

        if (item.Definition.InteractionType == InteractionType.Banzaitele || RoomItemSnapshot.IgnoresUse(item.Definition)) {
            return;
        }

        if (item.Definition.InteractionType == InteractionType.Toner) {
            if (!room.CheckRights(session, false, true) || !MayUse(room, session, item)) {
                return;
            }

            lock (room.NavigationSync) {
                if (habbo.CurrentRoom != room || !room.CheckRights(session, false, true) ||
                    room.GetRoomItemHandler().GetItem(item.Id) != item || room.TonerData?.ItemId != item.Id) {
                    return;
                }

                var enabled = room.TonerData.Enabled == 0;
                store.SetTonerEnabled(item.Id, room.Id, enabled);
                room.TonerData.Enabled = enabled ? 1 : 0;
                Plus.HabboHotel.Items.Data.Toner.TonerState.Synchronize(room, item);
                item.UpdateState(true, false);
                room.SendObjectData(item, FurnitureDataSnapshot.Capture(item.ExtraData), false);
            }

            room.Plugins?.FurniUsed(habbo, room, item);

            return;
        }

        var hasRights = room.CheckRights(session, false, true);

        // Using a Wired chest only asks the client to open it (WiredChestOpen); it is no state change.
        var toggle = !Plus.HabboHotel.Items.Wired.Chests.WiredChestFurniture.IsChest(item.Definition);

        if (item.Definition.InteractionType is InteractionType.WfFloorSwitch1 or InteractionType.WfFloorSwitch2) {
            var user = room.GetRoomUserManager().GetRoomUserByHabbo(habbo.Id);

            if (user == null) {
                return;
            }

            toggle = Gamemap.TilesTouching(item.GetX, item.GetY, user.X, user.Y);
        }

        if (!MayUse(room, session, item)) {
            return;
        }

        if (item.Definition.InteractionType == InteractionType.GnomeBox && item.OwnerId == habbo.Id) {
            session.Send(new GnomeBoxComposer(item.Id));
        }
        else if (item.Definition is { InteractionType: InteractionType.None, PetPackage: { } package } && item.OwnerId == habbo.Id) {
            session.Send(new GnomeBoxComposer(item.Id, package.FigureToShow(item.LegacyDataString)));
        }

        Run(room, session, item, request.Parameter, hasRights, tellPlugins: true);

        if (toggle) {
            room.GetWired().TriggerEvent(WiredBoxType.TriggerStateChanges, habbo, item);
        }

        quests.ProgressUserQuest(session, QuestType.ExploreFindItem, (int)item.Definition.Id);
    }
}
