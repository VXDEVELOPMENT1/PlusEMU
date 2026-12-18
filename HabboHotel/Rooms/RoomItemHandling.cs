using System.Collections.Concurrent;
using System.Drawing;
using Plus.HabboHotel.Items.DataFormat;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Outgoing.Inventory.Furni;
using Plus.Communication.Packets.Outgoing.Rooms.Engine;
using Plus.Core;
using Plus.Core.Language;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Interactor;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms.PathFinding;
using Plus.HabboHotel.Items.Wired;

using Plus.HabboHotel.Users.Inventory.Furniture;
using Plus.HabboHotel.Users;
using Plus.Plugins;

namespace Plus.HabboHotel.Rooms;

public partial class RoomItemHandling
{
    private readonly ConcurrentDictionary<uint, Item> _floorItems;
    private readonly Dictionary<uint, Item> _temporaryItems = new();
    private uint _nextTemporaryId = TemporaryItemIds.First;
    private uint _nextTemporaryWallId = TemporaryItemIds.First;

    /// <summary>
    /// The highest altitude a Wired copy is placed at: copies stacked "On top" stop at 35 per tile, the top one at z 35.0, with no error and no per-room cap.
    /// </summary>
    public const double TemporaryItemMaxAltitude = 35;

    public bool OwnsTemporary(Item item) => item.IsTemporary
        && _temporaryItems.TryGetValue(item.Id, out var owned) && ReferenceEquals(owned, item);

    // Copies take the next id of the client's temporary band. A removed copy's id is not reused while the room stays loaded; a reload starts the band again.
    public Item? PlaceTemporaryFloorItem(ItemDefinition definition, uint ownerId, int x, int y,
        int rotation, double? height = null, string state = "", bool sendMessage = true,
        Plus.HabboHotel.Items.Wired.Modern.WiredCollisionPolicy? collision = null)
    {
        if (definition.Type != Plus.HabboHotel.Users.Inventory.Furniture.ItemType.Floor
            || AboveTemporaryLimit(height) || NextTemporaryId() is not { } id) {
            return null;
        }

        var item = new Item
        {
            Id = id,
            IsTemporary = true,
            RoomId = _room.RoomId,
            OwnerId = ownerId,
            UserId = unchecked((int)ownerId),
            Definition = definition,
            ExtraData = FurniExtraData.Load(definition, state, true),
            Username = _room.OwnerName
        };
        _temporaryItems.Add(id, item);

        if (!SetFloorItem(null!, item, x, y, rotation, true, false, sendMessage, true, height ?? -1, collision)) {
            _temporaryItems.Remove(id);

            return null;
        }

        _nextTemporaryId = id + 1;

        return item;
    }

    public Item? PlaceTemporaryWallItem(ItemDefinition definition, uint ownerId, string position, string state)
    {
        if (definition.Type != ItemType.Wall || WallPositionCheck(position) is not { } validated) {
            return null;
        }

        while (_nextTemporaryWallId <= TemporaryItemIds.Last) {
            var id = TemporaryItemIds.FromWire(_nextTemporaryWallId++, true);

            if (GetItem(id) != null) {
                continue;
            }

            var item = new Item
            {
                Id = id,
                IsTemporary = true,
                RoomId = _room.Id,
                OwnerId = ownerId,
                UserId = unchecked((int)ownerId),
                Definition = definition,
                ExtraData = FurniExtraData.Load(definition, state, true),
                Username = _room.OwnerName,
                WallCoordinates = validated
            };
            item.Attach(_room, _interactors, _travelStore, _rewards);
            _temporaryItems.Add(id, item);
            _wallItems.TryAdd(id, item);

            return item;
        }

        return null;
    }

    public static bool AboveTemporaryLimit(double? height) => height is { } z && z - TemporaryItemMaxAltitude > 1e-6;

    private uint? NextTemporaryId()
    {
        for (var id = _nextTemporaryId; id >= TemporaryItemIds.First && id <= TemporaryItemIds.Last; id++) {
            if (!_temporaryItems.ContainsKey(id) && GetItem(id) == null) {
                return id;
            }
        }

        return null;
    }

    // Gates, one-way gates and rollers can be Place Furni templates, but no copy is placed onto one, also not onto their copies (room.error.wired.placement_failure on top of the template, a copy on a free tile).
    public bool BlocksTemporaryCopy(ItemDefinition definition, int x, int y, int rotation) =>
        Gamemap.GetAffectedTiles(definition.Length, definition.Width, x, y, rotation).Values.Select(tile => new Point(tile.X, tile.Y))
            .Append(new Point(x, y)).Distinct()
            .Any(tile => _room.GetGameMap().GetCoordinatedItems(tile).Any(other => other.Definition.InteractionType
                is InteractionType.Gate or InteractionType.GateVip or InteractionType.GuildGate or InteractionType.OneWayGate));

    public bool RemoveTemporaryFloorItem(Item item) => RemoveTemporary(item, true);

    /// <summary>
    /// Remove Temporary Furni: the copies leave in one ObjectRemoveMultiple, not in ObjectRemove.
    /// </summary>
    public bool RemoveTemporaryFloorItemsByWired(IEnumerable<Item> items)
    {
        var removed = items.Where(item => item.IsFloorItem && RemoveTemporary(item, false)).Select(item => item.Id).ToArray();

        if (removed.Length == 0) {
            return false;
        }

        _room.SendPacket(new ObjectRemoveMultipleComposer(removed));

        return true;
    }

    private bool RemoveTemporary(Item item, bool announce)
    {
        if (!OwnsTemporary(item) || !ReferenceEquals(GetItem(item.Id), item)) {
            return false;
        }

        _room.GetWired()?.TryRemove(item.Id);

        if (item.Definition.InteractionType == InteractionType.FootballGate) {
            _room.GetSoccer().UnRegisterGate(item);
        }

        if (item.Definition.InteractionType is InteractionType.Tent or InteractionType.TentSmall) {
            _room.RemoveTent(item.Id);
        }

        RemoveRoomItemCore(item, announce);
        _temporaryItems.Remove(item.Id);

        return true;
    }

    private readonly HashSet<uint> _consumedItems = [];
    private readonly ConcurrentDictionary<uint, Item> _movedItems;
    private readonly ConcurrentDictionary<uint, Item> _rollers;
    private readonly Room _room;
    private readonly IRoomItemStore _store;
    private readonly IRoomItemMetadataStore _metadata;
    private readonly IGameClientManager _clients;
    private readonly ILanguageManager _language;
    private readonly IItemInteractorFactory _interactors;
    private readonly IItemTravelStore _travelStore;
    private readonly IRewardTrackManager _rewards;
    private readonly ConcurrentDictionary<uint, Item> _wallItems;
    private int _mRollerCycle;
    private readonly ConcurrentDictionary<uint, RoomItemSave> _restorePoint = new();
    private volatile bool _restoreOnDispose;
    private int _mRollerSpeed;
    private readonly ConcurrentDictionary<uint, byte> _movedByUser = new();

    private ConcurrentQueue<Item> _roomItemUpdateQueue;

    public int HopperCount;

    public RoomItemHandling(Room room, IRoomItemStore store, IRoomItemMetadataStore metadata,
        IGameClientManager clients, ILanguageManager language, IItemInteractorFactory interactors, IItemTravelStore travelStore,
        IRewardTrackManager rewards)
    {
        _room = room;
        _store = store;
        _metadata = metadata;
        _clients = clients;
        _language = language;
        _interactors = interactors;
        _travelStore = travelStore;
        _rewards = rewards;
        HopperCount = 0;
        GotRollers = false;
        // A room without a speed controller steps its rollers every 2000 ms, which is 4 room ticks.
        _mRollerSpeed = 3;
        _mRollerCycle = 0;
        _movedItems = new();
        _rollers = new();
        _wallItems = new();
        _floorItems = new();
        _roomItemUpdateQueue = new();
    }

    public bool GotRollers { get; set; }

    public ICollection<Item> GetFloor => _floorItems.Values;

    /// <summary>Searches the live floor items without copying them all first, so a match returns early.</summary>
    public Item? FindFloor(Func<Item, bool> match)
    {
        foreach (var (_, item) in _floorItems) {
            if (match(item)) {
                return item;
            }
        }

        return null;
    }

    internal Item? FindNearestFloor(Point position, Func<Item, bool> matches)
    {
        Item? nearest = null;
        var distance = int.MaxValue;

        foreach (var (_, item) in _floorItems) {
            var nextDistance = Math.Abs(item.GetX - position.X) + Math.Abs(item.GetY - position.Y);

            if (nextDistance < distance && matches(item)) {
                nearest = item;
                distance = nextDistance;
            }
        }

        return nearest;
    }

    public ICollection<Item> GetWall => _wallItems.Values;

    public IEnumerable<Item> GetWallAndFloor => _floorItems.Values.Concat(_wallItems.Values);

    public void TryAddRoller(uint itemId, Item roller)
    {
        _rollers.TryAdd(itemId, roller);
    }

    public void QueueRoomItemUpdate(Item item)
    {
        _roomItemUpdateQueue.Enqueue(item);
    }

    /// <summary>The number of room ticks (500 ms each) between two roller steps.</summary>
    public int RollerStepTicks => ConfigurationItemStates.RollerSpeedController(_room) != null
        ? ConfigurationItemStates.RollerStepMilliseconds(_room) / 500
        : _mRollerSpeed + 1;

    public void SetSpeed(int p)
    {
        _mRollerSpeed = p;
    }

    public string? WallPositionCheck(string wallPosition)
    {
        //:w=3,2 l=9,63 l
        try {
            if (wallPosition.Contains(Convert.ToChar(13))) {
                return null;
            }

            if (wallPosition.Contains(Convert.ToChar(9))) {
                return null;
            }

            if (wallPosition.Split(' ').Length != 3) {
                return Plus.HabboHotel.Items.Wired.Configuration.WiredWallSnapshot.TryParse(wallPosition, out var native)
                    ? native!.ToString() : null;
            }

            var posD = wallPosition.Split(' ');

            if (posD[2] != "l" && posD[2] != "r") {
                return null;
            }

            var widD = posD[0].Substring(3).Split(',');
            var widthX = int.Parse(widD[0]);
            var widthY = int.Parse(widD[1]);

            if (widthX < -1000 || widthY < -1 || widthX > 700 || widthY > 700) {
                return null;
            }

            var lenD = posD[1].Substring(2).Split(',');
            var lengthX = int.Parse(lenD[0]);
            var lengthY = int.Parse(lenD[1]);

            if (lengthX < -1 || lengthY < -1000 || lengthX > 700 || lengthY > 700) {
                return null;
            }

            return $":w={widthX},{widthY} l={lengthX},{lengthY} {posD[2]}";
        }
        catch {
            return null;
        }
    }

    public void LoadFurniture(IReadOnlyList<Item> items)
    {
        var detached = new HashSet<Item>(ReferenceEqualityComparer.Instance);

        if (_floorItems.Count > 0) {
            foreach (var previous in _floorItems.Values) {
                _room.GetGameMap().Navigation?.Inputs.Remove(previous);
                _room.GetWired()?.DetachRoomItem(previous);
                previous.Detach(_room);
                detached.Add(previous);
            }

            _floorItems.Clear();
        }

        if (_wallItems.Count > 0) {
            foreach (var previous in _wallItems.Values) {
                if (previous.IsTemporary) {
                    _room.GetWired()?.DetachRoomItem(previous);
                }

                previous.Detach(_room);
                detached.Add(previous);
            }

            _wallItems.Clear();
        }

        foreach (var previous in _temporaryItems.Values) {
            if (detached.Add(previous)) {
                previous.Detach(_room);
            }
        }

        _temporaryItems.Clear();
        _nextTemporaryId = TemporaryItemIds.First;
        _nextTemporaryWallId = TemporaryItemIds.First;

        foreach (var item in items.ToList()) {
            if (item == null) {
                continue;
            }

            if (item.UserId == 0) {
                _store.AssignOwner(item.Id, _room.OwnerId);
            }

            if (MagicTileHeight.IsMagicTile(item.Definition.InteractionType)) {
                MagicTileHeight.Sync(item);
                UpdateItem(item);
            }

            if (item.IsFloorItem) {
                if (!_room.GetGameMap().ValidTile(item.GetX, item.GetY)) {
                    if (Music.RoomMusicDefinition.IsPlayer(item.Definition)) {
                        if (!_room.Music.ReturnInvalidPlayer(item)) {
                            continue;
                        }

                        item.LegacyDataString = "0";
                    }
                    else {
                        _store.ClearRoom(item.Id);
                    }

                    var client = _clients.GetClientByUserId(item.UserId);

                    if (client != null) {
                        // The item is already back in storage; an inventory that is not loaded picks it up later.
                        client.GetHabbo().Inventory?.Furniture.AddItem(item.ToInventoryItem());
                        client.Send(new FurniListUpdateComposer());
                    }

                    continue;
                }

                AdmitFloorItem(item);
            }
            else if (item.IsWallItem) {
                if (string.IsNullOrWhiteSpace(item.WallCoordinates)) {
                    _store.SaveWallPosition(item.Id, ":w=0,2 l=11,53 l");
                    item.WallCoordinates = ":w=0,2 l=11,53 l";
                }

                try {
                    item.WallCoordinates = WallPositionCheck($":{item.WallCoordinates.Split(':')[1]}");
                }
                catch {
                    _store.SaveWallPosition(item.Id, ":w=0,2 l=11,53 l");
                    item.WallCoordinates = ":w=0,2 l=11,53 l";
                }

                if (!_wallItems.ContainsKey(item.Id)) {
                    item.Attach(_room, _interactors, _travelStore, _rewards);
                    _wallItems.TryAdd(item.Id, item);
                }

                if (item.Definition.InteractionType == InteractionType.Moodlight) {
                    LoadMoodlightState(item);
                }
            }
        }

        var musicPlayer = _floorItems.Values.Where(item => Music.RoomMusicDefinition.IsPlayer(item.Definition)).OrderBy(item => item.Id).FirstOrDefault();

        if (musicPlayer != null) {
            _room.Music.Attach(musicPlayer);
        }

        foreach (var item in _floorItems.Values.ToList()) {
            _room.GetWired()?.AttachRoomItem(item);

            if (item.IsRoller) {
                GotRollers = true;
            }
            else if (item.Definition.InteractionType == InteractionType.Toner) {
                if (_room.TonerData == null) {
                    _room.TonerData = LoadToner(item);
                }
            }
            else if (item.IsWired) {
                if (_room == null) {
                    continue;
                }

                if (_room.GetWired() == null) {
                    continue;
                }

                _room.GetWired().LoadWiredBox(item);
            }
            else if (item.Definition.InteractionType == InteractionType.Hopper) {
                HopperCount++;
            }
        }

        _restorePoint.Clear();

        foreach (var item in GetWallAndFloor.Where(item => !item.IsTemporary)) {
            _restorePoint[item.Id] = RestorePoint(item);
        }
    }

    /// <summary>When the room unloads, every furni goes back to the place and state it had when the room loaded or when it was placed, after the normal save.</summary>
    public void RestoreLoadedStateOnDispose() => _restoreOnDispose = true;

    private Plus.HabboHotel.Items.Data.Moodlight.MoodlightData? LoadMoodlight(uint itemId) =>
        _metadata.LoadMoodlight(itemId) is { } record ? new Plus.HabboHotel.Items.Data.Moodlight.MoodlightData(itemId, record) : null;

    // The sidecar row is the moodlight's state; items.extra_data is not written on toggle, so it is rebuilt here.
    private void LoadMoodlightState(Item item)
    {
        var moodlight = LoadMoodlight(item.Id);

        if (moodlight == null) {
            return;
        }

        item.LegacyDataString = moodlight.GenerateExtraData();
        _room.MoodlightData ??= moodlight;
    }

    private Plus.HabboHotel.Items.Data.Toner.TonerData? LoadToner(Item item)
    {
        if (_metadata.LoadToner(item.Id) is not { } record) {
            return null;
        }

        var toner = new Plus.HabboHotel.Items.Data.Toner.TonerData(item.Id, record);
        var data = Plus.HabboHotel.Items.Data.Toner.TonerState.CreateData(toner);
        _room.TonerData = toner;
        item.ExtraData = data;

        return toner;
    }

    // Accepts the id the client knows a furni by (a Builders Club furni's band id) as well as the stored id.
    public Item? GetItem(uint pId)
    {
        pId = BuildersClubItemIds.FromWire(pId);

        if (_floorItems != null && _floorItems.ContainsKey(pId)) {
            Item? item = null;

            if (_floorItems.TryGetValue(pId, out item)) {
                return item;
            }
        }
        else if (_wallItems != null && _wallItems.ContainsKey(pId)) {
            Item? item = null;

            if (_wallItems.TryGetValue(pId, out item)) {
                return item;
            }
        }

        return null;
    }

    public void RemoveFurniture(GameClient session, uint id)
    {
        var item = GetItem(id);

        if (item != null) {
            RemoveFurniture(session, item);
        }
    }

    // announcing runs once the item has left the room, just before the clients hear about it.
    // pickerId is the user the clients show taking the item (its owner unless given); -1 names nobody.
    public bool RemoveFurniture(GameClient session, Item item, Action? announcing = null, int? pickerId = null)
    {
        if (item.ExtraData is not Plus.HabboHotel.Items.DataFormat.HighscoreDataFormat) {
            return RemoveFurniture(session, item, null, announcing, pickerId);
        }

        if (!TryReserveTransfers([item], out var transfer)) {
            return false;
        }

        var removed = RemoveFurniture(session, item, transfer, announcing, pickerId);

        if (removed) {
            CompleteTransfer(transfer!, item);
        }
        else {
            CancelUnstartedTransfer(transfer!);
        }

        return removed;
    }

    internal bool RemoveFurniture(GameClient session, Item item, RoomItemTransfer? transfer, Action? announcing = null, int? pickerId = null)
    {
        if (item.IsTemporary || !ReferenceEquals(GetItem(item.Id), item)) {
            return false;
        }

        lock (_payloadGate) {
            if (_pendingHighscores.ContainsKey(item.Id) || _payloadTransfers.ContainsKey(item.Id)
                && (transfer == null || !TransferIsCurrent(transfer, item))) {
                return false;
            }
        }

        // Before anything else changes: if the saved wired settings cannot be dropped, the box stays placed.
        _room.GetWired()?.ResetRoomItems([item]);

        if (item.Definition.InteractionType == InteractionType.FootballGate) {
            _room.GetSoccer().UnRegisterGate(item);
        }

        if (item.Definition.InteractionType != InteractionType.Gift) {
            item.Interactor.OnRemove(session, item);
        }

        if (item.Definition.InteractionType == InteractionType.GuildGate) {
            item.UpdateCounter = 0;
            item.UpdateNeeded = false;
        }

        if (!RemoveRoomItemCore(item, true, announcing, pickerId)) {
            return false;
        }

        EffectFurni.PickedUp(_room, item);

        return true;
    }

    /// <summary>Takes a used-up furni out of the room and deletes it, as when a pet eats the last bite of its food.</summary>
    public bool DeleteFurniture(Item item)
    {
        if (item.IsTemporary || !ReferenceEquals(GetItem(item.Id), item)) {
            return false;
        }

        return RemoveRoomItemCore(item, true, () =>
        {
            lock (_payloadGate) {
                _consumedItems.Add(item.Id);
            }
        });
    }

    private bool RemoveRoomItem(Item item) => RemoveRoomItemCore(item, true);

    // Remove Temporary Furni sends its own batch, so its removals are not announced one by one.
    private bool RemoveRoomItemCore(Item item, bool announce, Action? announcing = null, int? pickerId = null)
    {
        var inputs = _room.GetGameMap().Navigation?.Inputs;

        if (inputs != null && item.IsFloorItem) {
            lock (item.NavSync) {
                if (!_floorItems.TryRemove(new KeyValuePair<uint, Item>(item.Id, item))) {
                    return false;
                }

                inputs.Remove(item);
            }
        }

        if (item.IsWallItem) {
            if (!_wallItems.TryRemove(new KeyValuePair<uint, Item>(item.Id, item))) {
                return false;
            }
        }
        else if (inputs == null && !_floorItems.TryRemove(new KeyValuePair<uint, Item>(item.Id, item))) {
            return false;
        }

        announcing?.Invoke();
        var neverSent = FurniVisibility.ForgetRemoved(_room, item);

        if (announce && item.IsFloorItem && !neverSent) {
            _room.SendPacket(new ObjectRemoveComposer(item.Id, item.IsTemporary, pickerId ?? item.UserId));
        }
        else if (announce && item.IsWallItem && !neverSent) {
            _room.SendPacket(new ItemRemoveComposer(item.Id, pickerId ?? item.UserId));
        }

        if (item.IsFloorItem || item.IsTemporary) {
            _room.GetWired()?.DetachRoomItem(item);
        }

        //TODO: Recode this specific part
        if (item.IsFloorItem) {
            //mFloorItems.OnCycle();
            _room.GetGameMap().RemoveFromMap(item);
        }

        if (_room.TonerData?.ItemId == item.Id) {
            _room.TonerData = null;
        }

        RemoveItem(item);
        _room.GetGameMap().GenerateMaps();
        _room.GetGameMap().FlushPlacementUpdates();
        _room.GetRoomUserManager().UpdateUserStatusses();
        item.Detach(_room);

        return true;
    }

    private void CycleRollers()
    {
        var controller = ConfigurationItemStates.RollerSpeedController(_room);

        if (_rollers.IsEmpty && controller == null) {
            return;
        }

        var speed = RollerStepTicks - 1;

        if (_mRollerCycle < speed) {
            _mRollerCycle++;

            return;
        }

        if (!_rollers.IsEmpty) {
            _room.GetGameMap().Navigation.Executor.Rollers.Run(_rollers.Values.ToList());
        }

        _mRollerCycle = 0;

        if (controller != null) {
            InteractorRollerSpeed.AnimateStep(_room, controller);
        }
    }

    private void SaveFurniture()
    {
        try {
            lock (_payloadGate) {
                if (_movedItems.Count > 0) {
                    _store.SaveMoved(_movedItems.Values.Where(item => !item.IsTemporary).Select(ToSave).ToArray());
                }
            }
        }
        catch (Exception e) {
            ExceptionLogger.LogCriticalException(e);
        }
    }

    // Scores of a high score board are never reset, so its restore point carries no payload.
    private RoomItemSave RestorePoint(Item item) => item.ExtraData is Plus.HabboHotel.Items.DataFormat.HighscoreDataFormat ? ToSave(item) with { ExtraData = null } : ToSave(item);

    private RoomItemSave ToSave(Item item) => new(
        item.Id, item.GetX, item.GetY, item.GetZ, item.Rotation, SavePayload(item), item.WallCoordinates,
        item.IsWallItem && (!item.Definition.ItemName.Contains("wallpaper_single") || !item.Definition.ItemName.Contains("floor_single") ||
            !item.Definition.ItemName.Contains("landscape_single")));

    // announcing runs once the item is placed, just before the clients hear about it.
    public bool SetFloorItem(GameClient session, Item item, int newX, int newY, int newRot, bool newItem, bool onRoller, bool sendMessage, bool updateRoomUserStatuses = false, double height = -1, Plus.HabboHotel.Items.Wired.Modern.WiredCollisionPolicy? wiredCollision = null, bool deferPositionSave = false, Action? announcing = null, bool tellPlugins = true)
    {
        var (fromX, fromY, fromRotation) = (item.GetX, item.GetY, item.Rotation);
        var duplicate = newItem && _floorItems.ContainsKey(item.Id);
        var placed = PlaceFloor(session, item, newX, newY, newRot, newItem, onRoller, sendMessage, updateRoomUserStatuses, height, wiredCollision, null, deferPositionSave, announcing);

        if (placed && session != null && (newItem || fromX != item.GetX || fromY != item.GetY)) {
            _movedByUser[item.Id] = 0;
        }

        if (placed && !duplicate && tellPlugins && session?.GetHabbo() is { } habbo && _room.Plugins is { } plugins) {
            TellPlugins(plugins, habbo, item, newItem, fromX, fromY, fromRotation);
        }

        // Only a user's placement or move counts: a room load and wired movement do not republish a leaderboard.
        if (placed && session != null && !item.IsTemporary && item.Definition.WiredDescriptor?.CanonicalName == "wf_xtra_var_text_connector" && (newItem || fromX != item.GetX || fromY != item.GetY)) {
            _room.GetWired()?.TextConnectorMoved(item, newItem ? null : fromX, newItem ? null : fromY);
        }

        return placed;
    }

    /// <summary>True when a player may place or move the floor furni there now. Nothing changes, and the placement checks again.</summary>
    internal bool AllowsFloorItem(GameClient session, Item item, int newX, int newY, int newRot, bool newItem, double height) =>
        PlaceFloor(session, item, newX, newY, newRot, newItem, false, false, false, height, null, null, checkOnly: true);

    private void TellPlugins(IGamePlugins plugins, Habbo habbo, Item item, bool newItem, int fromX, int fromY, int fromRotation)
    {
        if (newItem) {
            plugins.FurniPlaced(habbo, _room, item);

            return;
        }

        if (fromX != item.GetX || fromY != item.GetY) {
            plugins.FurniMoved(habbo, _room, item, fromX, fromY);
        }

        if (fromRotation != item.Rotation) {
            plugins.FurniRotated(habbo, _room, item, fromRotation);
        }
    }

    public bool PersistFurnitureData(Item item, Plus.HabboHotel.Items.DataFormat.IFurniObjectData data, bool dataUpdateOnly = false) =>
        PersistFurnitureData(item, data, () => _metadata.SetBrandingData(item.Id, _room.Id, data.Serialize()), dataUpdateOnly);

    // A data save never moves the furni, so it does not depend on the placement rules of its tile.
    public bool PersistFurnitureData(Item item, Plus.HabboHotel.Items.DataFormat.IFurniObjectData data, Action persist, bool dataUpdateOnly = false)
    {
        RoomItemSnapshot snapshot;

        lock (_payloadGate) {
            lock (item.NavSync) {
                if (PayloadBlocked(item.Id) || item.IsTemporary || item.RoomId != _room.Id || !ReferenceEquals(GetItem(item.Id), item)) {
                    return false;
                }

                persist();
                item.ExtraData = data;
                snapshot = RoomItemSnapshot.Capture(item);
            }
        }

        if (FurniVisibility.IsConcealed(_room, item)) {
            return true;
        }

        if (dataUpdateOnly) {
            _room.SendPacket(new ObjectDataUpdateComposer(item.Id, snapshot.Data));

            return true;
        }

        _room.SendPacket(new ObjectUpdateComposer(snapshot));
        _room.SendPacket(new FurnitureMetadataComposer([snapshot]));

        return true;
    }

    // Prepared data is persisted inside the placement lock after every denial, then attached and published through the same path.
    public bool SetFloorItemData(GameClient session, Item item, Plus.HabboHotel.Items.DataFormat.IFurniObjectData data, Action persist)
    {
        if (item.ExtraData is not Plus.HabboHotel.Items.DataFormat.HighscoreDataFormat) {
            return PlaceFloor(session, item, item.GetX, item.GetY, item.Rotation, false, false, true, false, -1, null, (data, persist, null));
        }

        // Reserve before placement/item locks, and never run the existing persist callback under the payload gate.
        if (!TryReserveTransfers([item], out var transfer)) {
            return false;
        }

        var result = PlaceFloor(session, item, item.GetX, item.GetY, item.Rotation, false, false, true, false, -1, null, (data, persist, transfer));

        if (result) {
            return CompletePreparedPayload(transfer!, item, data);
        }

        CancelUnstartedTransfer(transfer!); // Begun/uncertain callbacks deliberately remain quarantined.

        return false;
    }

    private bool PlaceFloor(GameClient session, Item item, int newX, int newY, int newRot, bool newItem, bool onRoller, bool sendMessage, bool updateRoomUserStatuses, double height, Plus.HabboHotel.Items.Wired.Modern.WiredCollisionPolicy? wiredCollision, (Plus.HabboHotel.Items.DataFormat.IFurniObjectData Data, Action Persist, RoomItemTransfer? Transfer)? commit, bool deferPositionSave = false, Action? announcing = null, bool checkOnly = false)
    {
        // A user's move or placement stores only a direction the furni has (FurnitureDirections.Place). A republish in place, such as a
        // data save, is not a move: it keeps the stored rotation (a background saved at 2 keeps 2 though its asset lacks it).
        var inPlace = !newItem && newX == item.GetX && newY == item.GetY && newRot == item.Rotation;
        var (fromX, fromY, fromRotation) = (item.GetX, item.GetY, item.Rotation);

        if (session != null && !inPlace) {
            newRot = FurnitureDirections.Place(item.Definition, newRot);
        }

        if (item.IsTemporary && (!OwnsTemporary(item) || session != null && newItem
            || !Plus.HabboHotel.Items.Wired.Modern.WiredRoomOperations.CanPlaceItem(_room, item, newX, newY, newRot,
                height == -1 ? null : height, collision: wiredCollision))) {
            return false;
        }

        // A user with rights moves and rotates Place Furni copies. The copy is never stored, so the move runs as an anonymous one: no placement hooks or travel registration that write to storage.
        if (item.IsTemporary) {
            session = null!;
        }

        // The owner places a floor item (walkable or not) on the tile they stand on, and moves one onto it. Avatars only block server-side and Wired moves, never a user's own placement or move.
        bool HasBlockingUsers(int x, int y) => wiredCollision == null
            ? session == null && _room.GetGameMap().SquareHasUsers(x, y)
            : wiredCollision.BlocksUsers(_room.GetGameMap().GetRoomUsers(new(x, y)));
        var magic = MagicTileHeight.IsMagicTile(item.Definition.InteractionType);

        if (newItem) {
            if (item.IsWired) {
                if (item.Definition.WiredType == WiredBoxType.EffectRegenerateMaps &&
                    _room.GetRoomItemHandler().GetFloor.Count(x => x.Definition.WiredType == WiredBoxType.EffectRegenerateMaps) > 0) {
                    return false;
                }
            }
        }

        var map = _room.GetGameMap();

        if (newItem && item.IsFloorItem && !checkOnly) {
            item.EnableNavigationSynchronization();
        }

        var duplicate = false;
        var movesEffectFurni = !newItem && !onRoller && item.Definition.InteractionType == InteractionType.StandingEffect;
        var usersOnBefore = movesEffectFurni ? EffectFurni.UsersOn(_room, item) : [];

        lock (map.PlacementSync) {
            duplicate = newItem && _floorItems.ContainsKey(item.Id);

            if (!duplicate) {
                var itemsOnTile = GetFurniObjects(newX, newY);

                if (item.Definition.InteractionType == InteractionType.Roller && itemsOnTile.Count(x => x.Definition.InteractionType == InteractionType.Roller && x.Id != item.Id) > 0) {
                    return false;
                }

                var affectedTiles = Gamemap.GetAffectedTiles(item.Definition.Length, item.Definition.Width, newX, newY, newRot);
                var footprint = affectedTiles.Values.Select(tile => new Point(tile.X, tile.Y)).Append(new Point(newX, newY)).Distinct().ToArray();

                foreach (var tile in footprint) {
                    if (!map.ValidTile(tile.X, tile.Y)) {
                        return false;
                    }

                    if (magic && tile.X == map.Model.DoorX && tile.Y == map.Model.DoorY) {
                        return false;
                    }

                    var placement = map.ResolvePlacement(tile.X, tile.Y, item.Id, wiredCollision);

                    if (wiredCollision != null && map.GetCoordinatedItems(tile).Any(other => other.Id != item.Id && !wiredCollision.MovesWith(other)
                        && (wiredCollision.BlockingFurni.Contains(other.Id)
                            || (wiredCollision.Step || !magic && !placement.HasHelper) && wiredCollision.BlocksFurni(other)))) {
                        return false;
                    }

                    if (!magic) {
                        if (HasBlockingUsers(tile.X, tile.Y) && !item.Definition.IsSeat && !placement.HasHelper) {
                            return false;
                        }

                        if (height == -1 && !onRoller && !placement.CanStack) {
                            return false;
                        }
                    }
                }

                var newZ = height == -1
                    ? footprint.Max(tile => map.ResolvePlacement(tile.X, tile.Y, item.Id, wiredCollision).PlacementZ)
                    : height;

                if (!magic && height == -1 && !newItem && item.Rotation != newRot
                    && item.GetX == newX && item.GetY == newY
                    && !footprint.Any(tile => map.ResolvePlacement(tile.X, tile.Y, item.Id, wiredCollision).HasHelper)) {
                    newZ = Math.Max(newZ, item.GetZ);
                }

                if (magic) {
                    var floorZ = footprint.Max(tile => (double)map.Model.SqFloorHeight[tile.X, tile.Y]);
                    newZ = MagicTileHeight.Clamp(newZ, floorZ);
                }

                // The rotate button offers only the asset's directions, diagonals included.
                if (newRot != 8 && !FurnitureDirections.Allows(item.Definition, newRot)) {
                    newRot = 0;
                }

                if (checkOnly) {
                    return true;
                }

                if (!onRoller && session != null && item.Definition.InteractionType == InteractionType.Hopper) {
                    _travelStore.RegisterHopper(item.Id, _room.RoomId);
                }

                if (newItem) {
                    // Initialize private geometry before membership or navigation publication.
                    item.SetPlacementState(newX, newY, newZ, newRot);
                    item.RoomId = _room.RoomId;

                    if (item.IsFloorItem) {
                        duplicate = !AdmitFloorItem(item);
                    }
                    else if (item.IsWallItem) {
                        duplicate = !_wallItems.TryAdd(item.Id, item);
                    }
                }

                // Prepared data is written after every denial above and before any geometry, data, model or packet change below.
                if (commit is { } prepared && !duplicate) {
                    if (prepared.Transfer is { } transfer) {
                        if (!BeginTransferSql(transfer, [item])) {
                            return false;
                        }

                        prepared.Persist();

                        lock (_payloadGate) {
                            lock (item.NavSync) {
                                if (!TransferIsCurrent(transfer, item)) {
                                    return false;
                                }

                                item.ExtraData = prepared.Data;
                            }
                        }
                    }
                    else {
                        lock (_payloadGate) {
                            if (PayloadBlocked(item.Id)) {
                                return false;
                            }
                        }

                        prepared.Persist();
                        item.ExtraData = prepared.Data;
                    }
                }

                if (!duplicate) {
                    if (!newItem) {
                        map.RemoveFromMap(item, false);
                        item.SetPlacementState(newX, newY, newZ, newRot);
                    }

                    map.AddItemToMap(item, false, newItem);
                }
            }
        }

        if (checkOnly) {
            return false;
        }

        if (duplicate) {
            if (session != null) {
                session.SendNotification(_language.TryGetValue("room.item.already_placed"));
            }

            return true;
        }

        // Effects, Wired hooks, networking and persistence run only after the map commit.
        if (!newItem) {
            map.RemoveItemEffects(item);
        }

        map.AddItemEffects(item);

        // A newly admitted item's placement normalization is its initial state; a moved item's is a change.
        if (!onRoller && session != null) {
            var interactor = item.Interactor;

            using (newItem ? FurnitureStateEvents.Placing(_room, item) : null) {
                item.Moving = !newItem;

                try {
                    interactor.OnPlace(session, item);
                }
                finally {
                    item.Moving = false;
                }
            }

            if (!newItem && !inPlace) {
                interactor.OnMove(session, item, fromX, fromY, fromRotation);
            }
        }

        if (newItem && !onRoller && session != null && item.Definition.InteractionType == InteractionType.IceSkates) {
            _room.GetIceTag().Placed(session, item);
        }

        // A move across the edge of a hidden area adds or removes the furni for the clients instead of updating it.
        var settled = newItem ? [] : FurniVisibility.Reconcile(_room, [item]);

        if (newItem && item.Definition.InteractionType == InteractionType.Toner && _room.TonerData == null) {
            _room.TonerData = LoadToner(item);
        }

        announcing?.Invoke();

        if (sendMessage) {
            if (newItem) {
                _room.SendObject(item);
            }
            else if (!onRoller && !settled.Contains(item.Id)) {
                var furnitureSnapshot = session != null ? RoomItemSnapshot.CaptureUserMove(item) : RoomItemSnapshot.Capture(item);
                _room.SendPacket(new ObjectUpdateComposer(furnitureSnapshot));
                _room.SendPacket(new FurnitureMetadataComposer([furnitureSnapshot]));
            }
        }

        if (movesEffectFurni) {
            EffectFurni.Moved(_room, item, usersOnBefore, EffectFurni.UsersOn(_room, item));
        }

        UpdateItem(item);
        map.FlushPlacementUpdates();

        if (magic) {
            updateRoomUserStatuses = true;
        }

        if (newItem && item.IsFloorItem) {
            _room.GetWired()?.AttachRoomItem(item);
        }

        if (item.Definition.IsSeat) {
            updateRoomUserStatuses = true;
        }

        if (updateRoomUserStatuses) {
            _room.GetRoomUserManager().UpdateUserStatusses();
        }

        if (item.Definition.InteractionType == InteractionType.Tent || item.Definition.InteractionType == InteractionType.TentSmall) {
            _room.RemoveTent(item.Id);
            _room.AddTent(item.Id);
        }

        if (OwnsTemporary(item)) {
            return true;
        }

        // Wired movement already enters _movedItems through UpdateItem above, like roller moves.
        // Avoid a synchronous SQL round trip for each transient step/reset while owning the room.
        if (!deferPositionSave || newItem) {
            _store.PlaceFloor(item.Id, _room.RoomId, item.GetX, item.GetY, item.GetZ, item.Rotation);
        }

        if (newItem) {
            _restorePoint[item.Id] = RestorePoint(item);
        }

        return true;
    }


    public List<Item> GetFurniObjects(int x, int y) => _room.GetGameMap().GetCoordinatedItems(new(x, y));

    // Validation and the position commit share one placement state under the lock.
    public bool SetFloorItem(Item item, int newX, int newY, double newZ)
    {
        if (_room == null) {
            return false;
        }

        FloorMove[] move;

        lock (_room.GetGameMap().PlacementSync) {
            if (!CanMoveFloorItem(item, newX, newY, newZ)) {
                return false;
            }

            move = [new(item, newX, newY, ResolveFloorZ(item, newX, newY, newZ))];
            CommitFloorMoves(move);
        }

        SettleFloorMoves(move);

        return true;
    }

    // V2 roller groups and v2 in-place moves split the setter above into preflight, one positional commit
    // and one settle step. These mirror its rules exactly.
    internal bool CanMoveFloorItem(Item item, int newX, int newY, double newZ,
        Plus.HabboHotel.Items.Wired.Modern.WiredCollisionPolicy? collision = null)
    {
        if (item.IsTemporary && (!OwnsTemporary(item)
            || !Plus.HabboHotel.Items.Wired.Modern.WiredRoomOperations.CanMoveItem(_room, item, newX, newY, item.Rotation, newZ, collision: collision))) {
            return false;
        }

        if (!MagicTileHeight.IsMagicTile(item.Definition.InteractionType)) {
            return true;
        }

        var map = _room.GetGameMap();

        return !MoveFootprint(item, newX, newY).Any(tile => !map.ValidTile(tile.X, tile.Y)
            || tile.X == map.Model.DoorX && tile.Y == map.Model.DoorY && (newX != item.GetX || newY != item.GetY));
    }

    // The in-place setter's height adjustment: helpers are clamped to their footprint's floor.
    internal double ResolveFloorZ(Item item, int newX, int newY, double newZ)
    {
        if (!MagicTileHeight.IsMagicTile(item.Definition.InteractionType)) {
            return newZ;
        }

        var map = _room.GetGameMap();
        var footprint = MoveFootprint(item, newX, newY).Where(tile => map.ValidTile(tile.X, tile.Y)).ToArray();

        return footprint.Length == 0 ? newZ
            : MagicTileHeight.Clamp(newZ, footprint.Max(tile => (double)map.Model.SqFloorHeight[tile.X, tile.Y]));
    }

    // Map and position writes only. Callers hold PlacementSync from their CanMoveFloorItem preflight on.
    internal void CommitFloorMoves(IReadOnlyList<FloorMove> moves)
    {
        var map = _room.GetGameMap();

        lock (map.PlacementSync) {
            foreach (var move in moves) {
                map.RemoveFromMap(move.Item, false);
            }

            foreach (var move in moves) {
                var item = move.Item;
                item.SetState(move.X, move.Y, move.Z);
                map.AddItemToMap(item, false);
            }
        }
    }

    // Deferred effects, persistence, placement flush and posture refresh, once for the whole set.
    internal void SettleFloorMoves(IReadOnlyList<FloorMove> moves)
    {
        if (moves.Count == 0) {
            return;
        }

        var map = _room.GetGameMap();

        foreach (var item in moves.Select(move => move.Item)) {
            map.RemoveItemEffects(item);
            map.AddItemEffects(item);

            if (item.Definition.InteractionType == InteractionType.Toner && _room.TonerData == null) {
                _room.TonerData = LoadToner(item);
            }

            UpdateItem(item);
        }

        FurniVisibility.Reconcile(_room, moves.Select(move => move.Item).ToList());
        map.FlushPlacementUpdates();

        if (moves.Any(move => move.Item.Definition.InteractionType == InteractionType.WalkMagicTile)) {
            _room.GetRoomUserManager().UpdateUserStatusses();
        }
    }

    private static IEnumerable<Point> MoveFootprint(Item item, int x, int y)
        => Gamemap.GetAffectedTiles(item.Definition.Length, item.Definition.Width, x, y, item.Rotation)
            .Values.Select(tile => new Point(tile.X, tile.Y)).Append(new Point(x, y)).Distinct();

    public bool SetWallItem(GameClient session, Item item)
    {
        if (!item.IsWallItem || _wallItems.ContainsKey(item.Id)) {
            return false;
        }

        if (_floorItems.ContainsKey(item.Id)) {
            session.SendNotification(_language.TryGetValue("room.item.already_placed"));

            return true;
        }

        if (item.Definition.InteractionType == InteractionType.Hopper) {
            _travelStore.RegisterHopper(item.Id, _room.RoomId);
        }

        item.RoomId = _room.RoomId;
        item.Attach(_room, _interactors, _travelStore, _rewards);

        // The item is in the room before OnPlace, so the placement can change the item itself.
        if (!_wallItems.TryAdd(item.Id, item)) {
            item.Detach(_room);

            return false;
        }

        try {
            using (FurnitureStateEvents.Placing(_room, item)) {
                item.Interactor.OnPlace(session, item);
            }

            if (item.Definition.InteractionType == InteractionType.Moodlight) {
                LoadMoodlightState(item);
            }

            _store.PlaceWall(item.Id, _room.RoomId, item.GetX, item.GetY, item.GetZ, item.Rotation, item.WallCoordinates);
        }
        catch {
            _wallItems.TryRemove(new KeyValuePair<uint, Item>(item.Id, item));
            item.Detach(_room);
            throw;
        }

        _restorePoint[item.Id] = RestorePoint(item);
        _room.SendObject(item);

        if (session?.GetHabbo() is { } habbo) {
            _room.Plugins?.FurniPlaced(habbo, _room, item);
        }

        return true;
    }

    // Restore only attached wall instances; persistence failure leaves memory and packets untouched.
    internal bool MoveWallItem(Item item, string wallPosition, bool announce = true)
    {
        RoomItemSnapshot snapshot;

        lock (item.NavSync) {
            if (!item.IsWallItem || item.IsTemporary && !OwnsTemporary(item) || item.RoomId != _room.Id
                || !ReferenceEquals(GetItem(item.Id), item)) {
                return false;
            }

            var validated = WallPositionCheck(wallPosition);

            if (validated == null || string.Equals(item.WallCoordinates, validated, StringComparison.Ordinal)) {
                return false;
            }

            if (!item.IsTemporary) {
                _store.MoveWall(item.Id, _room.Id, validated);
            }

            item.WallCoordinates = validated;
            snapshot = RoomItemSnapshot.Capture(item);
        }

        if (announce && !FurniVisibility.Reconcile(_room, [item]).Contains(item.Id)) {
            _room.SendPacket(new ItemUpdateComposer(snapshot));
            _room.SendPacket(new FurnitureMetadataComposer([snapshot]));
        }

        return true;
    }

    public void UpdateItem(Item item)
    {
        if (item == null || item.IsTemporary) {
            return;
        }

        if (!_movedItems.ContainsKey(item.Id)) {
            _movedItems.TryAdd(item.Id, item);
        }
    }


    public void RemoveItem(Item item)
    {
        if (item == null) {
            return;
        }

        lock (_payloadGate) {
            _movedItems.TryRemove(new KeyValuePair<uint, Item>(item.Id, item));
        }

        lock (_playingBalls) {
            _playingBalls.Remove(item);
        }

        _rollers.TryRemove(new KeyValuePair<uint, Item>(item.Id, item));
    }

    // Rollers run after the avatars step in the room tick.
    public void OnRollerCycle()
    {
        var waited = _movedByUser.Keys.ToArray();

        if (GotRollers || !_rollers.IsEmpty || ConfigurationItemStates.RollerSpeedController(_room) != null) {
            try {
                CycleRollers();
            }
            catch //(Exception e)
            {
                // Logging.LogThreadException(e.ToString(), "rollers for room with ID " + room.RoomId);
                GotRollers = false;
            }
        }

        foreach (var id in waited) {
            _movedByUser.TryRemove(id, out _);
        }
    }

    // Furni a user places or moves onto a tile, or Wired moves to another tile, waits one room tick before a roller takes it.
    // A roller moved that way waits one room tick before it carries its load.
    internal bool WaitsForRoller(Item item) => _movedByUser.ContainsKey(item.Id);

    internal void WaitForRoller(Item item) => _movedByUser[item.Id] = 0;

    private readonly Dictionary<Item, long> _playingBalls = [];
    private long _itemTick;

    internal void PlayPetBall(Item ball)
    {
        lock (_playingBalls) {
            if (!ReferenceEquals(GetItem(ball.Id), ball)) {
                return;
            }

            _playingBalls[ball] = _itemTick + (int)(TimeSpan.FromSeconds(3.5) / RoomCycle.Interval);
            SetPetBallState(ball, "1");
        }
    }

    private static void SetPetBallState(Item ball, string state)
    {
        if (ball.ExtraData is not LegacyDataFormat) {
            ball.ExtraData = new LegacyDataFormat();
        }

        ball.LegacyDataString = state;
        ball.UpdateUsedState();
    }

    public void OnCycle()
    {
        lock (_playingBalls) {
            _itemTick++;

            foreach (var (ball, stopAt) in _playingBalls) {
                if (_itemTick >= stopAt) {
                    _playingBalls.Remove(ball);

                    if (ReferenceEquals(GetItem(ball.Id), ball)) {
                        SetPetBallState(ball, "0");
                    }
                }
            }
        }

        if (_roomItemUpdateQueue.Count > 0) {
            var addItems = new List<Item>();

            while (_roomItemUpdateQueue.Count > 0) {
                var item = (Item)null;

                if (_roomItemUpdateQueue.TryDequeue(out item)) {
                    item.ProcessUpdates();

                    if (item.UpdateCounter > 0) {
                        addItems.Add(item);
                    }
                }
            }

            foreach (var item in addItems.ToList()) {
                if (item == null) {
                    continue;
                }

                _roomItemUpdateQueue.Enqueue(item);
            }
        }
    }

    // A pet package opening has already stored the replacement's room, height and rotation.
    internal void PublishStoredFloorItem(Item item)
    {
        var map = _room.GetGameMap();

        lock (map.PlacementSync) {
            if (!AdmitFloorItem(item)) {
                return;
            }

            map.AddItemToMap(item, handleGameItem: false);
            _restorePoint[item.Id] = RestorePoint(item);
        }

        map.AddItemEffects(item);
        _room.GetWired()?.AttachRoomItem(item);
        _room.SendObject(item);
    }

    // Admission serializes membership and record publication with pickup. Only
    // that transaction shares NavSync; callbacks do not.
    internal bool AdmitFloorItem(Item item)
    {
        if (_floorItems.TryGetValue(item.Id, out var admitted)) {
            return ReferenceEquals(admitted, item) && ReferenceEquals(item.GetRoom(), _room);
        }

        item.Attach(_room, _interactors, _travelStore, _rewards);
        var inputs = _room.GetGameMap().Navigation?.Inputs;

        if (inputs == null) {
            if (_floorItems.TryAdd(item.Id, item)) {
                _room.IceTagAdmitted(item);

                return true;
            }

            if (_floorItems.TryGetValue(item.Id, out admitted) && ReferenceEquals(admitted, item)) {
                return true;
            }

            item.Detach(_room);

            return false;
        }

        item.EnableNavigationSynchronization();

        lock (item.NavSync) {
            if (!_floorItems.TryAdd(item.Id, item)) {
                if (_floorItems.TryGetValue(item.Id, out admitted) && ReferenceEquals(admitted, item)) {
                    return true;
                }

                item.Detach(_room);

                return false;
            }

            inputs.Attach(item);
            _room.IceTagAdmitted(item);

            return true;
        }
    }

    public List<Item> RemoveItems(GameClient session)
    {
        if (session.GetHabbo().Inventory is not { } inventory) {
            return [];
        }

        var owned = GetWallAndFloor.Where(item => !item.IsTemporary && item.UserId == session.GetHabbo().Id).ToArray();

        if (!TryReserveTransfers(owned, out var transfer)) {
            return [];
        }

        try {
            _room.GetWired()?.ResetRoomItems(owned);
        }
        catch {
            CancelUnstartedTransfer(transfer!);
            throw;
        }

        var removed = new List<Item>();

        foreach (var item in owned) {
            if (!TransferIsCurrent(transfer!, item)) {
                return removed;
            }

            if (item.IsFloorItem) {
                var inputs = _room.GetGameMap().Navigation?.Inputs;

                if (inputs == null) {
                    if (!_floorItems.TryRemove(new KeyValuePair<uint, Item>(item.Id, item))) {
                        continue;
                    }
                }
                else {
                    lock (item.NavSync) {
                        if (!_floorItems.TryRemove(new KeyValuePair<uint, Item>(item.Id, item))) {
                            continue;
                        }

                        inputs.Remove(item);
                    }
                }

                _room.GetWired()?.DetachRoomItem(item);
                inventory.Furniture.AddItem(item.ToInventoryItem());
                _room.SendPacket(new ObjectRemoveComposer(item.Id, item.IsTemporary, item.UserId));
            }
            else if (item.IsWallItem) {
                if (!_wallItems.TryRemove(new KeyValuePair<uint, Item>(item.Id, item))) {
                    continue;
                }

                inventory.Furniture.AddItem(item.ToInventoryItem());
                _room.SendPacket(new ItemRemoveComposer(item.Id, item.UserId));
            }

            // A Builders Club furni goes nowhere: the inventory refuses it.
            if (!item.IsBuildersClub) {
                session.Send(new FurniListAddComposer(InventoryItemSnapshot.Capture(item.ToInventoryItem(), _room.FindGuildAppearance(item.GroupId))));
            }

            item.Detach(_room);
            CompleteTransfer(transfer!, item);
            removed.Add(item);
        }

        _rollers.Clear();
        _room.GetGameMap().GenerateMaps();
        _room.GetGameMap().FlushPlacementUpdates();

        return removed;
    }

    public bool CheckPosItem(Item item, int newX, int newY, int newRot)
    {
        try {
            var dictionary = Gamemap.GetAffectedTiles(item.Definition.Length, item.Definition.Width, newX, newY, newRot);

            if (!_room.GetGameMap().ValidTile(newX, newY)) {
                return false;
            }

            foreach (var coord in dictionary.Values) {
                if (_room.GetGameMap().Model.DoorX == coord.X && _room.GetGameMap().Model.DoorY == coord.Y) {
                    return false;
                }
            }

            if (_room.GetGameMap().Model.DoorX == newX && _room.GetGameMap().Model.DoorY == newY) {
                return false;
            }

            foreach (var coord in dictionary.Values) {
                if (!_room.GetGameMap().ValidTile(coord.X, coord.Y)) {
                    return false;
                }
            }

            double num = _room.GetGameMap().Model.SqFloorHeight[newX, newY];

            if (item.Rotation == newRot && item.GetX == newX && item.GetY == newY && item.GetZ != num) {
                return false;
            }

            if (_room.GetGameMap().Model.SqState[newX, newY] != SquareState.Open) {
                return false;
            }

            foreach (var coord in dictionary.Values) {
                if (_room.GetGameMap().Model.SqState[coord.X, coord.Y] != SquareState.Open) {
                    return false;
                }
            }

            if (!item.Definition.IsSeat) {
                if (_room.GetGameMap().SquareHasUsers(newX, newY)) {
                    return false;
                }

                foreach (var coord in dictionary.Values) {
                    if (_room.GetGameMap().SquareHasUsers(coord.X, coord.Y)) {
                        return false;
                    }
                }
            }

            var furniObjects = GetFurniObjects(newX, newY);
            var collection = new List<Item>();
            var list3 = new List<Item>();

            foreach (var coord in dictionary.Values) {
                var list4 = GetFurniObjects(coord.X, coord.Y);

                if (list4 != null) {
                    collection.AddRange(list4);
                }
            }

            if (furniObjects == null) {
                furniObjects = new();
            }

            list3.AddRange(furniObjects);
            list3.AddRange(collection);

            foreach (var i in list3) {
                if (i.Id != item.Id && !i.Definition.Stackable) {
                    return false;
                }
            }

            return true;
        }
        catch {
            return false;
        }
    }


    public ICollection<Item> GetRollers() => _rollers.Values;

    public void Dispose()
    {
        uint[] consumed;

        lock (_payloadGate) {
            consumed = _consumedItems.ToArray();
        }

        if (consumed.Length > 0) {
            try {
                _store.DeleteConsumed(_room.RoomId, consumed);
            }
            catch (System.Data.Common.DbException error) when (error.IsTransient) {
                _store.DeleteConsumed(_room.RoomId, consumed);
            }

            lock (_payloadGate) {
                _consumedItems.ExceptWith(consumed);
            }
        }

        SaveFurniture();

        if (_restoreOnDispose) {
            try {
                _store.Restore(_room.Id, _restorePoint.Values.ToArray());
            }
            catch (Exception e) {
                ExceptionLogger.LogCriticalException(e);
            }
        }

        foreach (var item in GetWallAndFloor.ToList()) {
            if (item == null) {
                continue;
            }

            if (item.IsFloorItem || item.IsTemporary) {
                _room.GetWired()?.DetachRoomItem(item);
            }

            item.Destroy();
        }

        _movedItems.Clear();
        _rollers.Clear();
        _wallItems.Clear();
        _floorItems.Clear();
        _temporaryItems.Clear();
        _roomItemUpdateQueue = null;
    }
}

internal readonly record struct FloorMove(Item Item, int X, int Y, double Z);
