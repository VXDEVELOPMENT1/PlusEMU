using System.Diagnostics.CodeAnalysis;
using System.Collections.Concurrent;
using Dapper;
using Microsoft.Extensions.Logging;
using Plus.Core;
using Plus.Core.Language;
using Plus.Database;
using Plus.HabboHotel.GameClients;
using Plus.Utilities;

namespace Plus.HabboHotel.Rooms;

public class RoomManager : IRoomManager, IStartable
{
    private readonly ILogger<RoomManager> _logger;
    private readonly IDatabase _database;
    private readonly ILanguageManager _languageManager;

    private readonly object _roomLoadingSync;
    private readonly HashSet<uint> _unloadingRooms = new();
    private readonly TimeProvider _clock;
    private readonly IRoomFactory _roomFactory;
    private readonly IRoomDataLoader _roomData;

    private readonly ConcurrentDictionary<string, RoomModel> _roomModels;

    private readonly ConcurrentDictionary<uint, Room> _rooms;

    private DateTimeOffset _cycleLastExecution;
    private DateTimeOffset _wiredLastExecution;
    private readonly ConcurrentDictionary<uint, Room> _fastWiredRooms = new();
    private readonly ConcurrentDictionary<uint, Room> _pendingFullRooms = new();


    public RoomManager(ILogger<RoomManager> logger, IDatabase database, ILanguageManager languageManager, TimeProvider clock, IRoomFactory roomFactory, IRoomDataLoaderFactory roomDataFactory)
    {
        _logger = logger;
        _database = database;
        _languageManager = languageManager;
        _clock = clock;
        _roomFactory = roomFactory;
        _roomModels = new();
        _rooms = new();
        _roomLoadingSync = new();
        _roomData = roomDataFactory.Create(this);
    }

    public int Count => _rooms.Count;

    public void OnCycle()
    {
        try {
            // Only the monotonic clock: a wall clock correction would move a pass off the grid or skip it when the poll lands on its instant.
            // Whole ms, like the Wired engine: a boundary that kept one poll's fraction of a ms made the next on-time poll read 499.x ms, so
            // the room tick started 25 ms late and the fast pass at its instant ran the Wired output due on it before its UserUpdate.
            var monotonicMs = (long)_clock.GetElapsedTime(0).TotalMilliseconds;
            var now = DateTimeOffset.UnixEpoch.AddMilliseconds(monotonicMs);
            var fullPass = RoomCycle.IsDue(_cycleLastExecution, now);

            if (fullPass) {
                _cycleLastExecution = RoomCycle.Boundary(now, monotonicMs);

                foreach (var room in _rooms.Values.ToList()) {
                    if (room.IsCrashed) {
                        continue;
                    }

                    // Only a full pass still running is a missed tick; a wired pass holding the slot defers the tick without counting.
                    var tick = RoomCycle.Next(RoomCycle.FullPassRunning(room), room.IsLagging);

                    if (tick.Start) {
                        if (RoomCycle.TryStart(room, room.ProcessRoom, full: true)) {
                            room.IsLagging = 0;
                            _pendingFullRooms.TryRemove(new KeyValuePair<uint, Room>(room.Id, room));
                        }
                        else {
                            _pendingFullRooms[room.Id] = room;
                        }
                    }
                    else {
                        room.IsLagging = tick.Lag;
                        _pendingFullRooms[room.Id] = room;

                        if (tick.Crashed) {
                            room.IsCrashed = true;
                            _logger.LogError("Room {RoomId} crashed after its pass missed {Misses} ticks; it unloads when that pass ends", room.Id,
                                RoomCycle.MissesUntilCrash);
                            // Unloading waits for the room's lock, which the stuck pass holds; waiting here would stop every room.
                            room.ProcessTask.ContinueWith(_ => UnloadCrashedRoom(room), TaskScheduler.Default);
                        }
                    }
                }
            }

            // A busy fast pass must not discard the due walking tick for another 500 ms.
            // Retry once the shared task slot is free, before admitting any more fast Wired work.
            foreach (var pair in _pendingFullRooms) {
                var room = pair.Value;

                if (room.IsCrashed || room.MDisposed) {
                    _pendingFullRooms.TryRemove(pair);
                }
                else if (RoomCycle.TryStart(room, room.ProcessRoom, full: true)) {
                    room.IsLagging = 0;
                    _pendingFullRooms.TryRemove(pair);
                }
            }

            // The Wired clock ticks at room tick + 0, 50, ... 450 ms. A late poll keeps the tick it belongs to, so the next fast pass stays on that grid; the room tick's own slot is its full pass.
            if (now - _wiredLastExecution >= RoomCycle.WiredInterval) {
                _wiredLastExecution = RoomCycle.Boundary(now, monotonicMs, RoomCycle.WiredInterval);

                if (!fullPass && !_fastWiredRooms.IsEmpty) {
                    foreach (var room in _fastWiredRooms.Values) {
                        if (_pendingFullRooms.ContainsKey(room.Id)) {
                            continue;
                        }

                        RoomCycle.TryStart(room, room.ProcessWiredOnly);
                    }
                }
            }
        }
        catch (Exception e) {
            ExceptionLogger.LogException(e);
        }
    }

    private const string SelectModel = "SELECT id, door_x AS DoorX, door_y AS DoorY, door_z AS DoorZ, door_dir AS DoorDir, " +
        "heightmap, required_club_level AS RequiredClubLevel, required_permission AS RequiredPermission, wall_height AS WallHeight, half_scale AS HalfScale, camera_x AS CameraX, camera_y AS CameraY, camera_z AS CameraZ FROM room_models ";

    public int StartOrder => 20;
    public Task Start() => LoadModelsAsync();

    public void LoadModels() => LoadModelsAsync().GetAwaiter().GetResult();

    private async Task LoadModelsAsync()
    {
        using var connection = _database.Connection();
        var models = await connection.QueryAsync<ModelRow>(SelectModel + "WHERE custom = FALSE");
        _roomModels.Clear();

        foreach (var row in models) {
            _roomModels[row.Id] = CreateModel(row, false);
        }
    }

    public IReadOnlyList<RoomModel> GetCreatableModels(Plus.HabboHotel.Permissions.UserAccess access) =>
        _roomModels.Values.Where(model => !model.IsCustom && model.CanCreate(access)).OrderBy(model => model.Id, StringComparer.Ordinal).ToArray();

    public bool LoadModel(string id)
    {
        var model = ReadCustomModel(id);

        if (model == null) {
            return false;
        }

        _roomModels.TryAdd(model.Id, model);

        return true;
    }

    private RoomModel? ReadCustomModel(string id)
    {
        using var connection = _database.Connection();
        var row = connection.QuerySingleOrDefault<ModelRow>(SelectModel + "WHERE custom = TRUE AND id = @id LIMIT 1", new { id });

        return row == null ? null : CreateModel(row, true);
    }

    private static RoomModel CreateModel(ModelRow row, bool custom) => new(row.Id, row.DoorX, row.DoorY, row.DoorZ,
        row.DoorDir, row.Heightmap, row.RequiredClubLevel, row.WallHeight, custom, new(row.HalfScale, row.CameraX, row.CameraY, row.CameraZ))
    { RequiredPermission = row.RequiredPermission };

    private sealed class ModelRow
    {
        public string Id { get; set; } = string.Empty;
        public int DoorX { get; set; }
        public int DoorY { get; set; }
        public double DoorZ { get; set; }
        public int DoorDir { get; set; }
        public string Heightmap { get; set; } = string.Empty;
        public int RequiredClubLevel { get; set; }
        public string? RequiredPermission { get; set; }
        public int WallHeight { get; set; }
        public bool HalfScale { get; set; } = true;
        public int CameraX { get; set; }
        public int CameraY { get; set; }
        public float CameraZ { get; set; }
    }

    public void ReloadModel(string id)
    {
        var model = ReadCustomModel(id);

        if (model == null) {
            _roomModels.TryRemove(id, out _);

            return;
        }

        _roomModels[id] = model;
    }

    public bool TryGetModel(string id, [NotNullWhen(true)] out RoomModel? model)
    {
        if (_roomModels.TryGetValue(id, out model)) {
            return true;
        }

        // Try to load this model.
        if (LoadModel(id)) {
            if (TryGetModel(id, out var customModel)) {
                model = customModel;

                return true;
            }
        }

        model = null;

        return false;
    }

    public void UnloadRoom(uint roomId) => Unload(roomId, null);

    private void UnloadCrashedRoom(Room room)
    {
        try {
            // Only this instance: the room may have been unloaded and loaded again while its pass was stuck.
            Unload(room.Id, room);
        }
        catch (Exception e) {
            ExceptionLogger.LogException(e);
        }
    }

    private void Unload(uint roomId, Room? room)
    {
        lock (_roomLoadingSync) {
            if (room == null ? !_rooms.TryRemove(roomId, out room) : !_rooms.TryRemove(new KeyValuePair<uint, Room>(roomId, room))) {
                return;
            }

            _unloadingRooms.Add(roomId);
        }

        Exception? failure = null;

        try {
            room.GetWired().ObserveFastWork(null);
            _fastWiredRooms.TryRemove(roomId, out _);
            _pendingFullRooms.TryRemove(new KeyValuePair<uint, Room>(roomId, room));
            room.Dispose();
        }
        catch (Exception exception) {
            failure = exception;
            throw;
        }
        finally {
            try {
                _roomFactory.Dispose(roomId);
            }
            catch (Exception exception) when (failure != null) {
                _logger.LogError(exception, "Dependency scope cleanup failed for room {RoomId}", roomId);
            }
            finally {
                lock (_roomLoadingSync) {
                    _unloadingRooms.Remove(roomId);
                }
            }
        }
    }

    public bool TryLoadRoom(uint roomId, [NotNullWhen(true)] out Room? room)
    {
        if (!TryLoadRoomCore(roomId, out room, out var loaded)) {
            return false;
        }

        if (loaded) {
            room.Plugins?.RoomLoaded(room);
        }

        return true;
    }

    // A new room is told to plugins by the caller, after the global loading lock is released.
    private bool TryLoadRoomCore(uint roomId, [NotNullWhen(true)] out Room? room, out bool loaded)
    {
        loaded = false;

        Room? inst = null;

        if (_rooms.TryGetValue(roomId, out inst)) {
            if (!inst.Unloaded) {
                room = inst;

                return true;
            }

            room = null;

            return false;
        }

        lock (_roomLoadingSync) {
            if (_unloadingRooms.Contains(roomId)) {
                room = null;

                return false;
            }

            if (_rooms.TryGetValue(roomId, out inst)) {
                if (!inst.Unloaded) {
                    room = inst;

                    return true;
                }

                room = null;

                return false;
            }

            if (!_roomData.TryGetData(roomId, out var data)) {
                room = null;

                return false;
            }

            var myInstance = _roomFactory.Create(data);

            if (_rooms.TryAdd(roomId, myInstance)) {
                myInstance.GetWired().ObserveFastWork(required =>
                {
                    if (required && _rooms.TryGetValue(roomId, out var attached) && ReferenceEquals(attached, myInstance)) {
                        _fastWiredRooms[roomId] = myInstance;
                    }
                    else {
                        _fastWiredRooms.TryRemove(roomId, out _);
                    }
                });
                room = myInstance;
                loaded = true;

                return true;
            }

            myInstance.Dispose();
            _roomFactory.Dispose(roomId);
            room = null;

            return false;
        }
    }


    public List<Room> GetPopularRooms(int category, int amount = 50)
    {
        return _rooms.Values.Where(x => x.UsersNow > 0 && x.Access != RoomAccess.Invisible).OrderByDescending(x => x.UsersNow).Take(amount).ToList();
    }

    public List<Room> GetRecommendedRooms(int amount = 50, int currentRoomId = 0)
    {
        return _rooms.Values.Where(x => x.Id != currentRoomId && x.Access != RoomAccess.Invisible).OrderByDescending(x => x.UsersNow).OrderByDescending(x => x.Score).Take(amount).ToList();
    }

    public List<Room> GetPopularRatedRooms(int amount = 50)
    {
        return _rooms.Values.Where(x => x.Access != RoomAccess.Invisible).OrderByDescending(x => x.Score).OrderByDescending(x => x.UsersNow).Take(amount).ToList();
    }

    public List<Room> GetRoomsByCategory(int category, int amount = 50)
    {
        return _rooms.Values.Where(x => x.Category == category && x.Access != RoomAccess.Invisible && x.UsersNow > 0).OrderByDescending(x => x.UsersNow).Take(amount).ToList();
    }

    public List<Room> GetOnGoingRoomPromotions(int mode, int amount = 50)
    {
        if (mode == 17) {
            return _rooms.Values.Where(x => x.HasActivePromotion && x.Access != RoomAccess.Invisible).OrderByDescending(x => x.Promotion.StartedAt).Take(amount).ToList();
        }

        return _rooms.Values.Where(x => x.HasActivePromotion && x.Access != RoomAccess.Invisible).OrderByDescending(x => x.UsersNow).Take(amount).ToList();
    }

    public List<Room> GetPromotedRooms(int categoryId, int amount = 50)
    {
        return _rooms.Values.Where(x => x.HasActivePromotion && x.Promotion.CategoryId == categoryId && x.Access != RoomAccess.Invisible).OrderByDescending(x => x.Promotion.StartedAt)
            .Take(amount).ToList();
    }

    public List<Room> GetGroupRooms(int amount = 50)
    {
        return _rooms.Values.Where(x => x.Group != null && x.Access != RoomAccess.Invisible).OrderByDescending(x => x.Score).Take(amount).ToList();
    }

    public List<Room> GetRoomsByIds(List<uint> ids, int amount = 50)
    {
        return _rooms.Values.Where(x => ids.Contains(x.Id) && x.Access != RoomAccess.Invisible).OrderByDescending(x => x.UsersNow).Take(amount).ToList();
    }

    public Room? TryGetRandomLoadedRoom()
    {
        return _rooms.Values.Where(x => x.UsersNow > 0 && x.Access != RoomAccess.Invisible && x.UsersNow < x.UsersMax).OrderByDescending(x => x.UsersNow).FirstOrDefault();
    }


    public bool TryGetRoom(uint roomId, [NotNullWhen(true)] out Room? room) => _rooms.TryGetValue(roomId, out room);

    public RoomData? CreateRoom(GameClient session, string name, string description, int category, int maxVisitors, int tradeSettings, RoomModel model, string wallpaper = "0.0", string floor = "0.0",
        string landscape = "0.0", int wallthick = 0, int floorthick = 0)
    {
        if (name.Length < 3) {
            session.SendNotification(_languageManager.TryGetValue("room.creation.name.too_short"));

            return null;
        }

        var habbo = session.GetHabbo();

        return CreateRoom(new RoomOwner(habbo.Id, habbo.Username, habbo.AccountLevel, habbo.Access), name, description, category, maxVisitors, tradeSettings, model, wallpaper, floor,
            landscape, wallthick, floorthick);
    }

    public RoomData? CreateRoom(RoomOwner owner, string name, string description, int category, int maxVisitors, int tradeSettings, RoomModel model, string wallpaper = "0.0", string floor = "0.0",
        string landscape = "0.0", int wallthick = 0, int floorthick = 0)
    {
        if (name.Length < 3) {
            return null;
        }

        using var connection = _database.Connection();
        var roomId = connection.QuerySingle<uint>(
            "INSERT INTO `rooms` (`roomtype`,`caption`,`description`,`owner`,`model_name`,`category`,`users_max`,`trade_settings`,`wallpaper`,`floor`,`landscape`,`wallthick`,`floorthick`) " +
            "VALUES ('private',@name,@description,@ownerId,@modelId,@category,@maxVisitors,@tradeSettings,@wallpaper,@floor,@landscape,@wallthick,@floorthick); SELECT LAST_INSERT_ID()",
            new { name, description, ownerId = owner.Id, modelId = model.Id, category, maxVisitors, tradeSettings, wallpaper, floor, landscape, wallthick, floorthick });
        var data = new RoomData(roomId, name, model.Id, owner.Name, owner.Id, "", 0, "public", "open", 0, maxVisitors, category, description, string.Empty,
            floor, landscape, true, true, false, false, wallthick, floorthick, wallpaper, 1, 1, 1, 1, 1, 1, 1, 8, tradeSettings, true, true, true, true, true, true, true, 0, 0, true, model)
        {
            OwnerAccountLevel = owner.AccountLevel
        };

        return data;
    }

    public ICollection<Room> GetRooms() => _rooms.Values;

    public void Dispose()
    {
        var length = _rooms.Count;
        var i = 0;

        foreach (var room in _rooms.Values.ToList()) {
            if (room == null) {
                continue;
            }

            UnloadRoom(room.Id);
            ConsoleWindow.Clear();
            _logger.LogInformation("<<- SERVER SHUTDOWN ->> ROOM ITEM SAVE: " + string.Format("{0:0.##}", (double)i / length * 100) + "%");
            i++;
        }

        _logger.LogInformation("Done disposing rooms!");
    }
}
