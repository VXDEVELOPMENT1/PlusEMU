using Microsoft.Extensions.Logging;
using Plus.Communication.Packets.Outgoing.Inventory.Furni;
using Plus.Communication.Packets.Outgoing.Rooms.Notifications;
using Plus.Communication.Packets.Outgoing.Rooms.Engine;
using Plus.Core.Settings;
using Plus.HabboHotel.Achievements;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.DataFormat;
using Plus.HabboHotel.Items.Plugins;
using Plus.HabboHotel.Items.Wired.Modern.Actions;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Users.Inventory;
using Plus.HabboHotel.Users.Inventory.Furniture;
using Plus.Plugins;

namespace Plus.HabboHotel.Rooms;

public interface IRoomItemPlacementService
{
    void Place(Room room, GameClient session, string rawData);
    void Move(Room room, GameClient session, uint itemId, int x, int y, int rotation);
    void MoveWall(Room room, GameClient session, uint itemId, string location);
    void PlaceSticky(Room room, GameClient session, uint itemId, string location);

    /// <summary>
    /// Places a floor furni with this definition from the inventory of the player, for a plugin, with the rules of a player.
    /// Plugins are not asked or told, and the player gets no notice and no progress.
    /// </summary>
    /// <param name="state">A number state that the furni has, or empty to keep the state of the furni in the inventory.</param>
    /// <param name="height">The height in the room, or null for normal stacking.</param>
    FurniRefusal PlaceForPlugin(Room room, GameClient session, uint definitionId, int x, int y, int rotation, string state, double? height) => FurniRefusal.Ignored;

    /// <summary>Moves a floor furni for a plugin, with the rules of the player. Plugins are not asked or told.</summary>
    /// <param name="state">A number state that the furni has, or empty to keep the state of the furni.</param>
    /// <param name="height">The height in the room, or null for normal stacking.</param>
    FurniRefusal MoveForPlugin(Room room, GameClient session, uint itemId, int x, int y, int rotation, string state, double? height) => FurniRefusal.Ignored;
}

/// <summary>Why the hotel did not place or move a furni. A player gets a notice for some of these, and a plugin gets a reason.</summary>
public enum FurniRefusal
{
    None,

    /// <summary>The request did not fit, or the item is busy. A player gets no notice.</summary>
    Ignored,
    NoRights,
    RoomFull,
    NotInInventory,
    ExchangeElsewhere,
    OneMoodlight,
    OneToner,
    TypeLimit,
    OneHopper,

    /// <summary>The tile, the rotation or the height does not allow the furni.</summary>
    NotHere,
    WallFurni,
    State,
    NotInRoom,
}

public sealed class RoomItemPlacementService(ISettingsManager settings, IAchievementManager achievements,
    IRewardTrackManager rewardTracks, IQuestManager quests, ILogger<RoomItemPlacementService> logger) : IRoomItemPlacementService
{
    public void Place(Room room, GameClient session, string rawData)
    {
        // The client joins the fields with single spaces; a trailing separator (":w=1,1 l=0,0 l ") must not turn into an extra empty field that fails the wall position check.
        var data = rawData.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (data.Length == 0 || !uint.TryParse(data[0], out var itemId)) {
            return;
        }

        Notify(session, Place(room, session, itemId, data, null));
    }

    public FurniRefusal PlaceForPlugin(Room room, GameClient session, uint definitionId, int x, int y, int rotation, string state, double? height)
    {
        if (session.GetHabbo().Inventory?.Furniture.AllItems.FirstOrDefault(item => item.Definition.Id == definitionId) is not { } inventoryItem) {
            return FurniRefusal.NotInInventory;
        }

        return Place(room, session, inventoryItem.Id, [], new(x, y, rotation, state, height));
    }

    /// <summary>Where a plugin puts a floor furni, and the state it asks for.</summary>
    private sealed record PluginPlacement(int X, int Y, int Rotation, string State, double? Height);

    /// <param name="plugin">Set for a placement of a plugin: plugins are not asked or told, and the player gets no progress.</param>
    private FurniRefusal Place(Room room, GameClient session, uint itemId, string[] data, PluginPlacement? plugin)
    {
        var hasRights = room.CheckRights(session, false, true);

        if (!hasRights) {
            return FurniRefusal.NoRights;
        }

        if (room.GetRoomItemHandler().GetWallAndFloor.Count() > PlacementLimit) {
            return FurniRefusal.RoomFull;
        }

        // Placed furniture comes out of the loaded inventory, so nothing is placed without one.
        var inventory = session.GetHabbo().Inventory;
        var inventoryItem = inventory?.Furniture.GetItem(itemId);

        if (inventory == null || inventoryItem == null) {
            return FurniRefusal.NotInInventory;
        }

        if (!inventoryItem.TryReserve()) {
            return FurniRefusal.Ignored;
        }

        try {
            var habbo = session.GetHabbo();

            if (habbo.WalletClosed || !ReferenceEquals(inventory.Furniture.GetItem(itemId), inventoryItem)) {
                return FurniRefusal.Ignored;
            }

            return PlaceReserved(room, session, data, plugin, inventory, inventoryItem);
        }
        finally {
            inventoryItem.ReleaseReservation();
        }
    }

    private int PlacementLimit => Convert.ToInt32(settings.TryGetValue("room.item.placement_limit"));

    // The notice that a player gets when the hotel does not place a furni.
    private void Notify(GameClient session, FurniRefusal refusal)
    {
        switch (refusal) {
            case FurniRefusal.NoRights:
                session.Send(new RoomNotificationComposer("furni_placement_error", "message", "${room.error.cant_set_not_owner}"));
                break;
            case FurniRefusal.RoomFull:
                session.SendNotification($"You cannot have more than {PlacementLimit} items in a room!");
                break;
            case FurniRefusal.ExchangeElsewhere:
                session.SendNotification("You cannot place exchange items in other people's rooms!");
                break;
            case FurniRefusal.OneMoodlight:
                session.SendNotification("You can only have one background moodlight per room!");
                break;
            case FurniRefusal.OneToner:
                session.SendNotification("You can only have one background toner per room!");
                break;
            case FurniRefusal.TypeLimit:
                ConfigurationItemStates.SendTypeLimit(session);
                break;
            case FurniRefusal.OneHopper:
                session.SendNotification("You can only have one hopper per room!");
                break;
            case FurniRefusal.NotHere:
                session.Send(new RoomNotificationComposer("furni_placement_error", "message", "${room.error.cant_set_item}"));
                break;
        }
    }

    private FurniRefusal PlaceReserved(Room room, GameClient session, string[] data, PluginPlacement? plugin, InventoryComponent inventory, InventoryItem inventoryItem)
    {
        if (!Music.RoomMusicDefinition.IsPlayer(inventoryItem.Definition)) {
            return PlaceReservedCore(room, session, data, plugin, inventory, inventoryItem);
        }

        if (!room.Music.TryBeginPlacement()) {
            return FurniRefusal.Ignored;
        }

        try {
            return PlaceReservedCore(room, session, data, plugin, inventory, inventoryItem);
        }
        finally {
            room.Music.EndPlacement();
        }
    }

    private FurniRefusal PlaceReservedCore(Room room, GameClient session, string[] data, PluginPlacement? plugin, InventoryComponent inventory, InventoryItem inventoryItem)
    {
        var itemId = inventoryItem.Id;
        var item = inventoryItem.ToRoomObject(session.GetHabbo());

        if (plugin != null) {
            if (item.IsWallItem) {
                return FurniRefusal.WallFurni;
            }

            if (plugin.State.Length > 0) {
                if (!PluginStates.IsNumberState(inventoryItem.Definition, inventoryItem.ExtraData, plugin.State)) {
                    return FurniRefusal.State;
                }

                // A new data object, so the furni in the inventory keeps its state when the placement fails.
                item.ExtraData = new LegacyDataFormat { Data = plugin.State };
            }
        }

        if (item.Definition.InteractionType == InteractionType.Exchange && room.OwnerId != session.GetHabbo().Id && !session.GetHabbo().Access.Can(PermissionKeys.RoomItemPlaceExchangeAnywhere)) {
            return FurniRefusal.ExchangeElsewhere;
        }

        //TODO: Make neat.
        switch (item.Definition.InteractionType) {
            case InteractionType.Moodlight: {
                    var moodData = room.MoodlightData;

                    if (moodData != null && room.GetRoomItemHandler().GetItem(moodData.ItemId) != null) {
                        return FurniRefusal.OneMoodlight;
                    }

                    break;
                }
            case InteractionType.Toner: {
                    var tonerData = room.TonerData;

                    if (tonerData != null && room.GetRoomItemHandler().GetItem(tonerData.ItemId) != null) {
                        return FurniRefusal.OneToner;
                    }

                    break;
                }
            case var type when ConfigurationItemStates.IsLimitedToOne(type): {
                    if (ConfigurationItemStates.TypeLimitReached(room, item.Definition)) {
                        return FurniRefusal.TypeLimit;
                    }

                    break;
                }
            case InteractionType.Hopper: {
                    if (room.GetRoomItemHandler().HopperCount > 0) {
                        return FurniRefusal.OneHopper;
                    }

                    break;
                }
        }

        if (!item.IsWallItem) {
            int x, y, rotation;
            double height;

            if (plugin != null) {
                (x, y, rotation) = (plugin.X, plugin.Y, plugin.Rotation);
                height = plugin.Height is { } asked ? AboveFloor(room, item, x, y, rotation, asked) : -1;
            }
            else {
                if (data.Length < 4) {
                    return FurniRefusal.Ignored;
                }

                if (!int.TryParse(data[1], out x)) {
                    return FurniRefusal.Ignored;
                }

                if (!int.TryParse(data[2], out y)) {
                    return FurniRefusal.Ignored;
                }

                if (!int.TryParse(data[3], out rotation)) {
                    return FurniRefusal.Ignored;
                }

                height = BuildHeight(room, session, item, x, y, rotation);

                if (!MayPlaceFloor(room, session, item, x, y, rotation, height)) {
                    return FurniRefusal.NotHere;
                }
            }

            // A tent is noted only when the placement goes on, so a stopped placement leaves no tent in the room.
            if (item.Definition.InteractionType is InteractionType.Tent or InteractionType.TentSmall) {
                room.AddTent(item.Id);
            }

            if (!room.GetRoomItemHandler().SetFloorItem(session, item, x, y, rotation, true, false, true, height: height, tellPlugins: plugin == null)) {
                return FurniRefusal.NotHere;
            }

            inventory.Furniture.RemoveItem(itemId);
            session.Send(new FurniListRemoveComposer(itemId));

            if (plugin == null) {
                if (session.GetHabbo().Id == room.OwnerId) {
                    achievements.ProgressAchievement(session, "ACH_RoomDecoFurniCount", 1);
                }

                rewardTracks.Progress(session, RewardTrackActions.PlaceItem);
            }
            else if (plugin.State.Length > 0) {
                // The state is stored with the next save of moved furni.
                room.GetRoomItemHandler().UpdateItem(item);
            }

            if (item.IsWired) {
                try {
                    room.GetWired().LoadWiredBox(item);
                }
                catch (Exception exception) {
                    logger.LogError(exception, "Failed to load placed Wired item {ItemId} in room {RoomId}", item.Id, room.Id);
                }
            }

            return FurniRefusal.None;
        }

        var correctedData = new string[data.Length - 1];

        for (var i = 1; i < data.Length; i++) {
            correctedData[i - 1] = data[i];
        }

        var wallPos = room.GetRoomItemHandler().WallPositionCheck(string.Join(" ", correctedData));

        if (wallPos == null) {
            return FurniRefusal.NotHere;
        }

        item.WallCoordinates = wallPos;

        // A wall furni has no tile. The plugins get the furni's own x and y, as in the placed event.
        if (room.Plugins?.FurniPlacing(session.GetHabbo(), room, item.Definition, item.GetX, item.GetY, item.Rotation) == false) {
            return FurniRefusal.NotHere;
        }

        try {
            if (!room.GetRoomItemHandler().SetWallItem(session, item)) {
                return FurniRefusal.Ignored;
            }

            inventory.Furniture.RemoveItem(itemId);
            session.Send(new FurniListRemoveComposer(itemId));

            if (session.GetHabbo().Id == room.OwnerId) {
                achievements.ProgressAchievement(session, "ACH_RoomDecoFurniCount", 1);
            }

            rewardTracks.Progress(session, RewardTrackActions.PlaceItem);

            return FurniRefusal.None;
        }
        catch (Exception exception) {
            logger.LogError(exception, "Failed to place wall item {ItemId} in room {RoomId}", item.Id, room.Id);

            return FurniRefusal.NotHere;
        }
    }

    public void MoveWall(Room room, GameClient session, uint itemId, string location)
    {
        if (!ReferenceEquals(session.GetHabbo().CurrentRoom, room) || !room.CheckRights(session)) {
            return;
        }

        var item = room.GetRoomItemHandler().GetItem(itemId);

        if (item == null || !item.IsWallItem) {
            return;
        }

        if (item.IsTemporary) {
            room.GetRoomItemHandler().MoveWallItem(item, location);

            return;
        }

        var (from, fromX, fromY) = (item.WallCoordinates, item.GetX, item.GetY);
        string? position;

        try {
            position = room.GetRoomItemHandler().WallPositionCheck($":{location.Split(':')[1]}");
        }
        catch (Exception exception) {
            logger.LogWarning(exception, "Invalid wall move for {ItemId} in {RoomId}", itemId, room.Id);

            return;
        }

        if (position == null) {
            return;
        }

        // A stopped move shows the furni at its old place again, on the screen of the mover too.
        if (position != from && room.Plugins?.FurniMoving(session.GetHabbo(), room, item, item.GetX, item.GetY, item.Rotation) == false) {
            var unchanged = RoomItemSnapshot.Capture(item);
            room.SendPacket(new ItemUpdateComposer(unchanged));
            room.SendPacket(new FurnitureMetadataComposer([unchanged]));

            return;
        }

        item.WallCoordinates = position;

        room.GetRoomItemHandler().UpdateItem(item);

        if (item.WallCoordinates != from) {
            item.Interactor.OnMove(session, item, fromX, fromY, item.Rotation);
        }

        var furnitureSnapshot = RoomItemSnapshot.Capture(item);
        room.SendPacket(new ItemUpdateComposer(furnitureSnapshot));
        room.SendPacket(new FurnitureMetadataComposer([furnitureSnapshot]));

        if (item.WallCoordinates != from) {
            room.Plugins?.FurniMoved(session.GetHabbo(), room, item, fromX, fromY);
        }
    }

    public void PlaceSticky(Room room, GameClient session, uint itemId, string location)
    {
        var habbo = session.GetHabbo();

        if (!ReferenceEquals(habbo.CurrentRoom, room) || !room.CheckRights(session)) {
            return;
        }

        // The sticky note comes out of the loaded inventory, so nothing is placed without one.
        if (habbo.Inventory is not { } inventory || inventory.Furniture.GetItem(itemId) is not { } item) {
            return;
        }

        if (!item.TryReserve()) {
            return;
        }

        try {
            if (habbo.WalletClosed || !ReferenceEquals(inventory.Furniture.GetItem(itemId), item)) {
                return;
            }

            var position = room.GetRoomItemHandler().WallPositionCheck($":{location.Split(':')[1]}");

            if (position == null) {
                return;
            }

            var placed = item.ToRoomObject(habbo);
            placed.WallCoordinates = position;

            if (room.Plugins?.FurniPlacing(habbo, room, placed.Definition, placed.GetX, placed.GetY, placed.Rotation) == false) {
                return;
            }

            if (room.GetRoomItemHandler().SetWallItem(session, placed)) {
                inventory.Furniture.RemoveItem(itemId);
                session.Send(new FurniListRemoveComposer(itemId));
            }
        }
        catch (Exception exception) {
            logger.LogError(exception, "Unable to place sticky {ItemId} for {UserId} in {RoomId}", itemId, habbo.Id, room.Id);
        }
        finally {
            item.ReleaseReservation();
        }
    }

    public void Move(Room room, GameClient session, uint itemId, int x, int y, int rotation) => Move(room, session, itemId, x, y, rotation, byPlugin: false);

    public FurniRefusal MoveForPlugin(Room room, GameClient session, uint itemId, int x, int y, int rotation, string state, double? height) =>
        Move(room, session, itemId, x, y, rotation, byPlugin: true, state, height);

    /// <param name="byPlugin">True for a move of a plugin: plugins are not asked or told, and nobody gets a notice or progress.</param>
    /// <param name="state">The state that a plugin asks for, or empty.</param>
    /// <param name="pluginHeight">The height that a plugin asks for, or null for normal stacking.</param>
    private FurniRefusal Move(Room room, GameClient session, uint itemId, int x, int y, int rotation, bool byPlugin, string state = "", double? pluginHeight = null)
    {
        if (itemId == 0) {
            return FurniRefusal.NotInRoom;
        }

        Item item;

        if (room.Group != null) {
            if (!room.CheckRights(session, false, true)) {
                item = room.GetRoomItemHandler().GetItem(itemId);

                if (item == null || item.IsTemporary || byPlugin) {
                    return FurniRefusal.NoRights;
                }

                var furnitureSnapshot = RoomItemSnapshot.Capture(item);
                session.Send(new ObjectUpdateComposer(furnitureSnapshot));
                session.Send(new FurnitureMetadataComposer([furnitureSnapshot]));

                return FurniRefusal.NoRights;
            }
        }
        else {
            if (!room.CheckRights(session)) {
                return FurniRefusal.NoRights;
            }
        }

        item = room.GetRoomItemHandler().GetItem(itemId);

        // A visitor with rights is offered Move and Rotate on a copy placed by Place Furni, and the move is applied; without rights nothing is offered.
        // A plugin moves only furni that are stored.
        if (item == null || item.IsTemporary && (byPlugin || !room.GetRoomItemHandler().OwnsTemporary(item))) {
            return FurniRefusal.NotInRoom;
        }

        if (item.IsWallItem) {
            return FurniRefusal.WallFurni;
        }

        // A furni with a use of its own, such as a dice, a gate or a pressure plate, keeps the rules of that use for its state.
        if (state.Length > 0 && (item.Definition.InteractionType != InteractionType.None || WiredToggleStateTargets.LeavesAlone(item)
                                 || !PluginStates.IsNumberState(item.Definition, item.ExtraData, state))) {
            return FurniRefusal.State;
        }

        var height = !byPlugin ? BuildHeight(room, session, item, x, y, rotation)
            : pluginHeight is { } asked ? AboveFloor(room, item, x, y, rotation, asked) : -1;

        if (item.IsTemporary) {
            if (!MayMove(room, session, item, x, y, rotation, height) || !room.GetRoomItemHandler().SetFloorItem(session, item, x, y, rotation, false, false, true, height: height)) {
                ShowWhereItIs(room, item);

                return FurniRefusal.NotHere;
            }

            return FurniRefusal.None;
        }

        if (!byPlugin && !MayMove(room, session, item, x, y, rotation, height)) {
            ShowWhereItIs(room, item);
            session.Send(new RoomNotificationComposer("furni_placement_error", "message", "${room.error.cant_set_item}"));

            return FurniRefusal.NotHere;
        }

        var moved = x != item.GetX || y != item.GetY;
        var rotated = rotation != item.Rotation;

        if (moved && !byPlugin) {
            quests.ProgressUserQuest(session, QuestType.FurniMove);
        }

        if (rotated && !byPlugin) {
            quests.ProgressUserQuest(session, QuestType.FurniRotate);
        }

        if (!room.GetRoomItemHandler().SetFloorItem(session, item, x, y, rotation, false, false, true, height: height, tellPlugins: !byPlugin)) {
            if (!byPlugin) {
                ShowWhereItIs(room, item);

                // A refused move or rotation also shows the mover the placement error.
                session.Send(new RoomNotificationComposer("furni_placement_error", "message", "${room.error.cant_set_item}"));
            }

            return FurniRefusal.NotHere;
        }

        if (byPlugin) {
            if (state.Length > 0 && state != item.LegacyDataString) {
                SetState(item, state);
            }

            return FurniRefusal.None;
        }

        if (moved) {
            rewardTracks.Progress(session, RewardTrackActions.MoveItem);
        }

        if (rotated) {
            rewardTracks.Progress(session, RewardTrackActions.RotateItem);
        }

        if (item.GetZ >= 0.1) {
            quests.ProgressUserQuest(session, QuestType.FurniStack);
        }

        return FurniRefusal.None;
    }

    private static void SetState(Item item, string state)
    {
        if (item.ExtraData is LegacyDataFormat) {
            item.LegacyDataString = state;
        }
        else {
            item.ExtraData = new LegacyDataFormat { Data = state };
        }

        item.UpdateState();
    }

    // The plugins see only a placement or a move that the hotel allows now. The placement checks the tile again.
    internal static bool MayPlaceFloor(Room room, GameClient session, Item item, int x, int y, int rotation, double height) =>
        room.Plugins is not { } plugins || !plugins.Asks(PluginQuestion.FurniPlacing)
        || !room.GetRoomItemHandler().AllowsFloorItem(session, item, x, y, rotation, true, height)
        || plugins.FurniPlacing(session.GetHabbo(), room, item.Definition, x, y, rotation);

    private static bool MayMove(Room room, GameClient session, Item item, int x, int y, int rotation, double height) =>
        room.Plugins is not { } plugins || !plugins.Asks(PluginQuestion.FurniMoving) || (x, y, rotation) == (item.GetX, item.GetY, item.Rotation)
        || !room.GetRoomItemHandler().AllowsFloorItem(session, item, x, y, rotation, false, height)
        || plugins.FurniMoving(session.GetHabbo(), room, item, x, y, rotation);

    // The client moves the furni at once when the player drags it, so a move that does not happen sends the furni back.
    private static void ShowWhereItIs(Room room, Item item)
    {
        var furnitureSnapshot = RoomItemSnapshot.Capture(item);
        room.SendPacket(new ObjectUpdateComposer(furnitureSnapshot));
        room.SendPacket(new FurnitureMetadataComposer([furnitureSnapshot]));
    }

    // The :bh height, never below the floor under the item's footprint; -1 keeps normal stacking.
    private static double BuildHeight(Room room, GameClient session, Item item, int x, int y, int rotation) =>
        room.GetRoomUserManager().GetRoomUserByHabbo(session.GetHabbo().Id)?.BuildHeight is { } height ? AboveFloor(room, item, x, y, rotation, height) : -1;

    // A height never below the floor under the item's footprint, or -1 when the footprint leaves the map or the floor.
    private static double AboveFloor(Room room, Item item, int x, int y, int rotation, double height)
    {
        var map = room.GetGameMap();
        var footprint = Gamemap.GetAffectedTiles(item.Definition.Length, item.Definition.Width, x, y, rotation).Values
            .Select(tile => (X: tile.X, Y: tile.Y)).Append((X: x, Y: y)).ToArray();

        // Normal stacking then refuses a tile off the map or without floor.
        if (footprint.Any(tile => !map.ValidTile(tile.X, tile.Y) || map.Model.SqState[tile.X, tile.Y] == SquareState.Blocked)) {
            return -1;
        }

        return MagicTileHeight.Clamp(height, footprint.Max(tile => (double)map.Model.SqFloorHeight[tile.X, tile.Y]));
    }

}
