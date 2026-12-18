using Plus.Communication.Packets.Outgoing.Rooms.Engine;
using System.Collections.Concurrent;
using System.Drawing;
using Microsoft.Extensions.Logging;
using Plus.Core;
using Plus.Core.Settings;
using Plus.Database;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Rooms.Games;
using Plus.HabboHotel.Rooms.Games.Teams;
using Plus.HabboHotel.Rooms.PathFinding;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Users.Inventory.Furniture;

namespace Plus.HabboHotel.Rooms;

public class Gamemap
{
    private ConcurrentDictionary<Point, List<uint>> _coordinatedItems;
    private double[,] _itemHeightMap;
    // Map mutations and snapshot capture share a lock; delivery never holds it.
    private readonly object _placementLock = new();
    private readonly Dictionary<Point, short> _placementMap = new();
    private readonly HashSet<Point> _placementDirty = new();
    internal object PlacementSync => _placementLock;
    private readonly Queue<PlacementDelivery> _placementOutbound = new();
    private long _placementVersion;
    private long _placementDeliveredVersion;
    private bool _placementSending;
    private bool _placementClosed;
    private readonly Room _placementRoom;
    // Arrays belong exclusively to the queued snapshot and are never changed after capture.
    private sealed record PlacementRecipient(GameClient Session, RoomUser Visit);
    private sealed record PlacementDelivery(long Version, short[,] Heights,
        HeightMapUpdateComposer.Tile[]? Changes, RoomUser[] Visits, GameClient? EntrySession = null)
    {
        public bool Entry => EntrySession != null;
    }
    private short[,]? _placementSnapshot;
    private int _placementWidth;
    private int _placementHeight;

    internal readonly record struct PlacementTile(double PlacementZ, bool CanStack, bool HasHelper);

    internal PlacementTile ResolvePlacement(int x, int y, uint? excluding = null,
        Plus.HabboHotel.Items.Wired.Modern.WiredCollisionPolicy? collision = null)
    {
        var items = GetCoordinatedItems(new(x, y)).Where(item => item.Id != excluding && collision?.MovesWith(item) != true).ToArray();
        var helpers = items.Where(item => MagicTileHeight.IsMagicTile(item.Definition.InteractionType)).ToArray();

        if (helpers.Length > 0) {
            return new(helpers.Max(item => item.GetZ), true, true);
        }

        var height = Math.Max(Model.SqFloorHeight[x, y], items.Select(item => item.TotalHeight).DefaultIfEmpty(0).Max());
        var canStack = (Model.SqState[x, y] != SquareState.Blocked || IsWiredDoorLanding(new(x, y), collision))
            && !items.Any(item => !item.Definition.Stackable && (collision == null || !collision.ThroughFurni.Contains(item.Id)));

        return new(height, canStack, false);
    }

    // Furni To User moves the furni onto a user on the door tile, even where the heightmap marks that tile 'x'. Other placement keeps the door tile closed.
    internal bool IsWiredDoorLanding(Point point, Plus.HabboHotel.Items.Wired.Modern.WiredCollisionPolicy? collision) =>
        collision?.OntoDoor == true && point.X == Model.DoorX && point.Y == Model.DoorY;

    internal static short EncodePlacement(PlacementTile tile) => (short)(Math.Clamp((int)Math.Round(tile.PlacementZ * 256), 0, 0x3fff)
        | (tile.CanStack ? 0 : 0x4000));

    /// <summary>The height map value of a tile as the clients have it.</summary>
    internal short ClientTileValue(int x, int y) => EncodePlacement(ResolvePlacement(x, y));

    public short[,] PlacementHeightMap()
    {
        lock (_placementLock) {
            var result = new short[Model.MapSizeX, Model.MapSizeY];

            for (var y = 0; y < Model.MapSizeY; y++) {
                for (var x = 0; x < Model.MapSizeX; x++) {
                    result[x, y] = EncodePlacement(ResolvePlacement(x, y));
                }
            }

            return result;
        }
    }

    internal IReadOnlyList<HeightMapUpdateComposer.Tile> RebuildPlacementUpdates()
    {
        lock (_placementLock) {
            if (_placementClosed) {
                return Array.Empty<HeightMapUpdateComposer.Tile>();
            }

            var changed = new List<HeightMapUpdateComposer.Tile>();

            foreach (var point in _placementDirty.OrderBy(tile => tile.Y).ThenBy(tile => tile.X)) {
                if (!ValidTile(point.X, point.Y)) {
                    continue;
                }

                var value = EncodePlacement(ResolvePlacement(point.X, point.Y));
                // Before the first mutation the projection is the model's floor with no furniture.
                var previous = _placementMap.TryGetValue(point, out var stored) ? stored
                    : EncodePlacement(new(Model.SqFloorHeight[point.X, point.Y], point.X < StaticModel.MapSizeX && point.Y < StaticModel.MapSizeY && StaticModel.SqState[point.X, point.Y] != SquareState.Blocked, false));
                _placementMap[point] = value;

                if (value != previous) {
                    changed.Add(new(point.X, point.Y, value));
                }
            }

            _placementDirty.Clear();

            return changed;
        }
    }

    internal void NotifyPlacementState(Item item)
    {
        lock (_placementLock) {
            if (_placementClosed) {
                return;
            }

            foreach (var point in item.GetCoords) {
                _placementDirty.Add(point);
            }
        }

        FlushPlacementUpdates();
    }

    public void FlushPlacementUpdates()
    {
        lock (_placementLock) {
            if (_placementClosed) {
                return;
            }

            var changed = RebuildPlacementUpdates();
            var resized = _placementWidth != Model.MapSizeX || _placementHeight != Model.MapSizeY;
            _placementWidth = Model.MapSizeX;
            _placementHeight = Model.MapSizeY;

            if (changed.Count != 0 || resized) {
                // Byte-sized delta counts/coordinates cannot represent larger maps.
                var full = resized || changed.Any(tile => tile.X > byte.MaxValue || tile.Y > byte.MaxValue);
                // Reuse unchanged cell heights instead of resolving every furniture stack for every move.
                // Clone before patching: queued full snapshots must remain immutable for reentrant delivery.
                var snapshot = _placementSnapshot;

                if (snapshot == null || resized) {
                    snapshot = PlacementHeightMap();
                }
                else {
                    snapshot = (short[,])snapshot.Clone();

                    foreach (var tile in changed) {
                        snapshot[tile.X, tile.Y] = tile.Value;
                    }
                }

                _placementSnapshot = snapshot;
                _placementOutbound.Enqueue(new(++_placementVersion, snapshot, full ? null : changed.ToArray(), CapturePlacementVisits()));
            }
        }

        DrainPlacementUpdates();
    }

    private void MarkPlacementDirty(Point point)
    {
        lock (_placementLock) {
            if (!_placementClosed) {
                _placementDirty.Add(point);
            }
        }
    }

    internal void SendPlacementHeightMap(GameClient session)
    {
        var hiddenTiles = FurniVisibility.HiddenTiles(_placementRoom);

        lock (_placementLock) {
            if (_placementClosed) {
                return;
            }

            var visits = CapturePlacementVisits();

            if (visits.Length == 0) {
                return;
            }

            var heights = PlacementHeightMap();

            // The entry marks the tiles of a hider that is on as 0xFFFF.
            foreach (var (x, y) in hiddenTiles) {
                heights[x, y] = -1;
            }

            _placementOutbound.Enqueue(new(++_placementVersion, heights, null, visits, session));
        }

        DrainPlacementUpdates();
    }

    // Capture visit identities with the projection under _placementLock; client lookup belongs to delivery.
    private RoomUser[] CapturePlacementVisits() => _placementRoom.GetRoomUserManager()?.GetRoomUsers().ToArray() ?? [];

    private bool IsCurrentPlacementRecipient(PlacementRecipient recipient)
    {
        lock (_placementLock) {
            if (_placementClosed || _placementRoom.MDisposed || !recipient.Session.IsAuthenticated
                || !ReferenceEquals(recipient.Session.GetHabbo()?.CurrentRoom, _placementRoom)) {
                return false;
            }

            return ReferenceEquals(_placementRoom.GetRoomUserManager()?.GetRoomUserByVirtualId(recipient.Visit.VirtualId), recipient.Visit);
        }
    }

    internal void ClosePlacementUpdates()
    {
        lock (_placementLock) {
            _placementClosed = true;
            _placementOutbound.Clear();
            _placementDirty.Clear();
        }
    }

    private void DrainPlacementUpdates()
    {
        // A recursive caller must leave delivery to a later flush after its mutation completes.
        if (Monitor.IsEntered(_placementLock)) {
            return;
        }

        lock (_placementLock) {
            // Never wait for a sender: synchronous disconnect can be waiting for the caller's Wired lock.
            if (_placementClosed || _placementSending) {
                return;
            }

            _placementSending = true;
        }

        while (true) {
            PlacementDelivery delivery;

            lock (_placementLock) {
                if (_placementClosed || !_placementOutbound.TryDequeue(out delivery!)) {
                    _placementSending = false;

                    return;
                }

                // A full latest snapshot replaces consecutive superseded broadcasts, including their deltas.
                // Entry snapshots keep their place in the queue and are never discarded.
                while (!delivery.Entry && _placementOutbound.TryPeek(out var next)
                    && !next.Entry && next.Version > delivery.Version) {
                    delivery = _placementOutbound.Dequeue() with { Changes = null };
                }

                if (delivery.Version <= _placementDeliveredVersion) {
                    continue;
                }

                _placementDeliveredVersion = delivery.Version;
            }

            try {
                // Enumerate eligibility immediately before each client's send, including every delta chunk.
                // A client can leave while an earlier recipient's synchronous send callback is still running.
                var recipients = delivery.Visits.Select(visit => (Session: visit.GetClient(), Visit: visit))
                    .Where(pair => pair.Session != null && (delivery.EntrySession == null || ReferenceEquals(pair.Session, delivery.EntrySession)))
                    .Select(pair => new PlacementRecipient(pair.Session!, pair.Visit)).ToArray();
                var currentClients = recipients.Where(IsCurrentPlacementRecipient).Select(recipient => recipient.Session);
                bool CanSend(GameClient client) => recipients.Any(recipient => ReferenceEquals(recipient.Session, client)
                    && IsCurrentPlacementRecipient(recipient));
                bool SupportsDelta(GameClient client) => client.Revision?.InternalIdToOutgoingIdMapping
                    .ContainsKey(Plus.Communication.Packets.Outgoing.ServerPacketHeader.HeightMapUpdateComposer) == true;

                if (delivery.Changes != null) {
                    foreach (var chunk in delivery.Changes.Chunk(byte.MaxValue)) {
                        GameClient.SendBroadcast(new HeightMapUpdateComposer(chunk), currentClients.Where(SupportsDelta), CanSend);
                    }
                }

                var needsFull = currentClients.Where(client => client.Revision?.InternalIdToOutgoingIdMapping
                    .ContainsKey(Plus.Communication.Packets.Outgoing.ServerPacketHeader.HeightMapComposer) == true
                    && (delivery.Changes == null || !SupportsDelta(client)));
                GameClient.SendBroadcast(new HeightMapComposer(delivery.Heights), needsFull, CanSend);
            }
            catch (Exception error) {
                // Send failures cannot roll back a completed mutation or stop later queued snapshots.
                ExceptionLogger.LogException(error);
            }
        }
    }

    internal Item? WalkMagicAt(int x, int y) => x == Model.DoorX && y == Model.DoorY ? null
        : GetCoordinatedItems(new(x, y)).Where(item => item.Definition.InteractionType == InteractionType.WalkMagicTile)
            .OrderByDescending(item => item.GetZ).ThenByDescending(item => item.Id).FirstOrDefault();

    private bool IgnoreStacktool(Item item) => item.Definition.InteractionType == InteractionType.Stacktool
        && _settings.TryGetValue("pathfinding.stacktool_legacy_collision", "1") == "0";

    private Room _room;
    private readonly ISettingsManager _settings;
    private byte[,] _structuralMap;
    private Point[] _roamTargets;
    private ConcurrentDictionary<Point, List<RoomUser>> _userMap;

    public Gamemap(Room room, RoomModel model, ILogger<RoomNavigation> navigationLogger,
        ISettingsManager settings, IGroupManager groups, IDatabase database, IRewardTrackManager rewards)
    {
        _room = room;
        _settings = settings;
        _placementRoom = room;
        StaticModel = model;
        var pathfindingSettings = PathfindingSettings.Load(settings);
        Navigation = new(room, model, pathfindingSettings, navigationLogger, groups, database, rewards);
        Gates = new(room, () => Navigation.GateOccupancy);
        DiagonalEnabled = true;
        Model = new(StaticModel);
        _placementWidth = Model.MapSizeX;
        _placementHeight = Model.MapSizeY;
        _coordinatedItems = new();
        _itemHeightMap = new double[Model.MapSizeX, Model.MapSizeY];
        _userMap = new();
        // Floor that stays valid while RoomUserManager zeroes live tiles under standing users.
        GameMap = new byte[Model.MapSizeX, Model.MapSizeY];
        FillFloorStates(GameMap);
        _structuralMap = (byte[,])GameMap.Clone();
    }

    public RoomNavigation Navigation { get; }

    public GateTransitionService Gates { get; }

    public bool DiagonalEnabled { get; set; }

    public DynamicRoomModel Model { get; private set; }

    public RoomModel StaticModel { get; private set; }

    public byte[,] EffectMap { get; private set; }

    public byte[,] GameMap { get; private set; }

    public void AddUserToMap(RoomUser user, Point coord)
    {
        if (user.Movement.RegisteredMapCoordinate is { } previous) {
            RemoveUserFromMap(user, previous);
        }

        user.Movement.RegisteredMapCoordinate = coord;

        if (_userMap.ContainsKey(coord)) {
            _userMap[coord].Add(user);
        }
        else {
            var users = new List<RoomUser>
            {
                user
            };
            _userMap.TryAdd(coord, users);
        }
    }

    public void TeleportToItem(RoomUser user, Item item)
    {
        if (item == null || user == null) {
            return;
        }

        Navigation.ForcePlace(user, item.GetX, item.GetY, item.GetZ, ForceResolution.ExactZ);
    }

    public void UpdateUserMovement(Point oldCoord, Point newCoord, RoomUser user)
    {
        RemoveUserFromMap(user, oldCoord);
        AddUserToMap(user, newCoord);
    }

    public void RemoveUserFromMap(RoomUser user, Point coord)
    {
        coord = user.Movement.RegisteredMapCoordinate ?? coord;
        user.Movement.RegisteredMapCoordinate = null;

        if (_userMap.TryGetValue(coord, out var registered)) {
            registered.RemoveAll(other => ReferenceEquals(other, user));
        }
    }

    public bool MapGotUser(Point coord) => GetRoomUsers(coord).Count > 0;

    public List<RoomUser> GetRoomUsers(Point coord)
    {
        if (_userMap.ContainsKey(coord)) {
            return _userMap[coord];
        }

        return new();
    }

    public bool TryGetRandomWalkableSquare(out Point square) => TryGetRandomWalkableSquare(false, out square);

    public bool TryGetRandomWalkableSquare(bool ignoreOccupancy, out Point square)
    {
        var targets = ignoreOccupancy ? RoamTargets() : LiveOpenTiles();

        if (targets.Length == 0) {
            square = default;

            return false;
        }

        square = targets[Random.Shared.Next(targets.Length)];

        return true;
    }

    public Point GetRandomWalkableSquare()
    {
        if (TryGetRandomWalkableSquare(out var square)) {
            return square;
        }

        // Invalid-door repair still expects a point when the model has no floor.
        return new(0, 0);
    }

    internal Point[] WalkableSquares() => RoamTargets();

    private Point[] LiveOpenTiles()
    {
        if (GameMap == null || Model == null) {
            return Array.Empty<Point>();
        }

        var width = GameMap.GetLength(0);
        var height = GameMap.GetLength(1);
        var targets = new List<Point>();

        for (var y = 0; y < height; y++) {
            for (var x = 0; x < width; x++) {
                if (x == Model.DoorX && y == Model.DoorY) {
                    continue;
                }

                if (GameMap[x, y] == 1) {
                    targets.Add(new(x, y));
                }
            }
        }

        return targets.ToArray();
    }

    private Point[] RoamTargets()
    {
        var cached = _roamTargets;

        if (cached != null) {
            return cached;
        }

        var map = _structuralMap ?? GameMap;

        if (map == null || Model == null) {
            return _roamTargets = Array.Empty<Point>();
        }

        var width = map.GetLength(0);
        var height = map.GetLength(1);
        var targets = new List<Point>();

        for (var y = 0; y < height; y++) {
            for (var x = 0; x < width; x++) {
                if (x == Model.DoorX && y == Model.DoorY) {
                    continue;
                }

                // Freeroam historically picked open floor only, not seats or beds.
                if (map[x, y] == 1) {
                    targets.Add(new(x, y));
                }
            }
        }

        return _roamTargets = targets.ToArray();
    }

    private void FillFloorStates(byte[,] map)
    {
        var width = map.GetLength(0);
        var height = map.GetLength(1);

        for (var y = 0; y < height; y++) {
            for (var x = 0; x < width; x++) {
                if (x == Model.DoorX && y == Model.DoorY) {
                    map[x, y] = 3;
                }
                else if (Model.SqState != null && x < Model.SqState.GetLength(0) && y < Model.SqState.GetLength(1) && Model.SqState[x, y] == SquareState.Open) {
                    map[x, y] = 1;
                }
                else if (Model.SqState != null && x < Model.SqState.GetLength(0) && y < Model.SqState.GetLength(1) && Model.SqState[x, y] == SquareState.Seat) {
                    map[x, y] = 2;
                }
                else {
                    map[x, y] = 0;
                }
            }
        }
    }

    private void CopyStructural()
    {
        if (GameMap == null) {
            return;
        }

        _structuralMap = (byte[,])GameMap.Clone();
        _roamTargets = null;
    }

    private void WriteStructural(int x, int y, byte state)
    {
        var map = _structuralMap;

        if (map == null || (uint)x >= (uint)map.GetLength(0) || (uint)y >= (uint)map.GetLength(1)) {
            return;
        }

        if (map[x, y] == state) {
            return;
        }

        map[x, y] = state;
        _roamTargets = null;
    }

    // V2 only: the walkability ConstructMapForItem writes when an item is the top of its cell
    // (1 walkable or an open floor gate, 3 seat/bed/small tent, otherwise 0). Mirrors that legacy rule.
    internal byte ItemWalkState(Item item)
    {
        if (item.Definition.Walkable) {
            return 1;
        }

        if (item.GetZ <= Model.SqFloorHeight[item.GetX, item.GetY] + 0.1 && item.Definition.InteractionType == InteractionType.Gate
            && item.LegacyDataString == "1") {
            return 1;
        }

        return item.Definition.IsSeat || item.Definition.InteractionType is InteractionType.Bed or InteractionType.TentSmall
            ? (byte)3 : (byte)0;
    }

    private byte StructuralTile(int x, int y)
    {
        var map = _structuralMap ?? GameMap;

        if (map == null || (uint)x >= (uint)map.GetLength(0) || (uint)y >= (uint)map.GetLength(1)) {
            return 0;
        }

        return map[x, y];
    }

    public bool IsInMap(int x, int y)
    {
        var walkableSquares = new List<Point>();

        for (var dY = 0; dY < GameMap.GetUpperBound(1); dY++) {
            for (var dX = 0; dX < GameMap.GetUpperBound(0); dX++) {
                if (StaticModel.DoorX != dX && StaticModel.DoorY != dY && GameMap[dX, dY] == 1) {
                    walkableSquares.Add(new(dX, dY));
                }
            }
        }

        if (walkableSquares.Contains(new(x, y))) {
            return true;
        }

        return false;
    }

    public void AddToMap(Item item)
    {
        AddItemToMap(item);
    }

    private void SetDefaultValue(int x, int y)
    {
        Navigation?.ReleaseFloorStatus(x, y);
        GameMap[x, y] = 0;
        EffectMap[x, y] = 0;
        _itemHeightMap[x, y] = 0.0;

        if (x == Model.DoorX && y == Model.DoorY) {
            GameMap[x, y] = 3;
        }
        else if (Model.SqState[x, y] == SquareState.Open) {
            GameMap[x, y] = 1;
        }
        else if (Model.SqState[x, y] == SquareState.Seat) {
            GameMap[x, y] = 2;
        }

        WriteStructural(x, y, GameMap[x, y]);
    }

    public void UpdateMapForItem(Item item)
    {
        lock (_placementLock) {
            RemoveFromMapCore(item);
            AddItemToMapCore(item);
        }

        RemoveItemEffects(item);
        AddItemEffects(item);
        FlushPlacementUpdates();
    }

    public void GenerateMaps(bool checkLines = true)
    {
        Item[] items;

        lock (_placementLock) {
            GenerateMapsCore(checkLines);
            items = _room.GetRoomItemHandler().GetFloor.ToArray();
        }

        foreach (var item in items) {
            AddItemEffects(item);
        }
    }

    private void GenerateMapsCore(bool checkLines)
    {
        Navigation?.Inputs.MarkAllDirty();
        Navigation?.ReleaseFloorStatuses();
        var maxX = 0;
        var maxY = 0;
        _coordinatedItems = new();

        for (var y = 0; y < Model.MapSizeY; y++) {
            for (var x = 0; x < Model.MapSizeX; x++) {
                MarkPlacementDirty(new(x, y));
            }
        }

        if (checkLines) {
            var items = _room.GetRoomItemHandler().GetFloor.ToArray();

            foreach (var item in items.ToList()) {
                if (item == null) {
                    continue;
                }

                if (item.GetX > Model.MapSizeX && item.GetX > maxX) {
                    maxX = item.GetX;
                }

                if (item.GetY > Model.MapSizeY && item.GetY > maxY) {
                    maxY = item.GetY;
                }
            }

            Array.Clear(items, 0, items.Length);
            items = null;
        }

        if (maxY > Model.MapSizeY - 1 || maxX > Model.MapSizeX - 1) {
            if (maxX < Model.MapSizeX) {
                maxX = Model.MapSizeX;
            }

            if (maxY < Model.MapSizeY) {
                maxY = Model.MapSizeY;
            }

            Model.SetMapsize(maxX + 7, maxY + 7);
            GenerateMapsCore(false);

            return;
        }

        if (maxX != StaticModel.MapSizeX || maxY != StaticModel.MapSizeY) {
            EffectMap = new byte[Model.MapSizeX, Model.MapSizeY];
            GameMap = new byte[Model.MapSizeX, Model.MapSizeY];
            _itemHeightMap = new double[Model.MapSizeX, Model.MapSizeY];

            //if (modelRemap)
            //    Model.Generate(); //Clears model
            for (var line = 0; line < Model.MapSizeY; line++) {
                for (var chr = 0; chr < Model.MapSizeX; chr++) {
                    GameMap[chr, line] = 0;
                    EffectMap[chr, line] = 0;

                    if (chr == Model.DoorX && line == Model.DoorY) {
                        GameMap[chr, line] = 3;
                    }
                    else if (Model.SqState[chr, line] == SquareState.Open) {
                        GameMap[chr, line] = 1;
                    }
                    else if (Model.SqState[chr, line] == SquareState.Seat) {
                        GameMap[chr, line] = 2;
                    }
                    else if (Model.SqState[chr, line] == SquareState.Pool) {
                        EffectMap[chr, line] = 6;
                    }
                }
            }
        }
        else {
            EffectMap = new byte[Model.MapSizeX, Model.MapSizeY];
            GameMap = new byte[Model.MapSizeX, Model.MapSizeY];
            _itemHeightMap = new double[Model.MapSizeX, Model.MapSizeY];

            for (var line = 0; line < Model.MapSizeY; line++) {
                for (var chr = 0; chr < Model.MapSizeX; chr++) {
                    GameMap[chr, line] = 0;
                    EffectMap[chr, line] = 0;

                    if (chr == Model.DoorX && line == Model.DoorY) {
                        GameMap[chr, line] = 3;
                    }
                    else if (Model.SqState[chr, line] == SquareState.Open) {
                        GameMap[chr, line] = 1;
                    }
                    else if (Model.SqState[chr, line] == SquareState.Seat) {
                        GameMap[chr, line] = 2;
                    }
                    else if (Model.SqState[chr, line] == SquareState.Pool) {
                        EffectMap[chr, line] = 6;
                    }
                }
            }
        }

        var tmpItems = _room.GetRoomItemHandler().GetFloor.ToArray();

        foreach (var item in tmpItems) {
            foreach (var coord in item.GetCoords) {
                AddCoordinatedItem(item, coord);
            }
        }

        foreach (var item in tmpItems.ToList()) {
            if (item == null) {
                continue;
            }

            if (!AddItemToMapCore(item)) {
                continue;
            }
        }

        Array.Clear(tmpItems, 0, tmpItems.Length);
        tmpItems = null;
        // Later steps must not rebuild roam targets.
        CopyStructural();

        try {
            GameMap[Model.DoorX, Model.DoorY] = 3;
            WriteStructural(Model.DoorX, Model.DoorY, 3);
        }
        catch { }
    }

    private bool ConstructMapForItem(Item item, Point coord)
    {
        try {
            if (coord.X > Model.MapSizeX - 1) {
                Model.AddX();
                GenerateMapsCore(true);

                return false;
            }

            if (coord.Y > Model.MapSizeY - 1) {
                Model.AddY();
                GenerateMapsCore(true);

                return false;
            }

            MarkPlacementDirty(coord);

            // Ordinary furniture keeps the legacy bridge support over model void.
            // Helpers override walking without changing the underlying floor geometry.
            if (!MagicTileHeight.IsMagicTile(item.Definition.InteractionType)
                && Model.SqState[coord.X, coord.Y] == SquareState.Blocked) {
                Model.OpenSquare(coord.X, coord.Y, item.GetZ);
            }

            var walkMagic = WalkMagicAt(coord.X, coord.Y);

            if (walkMagic != null) {
                Navigation?.ReleaseFloorStatus(coord.X, coord.Y);
                GameMap[coord.X, coord.Y] = 1;
                _itemHeightMap[coord.X, coord.Y] = walkMagic.GetZ - Model.SqFloorHeight[coord.X, coord.Y];
                EffectMap[coord.X, coord.Y] = 0;
                WriteStructural(coord.X, coord.Y, 1);

                return true;
            }

            if (IgnoreStacktool(item)) {
                return true;
            }

            if (_itemHeightMap[coord.X, coord.Y] <= item.TotalHeight) {
                _itemHeightMap[coord.X, coord.Y] = item.TotalHeight - Model.SqFloorHeight[item.GetX, item.GetY];
                EffectMap[coord.X, coord.Y] = 0;

                switch (item.Definition.InteractionType) {
                    case InteractionType.Pool:
                        EffectMap[coord.X, coord.Y] = 1;
                        break;
                    case InteractionType.NormalSkates:
                        EffectMap[coord.X, coord.Y] = 2;
                        break;
                    case InteractionType.IceSkates:
                        EffectMap[coord.X, coord.Y] = 3;
                        break;
                    case InteractionType.SnowboardSlope:
                        EffectMap[coord.X, coord.Y] = 7;
                        break;
                    case InteractionType.Lowpool:
                        EffectMap[coord.X, coord.Y] = 4;
                        break;
                    case InteractionType.Haloweenpool:
                        EffectMap[coord.X, coord.Y] = 5;
                        break;
                }

                //SwimHalloween
                Navigation?.ReleaseFloorStatus(coord.X, coord.Y);

                if (item.Definition.Walkable) // If this item is walkable and on the floor, allow users to walk here.
                {
                    if (GameMap[coord.X, coord.Y] != 3) {
                        GameMap[coord.X, coord.Y] = 1;
                    }
                }
                else if (item.GetZ <= Model.SqFloorHeight[item.GetX, item.GetY] + 0.1 && item.Definition.InteractionType == InteractionType.Gate &&
                         item.LegacyDataString == "1") // If this item is a gate, open, and on the floor, allow users to walk here.
                {
                    if (GameMap[coord.X, coord.Y] != 3) {
                        GameMap[coord.X, coord.Y] = 1;
                    }
                }
                else if (item.Definition.IsSeat || item.Definition.InteractionType == InteractionType.Bed || item.Definition.InteractionType == InteractionType.TentSmall) {
                    GameMap[coord.X, coord.Y] = 3;
                }
                else // Finally, if it's none of those, block the square.
                {
                    if (GameMap[coord.X, coord.Y] != 3) {
                        GameMap[coord.X, coord.Y] = 0;
                    }
                }
            }

            // Set bad maps
            if (item.Definition.InteractionType == InteractionType.Bed || item.Definition.InteractionType == InteractionType.TentSmall) {
                Navigation?.ReleaseFloorStatus(coord.X, coord.Y);
                GameMap[coord.X, coord.Y] = 3;
            }

            WriteStructural(coord.X, coord.Y, GameMap[coord.X, coord.Y]);
        }
        catch (Exception e) {
            ExceptionLogger.LogException(e);
        }

        return true;
    }

    public void AddCoordinatedItem(Item item, Point coord)
    {
        var items = new List<uint>(); //mCoordinatedItems[CoordForItem];

        if (!_coordinatedItems.TryGetValue(coord, out items)) {
            items = new();

            if (!items.Contains(item.Id)) {
                items.Add(item.Id);
            }

            if (!_coordinatedItems.ContainsKey(coord)) {
                _coordinatedItems.TryAdd(coord, items);
            }
        }
        else {
            if (!items.Contains(item.Id)) {
                items.Add(item.Id);
                _coordinatedItems[coord] = items;
            }
        }
    }

    public List<Item> GetCoordinatedItems(Point coord)
    {
        var point = new Point(coord.X, coord.Y);
        var items = new List<Item>();

        if (_coordinatedItems.ContainsKey(point)) {
            var ids = _coordinatedItems[point];
            items = GetItemsFromIds(ids);

            return items;
        }

        return new();
    }

    public bool RemoveCoordinatedItem(Item item, Point coord)
    {
        var point = new Point(coord.X, coord.Y);

        if (_coordinatedItems != null && _coordinatedItems.ContainsKey(point)) {
            _coordinatedItems[point].RemoveAll(x => x == item.Id);

            return true;
        }

        return false;
    }

    private void AddSpecialItems(Item item)
    {
        switch (item.Definition.InteractionType) {
            case InteractionType.FootballGate:
                _room.GetSoccer().RegisterGate(item);
                break;
            case InteractionType.Banzaifloor: {
                    _room.GetBanzai().AddTile(item, item.Id);
                    break;
                }
            case InteractionType.Banzaipyramid: {
                    _room.GetGameItemHandler().AddPyramid(item, item.Id);
                    break;
                }
            case InteractionType.Gate when item.Definition.ItemName == "wf_pyramid":
                _room.GetGameItemHandler().AddHiddenPyramid(item);
                break;
            case InteractionType.Banzaitele: {
                    _room.GetGameItemHandler().AddTeleport(item, item.Id);
                    item.LegacyDataString = "";
                    break;
                }
            case InteractionType.Banzaipuck: {
                    _room.GetBanzai().AddPuck(item);
                    break;
                }
            case InteractionType.Football: {
                    _room.GetSoccer().AddBall(item);
                    break;
                }
            case InteractionType.FreezeTileBlock: {
                    _room.GetFreeze().AddFreezeBlock(item);
                    break;
                }
            case InteractionType.FreezeTile: {
                    _room.GetFreeze().AddFreezeTile(item);
                    break;
                }
            case InteractionType.Freezeexit: {
                    _room.GetFreeze().AddExitTile(item);
                    break;
                }
        }
    }

    private void RemoveSpecialItem(Item item)
    {
        switch (item.Definition.InteractionType) {
            case InteractionType.FootballGate:
                _room.GetSoccer().UnRegisterGate(item);
                break;
            case InteractionType.Banzaifloor:
                _room.GetBanzai().RemoveTile(item.Id);
                break;
            case InteractionType.Banzaipuck:
                _room.GetBanzai().RemovePuck(item.Id);
                break;
            case InteractionType.Banzaipyramid:
                _room.GetGameItemHandler().RemovePyramid(item.Id);
                break;
            case InteractionType.Banzaitele:
                _room.GetGameItemHandler().RemoveTeleport(item.Id);
                break;
            case InteractionType.Football:
                _room.GetSoccer().RemoveBall(item.Id);
                break;
            case InteractionType.FreezeTile:
                _room.GetFreeze().RemoveFreezeTile(item.Id);
                break;
            case InteractionType.FreezeTileBlock:
                _room.GetFreeze().RemoveFreezeBlock(item.Id);
                break;
            case InteractionType.Freezeexit:
                _room.GetFreeze().RemoveExitTile(item.Id);
                break;
        }
    }

    public bool RemoveFromMap(Item item, bool handleGameItem)
    {
        bool removed;

        lock (_placementLock) {
            removed = RemoveFromMapCore(item);
        }

        if (handleGameItem) {
            RemoveItemEffects(item);
        }

        return removed;
    }

    internal void RemoveItemEffects(Item item)
    {
        RemoveSpecialItem(item);

        if (GameManager.TeamOf(item.Definition.InteractionType) is var team and not Team.None) {
            _room.GetGameManager().RemoveFurnitureFromTeam(item, team);
        }

        if (_room.GotSoccer()) {
            _room.GetSoccer().OnGateRemove(item);
        }
    }

    private bool RemoveFromMapCore(Item item)
    {
        var isRemoved = false;

        foreach (var coord in item.GetCoords.ToList()) {
            if (RemoveCoordinatedItem(item, coord)) {
                isRemoved = true;
            }
        }

        var conflictedName = new ConcurrentDictionary<Point, List<Item>>();

        foreach (var tile in item.GetCoords.ToList()) {
            var point = new Point(tile.X, tile.Y);

            if (_coordinatedItems.ContainsKey(point)) {
                var ids = _coordinatedItems[point];
                var items = GetItemsFromIds(ids);

                if (!conflictedName.ContainsKey(tile)) {
                    conflictedName.TryAdd(tile, items);
                }
            }

            MarkPlacementDirty(point);
            SetDefaultValue(tile.X, tile.Y);
        }

        foreach (var coord in conflictedName.Keys.ToList()) {
            if (!conflictedName.ContainsKey(coord)) {
                continue;
            }

            var subItems = conflictedName[coord];

            foreach (var subItem in subItems.ToList()) {
                ConstructMapForItem(subItem, coord);
            }
        }

        conflictedName.Clear();
        conflictedName = null;

        return isRemoved;
    }

    public bool RemoveFromMap(Item item) => RemoveFromMap(item, true);

    public bool AddItemToMap(Item item, bool handleGameItem, bool newItem = true)
    {
        bool added;

        lock (_placementLock) {
            added = AddItemToMapCore(item);
        }

        if (handleGameItem) {
            AddItemEffects(item);
        }

        return added;
    }

    internal void AddItemEffects(Item item)
    {
        AddSpecialItems(item);

        if (GameManager.TeamOf(item.Definition.InteractionType) is var team and not Team.None) {
            _room.GetGameManager().AddFurnitureToTeam(item, team);
        }

        switch (item.Definition.InteractionType) {
            case InteractionType.Freezeexit: {
                    _room.GetFreeze().AddExitTile(item);
                    break;
                }
            case InteractionType.Roller: {
                    if (!_room.GetRoomItemHandler().GetRollers().Contains(item)) {
                        _room.GetRoomItemHandler().TryAddRoller(item.Id, item);
                    }

                    break;
                }
        }
    }

    private bool AddItemToMapCore(Item item)
    {
        if (item.Definition.Type != ItemType.Floor) {
            return true;
        }

        foreach (var coord in item.GetCoords.ToList()) {
            AddCoordinatedItem(item, new(coord.X, coord.Y));
        }

        if (item.GetX > Model.MapSizeX - 1) {
            Model.AddX();
            GenerateMapsCore(true);

            return false;
        }

        if (item.GetY > Model.MapSizeY - 1) {
            Model.AddY();
            GenerateMapsCore(true);

            return false;
        }

        var @return = true;

        foreach (var coord in item.GetCoords) {
            if (!ConstructMapForItem(item, coord)) {
                @return = false;
            }
            else {
                @return = true;
            }
        }

        return @return;
    }


    public bool CanWalk(int x, int y, bool @override)
    {
        if (@override) {
            return true;
        }

        if (_room.GetRoomUserManager().GetUserForSquare(x, y) != null && !_room.RoomBlockingEnabled) {
            return false;
        }

        return true;
    }

    public bool AddItemToMap(Item item, bool newItem = true) => AddItemToMap(item, true, newItem);

    public bool ItemCanMove(Item item, Point moveTo)
    {
        var points = GetAffectedTiles(item.Definition.Length, item.Definition.Width, moveTo.X, moveTo.Y, item.Rotation).Values.ToList();

        if (points == null || points.Count == 0) {
            return true;
        }

        foreach (var coord in points) {
            if (coord.X >= Model.MapSizeX || coord.Y >= Model.MapSizeY) {
                return false;
            }

            if (!SquareIsOpen(coord.X, coord.Y, false)) {
                return false;
            }
        }

        return true;
    }

    public byte GetFloorStatus(Point coord)
    {
        if (coord.X > GameMap.GetUpperBound(0) || coord.Y > GameMap.GetUpperBound(1)) {
            return 1;
        }

        return GameMap[coord.X, coord.Y];
    }

    public void SetFloorStatus(int x, int y, byte status)
    {
        GameMap[x, y] = status;
        WriteStructural(x, y, status);
        Navigation?.SetFloorStatus(x, y, status);
    }

    public double GetHeightForSquareFromData(Point coord)
    {
        if (coord.X > Model.SqFloorHeight.GetUpperBound(0) ||
            coord.Y > Model.SqFloorHeight.GetUpperBound(1)) {
            return 1;
        }

        return Model.SqFloorHeight[coord.X, coord.Y];
    }

    public bool CanRollItemHere(int x, int y)
    {
        if (!ValidTile(x, y)) {
            return false;
        }

        if (Model.SqState[x, y] == SquareState.Blocked) {
            return false;
        }

        return true;
    }

    public bool SquareIsOpen(int x, int y, bool pOverride)
    {
        if (Model.MapSizeX - 1 < x || Model.MapSizeY - 1 < y) {
            return false;
        }

        return CanWalk(GameMap[x, y], pOverride);
    }

    public bool GetHighestItemForSquare(Point square, out Item item)
    {
        var items = GetAllRoomItemForSquare(square.X, square.Y);
        item = null;
        double highestZ = -1;

        if (items != null && items.Count > 0) {
            foreach (var uItem in items.ToList()) {
                if (uItem == null) {
                    continue;
                }

                if (uItem.TotalHeight > highestZ) {
                    highestZ = uItem.TotalHeight;
                    item = uItem;
                }
            }
        }
        else {
            return false;
        }

        return true;
    }

    public double GetHeightForSquare(Point coord)
    {
        if (GetHighestItemForSquare(coord, out var rItem)) {
            if (rItem != null) {
                return rItem.TotalHeight;
            }
        }

        return 0.0;
    }

    public Point GetChaseMovement(Item item)
    {
        var distance = 99;
        var coord = new Point(0, 0);
        var iX = item.GetX;
        var iY = item.GetY;
        var x = false;

        foreach (var user in _room.GetRoomUserManager().GetRoomUsers()) {
            if (user.X == item.GetX || item.GetY == user.Y) {
                if (user.X == item.GetX) {
                    var difference = Math.Abs(user.Y - item.GetY);

                    if (difference < distance) {
                        distance = difference;
                        coord = user.Coordinate;
                        x = false;
                    }
                    else {
                        continue;
                    }
                }
                else if (user.Y == item.GetY) {
                    var difference = Math.Abs(user.X - item.GetX);

                    if (difference < distance) {
                        distance = difference;
                        coord = user.Coordinate;
                        x = true;
                    }
                    else {
                        continue;
                    }
                }
                else {
                    continue;
                }
            }
        }

        if (distance > 5) {
            return item.GetSides().OrderBy(_ => Guid.NewGuid()).FirstOrDefault();
        }

        if (x && distance < 99) {
            if (iX > coord.X) {
                iX--;

                return new(iX, iY);
            }

            iX++;

            return new(iX, iY);
        }

        if (!x && distance < 99) {
            if (iY > coord.Y) {
                iY--;

                return new(iX, iY);
            }

            iY++;

            return new(iX, iY);
        }

        return item.Coordinate;
    }

    public static bool CanWalk(byte state, bool overriding)
    {
        if (!overriding) {
            if (state == 3) {
                return true;
            }

            if (state == 1) {
                return true;
            }

            return false;
        }

        return true;
    }

    public bool ItemCanBePlaced(int x, int y)
    {
        if (Model.MapSizeX - 1 < x || Model.MapSizeY - 1 < y ||
            x == Model.DoorX && y == Model.DoorY) {
            return false;
        }

        return GameMap[x, y] == 1;
    }

    public double SqAbsoluteHeight(int x, int y)
    {
        var points = new Point(x, y);

        if (_coordinatedItems.TryGetValue(points, out var ids)) {
            var items = GetItemsFromIds(ids);

            return SqAbsoluteHeight(x, y, items);
        }

        return Model.SqFloorHeight[x, y];
        /*
        if (mCoordinatedItems.ContainsKey(Points))
        {
            List<Item> Items = new List<Item>();
            foreach (Item Item in mCoordinatedItems[Points].ToArray())
            {
                if (!Items.Contains(Item))
                    Items.Add(Item);
            }
            return SqAbsoluteHeight(X, Y, Items);
        }*/
    }

    public double SqAbsoluteHeight(int x, int y, List<Item> itemsOnSquare)
    {
        try {
            if (WalkMagicAt(x, y) is { } walkMagic) {
                return walkMagic.GetZ;
            }

            var deduct = false;
            double highestStack = 0;
            var deductable = 0.0;

            if (itemsOnSquare != null && itemsOnSquare.Count > 0) {
                foreach (var item in itemsOnSquare.ToList()) {
                    if (item == null || IgnoreStacktool(item)) {
                        continue;
                    }

                    if (item.TotalHeight > highestStack) {
                        if (item.Definition.IsSeat || item.Definition.InteractionType == InteractionType.Bed || item.Definition.InteractionType == InteractionType.TentSmall) {
                            deduct = true;
                            deductable = item.Definition.Height;
                        }
                        else {
                            deduct = false;
                        }

                        highestStack = item.TotalHeight;
                    }
                }
            }

            double floorHeight = Model.SqFloorHeight[x, y];
            var stackHeight = highestStack - Model.SqFloorHeight[x, y];

            if (deduct) {
                stackHeight -= deductable;
            }

            if (stackHeight < 0) {
                stackHeight = 0;
            }

            return floorHeight + stackHeight;
        }
        catch (Exception e) {
            ExceptionLogger.LogException(e);

            return 0;
        }
    }

    public bool ValidTile(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Model.MapSizeX || y >= Model.MapSizeY) {
            return false;
        }

        return true;
    }

    public static Dictionary<int, ThreeDCoord> GetAffectedTiles(int length, int width, int posX, int posY, int rotation)
    {
        // A diagonal covers the tiles of the quarter turn it rounds up to: (direction + 45) % 360 / 90.
        if (rotation is 1 or 3 or 5 or 7) {
            rotation = (rotation + 1) % 8;
        }

        var x = 0;
        var pointList = new Dictionary<int, ThreeDCoord>();

        if (length > 1) {
            if (rotation == 0 || rotation == 4) {
                for (var i = 1; i < length; i++) {
                    pointList.Add(x++, new(posX, posY + i, i));

                    for (var j = 1; j < width; j++) {
                        pointList.Add(x++, new(posX + j, posY + i, i < j ? j : i));
                    }
                }
            }
            else if (rotation == 2 || rotation == 6) {
                for (var i = 1; i < length; i++) {
                    pointList.Add(x++, new(posX + i, posY, i));

                    for (var j = 1; j < width; j++) {
                        pointList.Add(x++, new(posX + i, posY + j, i < j ? j : i));
                    }
                }
            }
        }

        if (width > 1) {
            if (rotation == 0 || rotation == 4) {
                for (var i = 1; i < width; i++) {
                    pointList.Add(x++, new(posX + i, posY, i));

                    for (var j = 1; j < length; j++) {
                        pointList.Add(x++, new(posX + i, posY + j, i < j ? j : i));
                    }
                }
            }
            else if (rotation == 2 || rotation == 6) {
                for (var i = 1; i < width; i++) {
                    pointList.Add(x++, new(posX, posY + i, i));

                    for (var j = 1; j < length; j++) {
                        pointList.Add(x++, new(posX + j, posY + i, i < j ? j : i));
                    }
                }
            }
        }

        return pointList;
    }

    public List<Item> GetItemsFromIds(List<uint> input)
    {
        if (input == null || input.Count == 0) {
            return new();
        }

        uint[] ids;

        lock (input) {
            ids = input.ToArray();
        }

        var handler = _room.GetRoomItemHandler();
        var items = new List<Item>(ids.Length);
        // A short stack is cheaper to scan than to hash.
        var seen = ids.Length > 16 ? new HashSet<Item>(ids.Length, ReferenceEqualityComparer.Instance) : null;

        foreach (var id in ids) {
            if (handler.GetItem(id) is { } item && (seen?.Add(item) ?? !items.Contains(item))) {
                items.Add(item);
            }
        }

        return items;
    }

    public List<Item> GetRoomItemForSquare(int pX, int pY, double minZ)
    {
        var itemsToReturn = new List<Item>();
        var coord = new Point(pX, pY);

        if (_coordinatedItems.ContainsKey(coord)) {
            var itemsFromSquare = GetItemsFromIds(_coordinatedItems[coord]);

            foreach (var item in itemsFromSquare) {
                if (item.GetZ > minZ) {
                    if (item.GetX == pX && item.GetY == pY) {
                        itemsToReturn.Add(item);
                    }
                }
            }
        }

        return itemsToReturn;
    }

    public List<Item> GetRoomItemForSquare(int pX, int pY)
    {
        var coord = new Point(pX, pY);
        //List<RoomItem> itemsFromSquare = new List<RoomItem>();
        var itemsToReturn = new List<Item>();

        if (_coordinatedItems.ContainsKey(coord)) {
            var itemsFromSquare = GetItemsFromIds(_coordinatedItems[coord]);

            foreach (var item in itemsFromSquare) {
                if (item.Coordinate.X == coord.X && item.Coordinate.Y == coord.Y) {
                    itemsToReturn.Add(item);
                }
            }
        }

        return itemsToReturn;
    }

    public List<Item> GetAllRoomItemForSquare(int x, int y)
    {
        var coord = new Point(x, y);
        var items = new List<Item>();

        if (_coordinatedItems.TryGetValue(coord, out var ids)) {
            items = GetItemsFromIds(ids);
        }
        else {
            items = new();
        }

        return items;
    }

    public bool SquareHasUsers(int x, int y) => MapGotUser(new(x, y));


    public static bool TilesTouching(int x1, int y1, int x2, int y2)
    {
        if (!(Math.Abs(x1 - x2) > 1 || Math.Abs(y1 - y2) > 1)) {
            return true;
        }

        if (x1 == x2 && y1 == y2) {
            return true;
        }

        return false;
    }

    public static int TileDistance(int x1, int y1, int x2, int y2) => Math.Abs(x1 - x2) + Math.Abs(y1 - y2);

    // The open tile next to the furni that is nearest to (x, y). With freeOfUsers a tile with a user on it does not count.
    internal Point? NearestTouchingTile(Item item, int x, int y, bool freeOfUsers)
    {
        Point? best = null;
        var bestDistance = int.MaxValue;

        for (var dy = -1; dy <= 1; dy++) {
            for (var dx = -1; dx <= 1; dx++) {
                var tileX = item.GetX + dx;
                var tileY = item.GetY + dy;

                if ((dx == 0 && dy == 0) || !ValidTile(tileX, tileY) || !SquareIsOpen(tileX, tileY, false)
                    || (freeOfUsers && SquareHasUsers(tileX, tileY))) {
                    continue;
                }

                var distance = (tileX - x) * (tileX - x) + (tileY - y) * (tileY - y);

                if (distance < bestDistance) {
                    best = new(tileX, tileY);
                    bestDistance = distance;
                }
            }
        }

        return best;
    }

    public void Dispose()
    {
        lock (_placementLock) {
            if (Model == null) {
                return;
            }

            ClosePlacementUpdates();
            _userMap.Clear();
            Model.Destroy();
            _coordinatedItems.Clear();
            Array.Clear(GameMap, 0, GameMap.Length);
            Array.Clear(EffectMap, 0, EffectMap.Length);
            Array.Clear(_itemHeightMap, 0, _itemHeightMap.Length);
            _userMap = null;
            _structuralMap = null;
            _roamTargets = null;
            GameMap = null;
            EffectMap = null;
            _itemHeightMap = null;
            _coordinatedItems = null;
            Model = null;
            _room = null;
            StaticModel = null;
        }
    }
}
