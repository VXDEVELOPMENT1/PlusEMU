using Plus.Communication.Packets;
using System.Collections;
using System.Collections.Concurrent;
using Plus.Communication.Packets.Outgoing.Handshake;
using Plus.Communication.Packets.Outgoing.Inventory.Purse;
using Plus.Communication.Packets.Outgoing.Notifications;
using Plus.Communication.Packets.Outgoing.Navigator;
using Plus.Communication.Packets.Outgoing.Rooms.Engine;
using Plus.Communication.Packets.Outgoing.Rooms.Session;
using Plus.HabboHotel.Achievements;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Chat.Commands;
using Plus.HabboHotel.Subscriptions;
using Plus.HabboHotel.Users.Clothing;
using Plus.HabboHotel.Users.Effects;
using Plus.HabboHotel.Users.Ignores;
using Plus.HabboHotel.Users.Inventory;
using Plus.HabboHotel.Users.Messenger;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Users.Process;
using Plus.Utilities;

using Dapper;
using Plus.HabboHotel.Catalog.BuildersClub;

namespace Plus.HabboHotel.Users;

public class Habbo
{
    private IRoomVisitRecorder _roomVisits = null!;
    private IAchievementManager _roomAchievements = null!;
    private IGameClientManager? _clients;
    private IRoomManager? _rooms;
    private IBuildersClubService? _buildersClub;
    private IRoomEntryService? _roomEntry;
    private IRoomDataLoader? _roomData;
    internal uint WiredRoomNetworkDestination { get; set; }
    internal uint WiredRoomEntrySourceRoomId { get; set; }
    internal uint WiredRoomEntryDestinationRoomId { get; set; }

    /// <summary>Set by a Teleport to Room forward: the effect the user wore before the teleport glow, given back after arriving.</summary>
    internal int? ForwardArrivalRestoreEffect { get; set; }
    public HabboStats? HabboStats { get; set; }

    private readonly DateTimeOffset? _cachedAt;

    public GameClient? Client { get; set; }

    /// <summary>Hears of changes to the name, look, gender and motto. Set when the session is logged in.</summary>
    internal Plus.Plugins.IGamePlugins? Plugins { get => Volatile.Read(ref _plugins); set => Volatile.Write(ref _plugins, value); }

    private Plus.Plugins.IGamePlugins? _plugins;

    /// <summary>Tells plugins that the name, look, gender or motto changed. Call it after each change.</summary>
    internal void ProfileChanged() => Plugins?.PlayerProfileChanged(this);

    public ClothingComponent? Clothing { get; set; }

    private bool _disconnected;
    private bool _disposed;
    internal bool AccessClosed => WalletClosed || _disposed;
    internal event EventHandler? Disposed;
    public EffectsComponent? Effects { get; set; }

    private bool _habboSaved;

    public IgnoresComponent? IgnoresComponent { get; set; }
    public InventoryComponent? Inventory { get; set; }

    public HabboMessenger? Messenger { get; set; }

    public UserAccess Access { get; set; } = UserAccess.Empty;

    // Should be deleted / refactored to a standalone service; only InitProcess and OnDisconnect use it.
    private ProcessComponent? Process { get; set; }

    public ConcurrentDictionary<string, UserAchievement> Achievements = new();
    public ArrayList FavoriteRooms = new();
    public Dictionary<int, int> Quests = new();

    public List<uint> RatedRooms = new();

    // TODO @80O: Convert to uint
    public int Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public bool IsAmbassador => Access.Can(PermissionKeys.Ambassador);

    public string Motto { get; set; } = string.Empty;

    public string Look { get; set; } = string.Empty;

    public string Gender { get; set; } = string.Empty;

    internal DateTimeOffset? LastHabbiconTriggeredAt { get; set; }
    internal object WalletSync { get; } = new();
    internal object InventoryMutationSync { get; } = new();
    internal bool CurrencyPersistenceUncertain { get; set; }
    internal bool WalletClosed => _habboSaved || _disconnected || CurrencyPersistenceUncertain;

    /// <summary>True from the moment this session started to end.</summary>
    internal bool HasDisconnected => Volatile.Read(ref _disconnected);

    public int Credits { get; set; }

    // Every account starts at level 8, which gives its rooms the 3125 Wired execution cost cap.
    public const int DefaultAccountLevel = 8;

    public int AccountLevel { get; set; } = DefaultAccountLevel;

    // Activity point balances by type, from user_currencies.
    public UserCurrencies Currencies { get; } = new();

    public int Duckets { get => Currencies[ActivityPointType.Duckets]; set => Currencies[ActivityPointType.Duckets] = value; }

    public int Diamonds { get => Currencies[ActivityPointType.Diamonds]; set => Currencies[ActivityPointType.Diamonds] = value; }

    public int GotwPoints { get => Currencies[ActivityPointType.Gotw]; set => Currencies[ActivityPointType.Gotw] = value; }

    public uint HomeRoom { get; set; }

    public DateTimeOffset? LastOnlineAt { get; set; }
    public DateTimeOffset? AccountCreatedAt { get; set; }

    public List<int> ClientVolume { get; set; } = new() { 0, 0, 0 };

    public DateTimeOffset? LastNameChangedAt { get; set; }

    public string? MachineId { get; set; }

    public bool ChatPreference { get; set; }

    public bool FocusPreference { get; set; }

    public WiredAccountPreferences WiredPreferences { get; set; } = WiredAccountPreferences.Default;

    public ChatDisplayPreferences ChatDisplay { get; set; } = ChatDisplayPreferences.Default;
    public KeyboardLayout KeyboardLayout { get; set; }

    public bool AllowTradingRequests { get; set; } = true;

    public bool AllowUserFollowing { get; set; }

    public bool AllowMessengerInvites { get; set; }

    public bool AllowPetSpeech { get; set; }

    public bool AllowBotSpeech { get; set; }

    public bool AllowConsoleMessages { get; set; } = true;

    public bool AllowGifts { get; set; }

    public bool AllowMimic { get; set; }

    public bool ReceiveWhispers { get; set; }

    public bool IgnorePublicWhispers { get; set; }

    public const int FriendBarUiFlag = 1;

    /// <summary>The client's UI flag bits, stored as sent: 1 friend bar open, 2 room tools open, 4 skip custom window warnings.</summary>
    public int UiFlags { get; set; }

    public int TimeAfk { get; set; }

    public bool DisableForcedEffects { get; set; }

    public bool ChangingName { get; set; }

    public DateTimeOffset? FloodUntil { get; set; }

    public int BannedPhraseCount { get; set; }

    /// <summary>The room whose doorbell the user rang and still waits at.</summary>
    public uint DoorbellRoomId { get; set; }

    /// <summary>The room a user with rights let the user into at the doorbell, for the next entry only.</summary>
    public uint AdmittedRoomId { get; set; }

    public int QuestLastCompleted { get; set; }

    public int MessengerSpamCount { get; set; }

    public double MessengerSpamTime { get; set; }

    public double TimeMuted { get; set; }

    public DateTimeOffset? TradingLockExpiresAt { get; set; }

    public DateTimeOffset SessionStartedAt { get; internal set; }
    // UserDataFactory sets this for a logged-in user; an offline snapshot has nothing to save through.
    private IUserPersistenceService? _persistence;
    internal IUserPersistenceService Persistence
    {
        get => _persistence ?? throw new InvalidOperationException("The user has no persistence service.");
        set => _persistence = value;
    }

    public uint TentId { get; set; }

    public uint HopperId { get; set; }

    public bool IsHopping { get; set; }

    public uint HoppingRoomId { get; set; }

    public uint TeleporterId { get; set; }

    public bool IsTeleporting { get; set; }

    public uint TeleportingRoomId { get; set; }

    public uint PendingFollowRoomId { get; set; }

    public bool HasSpoken { get; set; }

    public DateTimeOffset? AdvertisingReportAvailableAt { get; set; }

    public bool AdvertisingReported { get; set; }

    public bool AdvertisingReportedBlocked { get; set; }

    public bool WiredInteraction { get; set; }

    public int CustomBubbleId { get; set; }

    public int FastfoodScore { get; set; }

    public int PetId { get; set; }

    public int CreditsUpdateTick { get; set; }

    public ICommandBase? ChatCommand { get; set; }

    internal object GiftPurchaseSync { get; } = new();
    public DateTimeOffset? LastGiftPurchasedAt { get; set; }

    public DateTimeOffset? LastMottoUpdatedAt { get; set; }

    public DateTimeOffset? LastClothingUpdatedAt { get; set; }

    public int GiftPurchasingWarnings { get; set; }

    public int MottoUpdateWarnings { get; set; }

    public int ClothingUpdateWarnings { get; set; }

    public bool SessionGiftBlocked { get; set; }

    public bool SessionMottoBlocked { get; set; }

    public bool SessionClothingBlocked { get; set; }

    /// <summary>The client appends each collectibles list it gets, so after the first list only new collectibles are sent.</summary>
    public bool NftWardrobeListed { get; set; }

    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(CurrentRoom))]
    public bool InRoom => CurrentRoom != null;

    public ConcurrentDictionary<int, byte> PurchasedChatStyles { get; } = new();

    public Room? CurrentRoom { get; set; }

    internal void Save()
    {
        lock (WalletSync) {
            if (_habboSaved) {
                return;
            }

            Persistence.Save(this);
            _habboSaved = true;
        }
    }

    public bool CacheExpiredAt(DateTimeOffset now) =>
        _cachedAt is not { } cachedAt || now - cachedAt >= TimeSpan.FromMinutes(30);

    public bool InitProcess(IUserProcessFactory factory)
    {
        Process = factory.Create();

        return Process.Init(this);
    }

    [Obsolete("Each loading task should be moved to their own IUserDataLoadingTask")]
    public void Init(GameClient client)
    {
        // Move each of these loading tasks to their own IUserDataLoadingTask implementation.
        //foreach (var id in data.FavouritedRooms) FavoriteRooms.Add(id);
        Client = client;
        _disconnected = false;
    }


    public event EventHandler? Disconnected;
    public void OnDisconnect()
    {
        lock (WalletSync) {
            OnDisconnectCore();
        }
    }

    private void OnDisconnectCore()
    {
        if (_disconnected) {
            return;
        }

        _disconnected = true;
        Disconnected?.Invoke(this, EventArgs.Empty);

        try {
            if (Process != null) {
                Process.Dispose();
            }
        }
        catch { }

        // Unregister only after the wallet is saved: until then staff grants see the session and wait on WalletSync,
        // afterwards they write the saved row directly.
        try {
            if (!_habboSaved) {
                Save();
            }
        }
        finally {
            try {
                HotelClients.UnregisterClient(Client, Id, Username);
                Dispose();
            }
            finally {
                Client = null;
            }
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Disposed?.Invoke(this, EventArgs.Empty);

        if (InRoom && CurrentRoom != null) {
            CurrentRoom.GetRoomUserManager().RemoveUserFromRoom(Client, false);
        }

        if (Effects != null) {
            Effects.Dispose();
        }

        if (Clothing != null) {
            Clothing.Dispose();
        }
    }

    public void CheckCreditsTimer(Plus.Core.Settings.ISettingsManager settings, IUserProcessStore store)
    {
        lock (WalletSync) {
            if (!WalletClosed) {
                CheckCreditsTimerCore(settings, store);
            }
        }
    }

    private void CheckCreditsTimerCore(Plus.Core.Settings.ISettingsManager settings, IUserProcessStore store)
    {
        try {
            CreditsUpdateTick--;

            if (CreditsUpdateTick <= 0) {
                var creditUpdate = Convert.ToInt32(settings.TryGetValue("user.currency_scheduler.credit_reward"));
                var ducketUpdate = Convert.ToInt32(settings.TryGetValue("user.currency_scheduler.ducket_reward"));
                creditUpdate = checked(creditUpdate + Access.Limit("limit.currency_credits", 0));
                ducketUpdate = checked(ducketUpdate + Access.Limit("limit.currency_duckets", 0));
                var interval = Convert.ToInt32(settings.TryGetValue("user.currency_scheduler.tick"));

                if (creditUpdate < 0 || ducketUpdate < 0) {
                    CreditsUpdateTick = interval;

                    return;
                }

                if (creditUpdate == 0 && ducketUpdate == 0) {
                    CreditsUpdateTick = interval;

                    return;
                }

                var credits = checked(Credits + creditUpdate);
                var duckets = checked(Duckets + ducketUpdate);

                if (!store.SaveCurrency(Id, credits, duckets)) {
                    return;
                }

                Credits = credits;
                Duckets = duckets;
                CreditsUpdateTick = interval;
                Client?.Send(new CreditBalanceComposer(Credits));
                Client?.Send(new HabboActivityPointNotificationComposer(Duckets, ducketUpdate));
            }
        }
        catch (Exception exception) {
            Plus.Core.ExceptionLogger.LogException(exception);
        }
    }


    public int GetQuestProgress(int p)
    {
        Quests.TryGetValue(p, out var progress);

        return progress;
    }

    public UserAchievement? GetAchievementData(string p)
    {
        Achievements.TryGetValue(p, out var achievement);

        return achievement;
    }

    public void SaveChatBubble(string customBubbleId) => SaveKey("bubble_id", customBubbleId);

    public void SaveKey(string key, string value)
    {
        Persistence.SetProfileValue(Id, key, value);
    }

    /// <summary>Sends the player to a room, as a staff summon does. A player in a room goes at once, and the client of any other player is told to go.</summary>
    public void GoToRoom(uint roomId)
    {
        if (!InRoom) {
            Client?.Send(new RoomForwardComposer(roomId));
        }
        else {
            PrepareRoom(roomId, "");
        }
    }

    public void PrepareRoom(uint id, string password, bool openConnection = true)
    {
        // A teleporter or hopper skips the door checks only for the room it leads to, and only for this entry.
        var arrival = TeleportingRoomId != 0 ? TeleportingRoomId : HoppingRoomId;
        TeleportingRoomId = 0;
        HoppingRoomId = 0;

        if (arrival != id) {
            EndTravel();
        }

        if (!OpenRoom(id, password, openConnection, arrival)) {
            EndTravel();
        }
    }

    private bool OpenRoom(uint id, string password, bool openConnection, uint arrival)
    {
        var networkDestination = WiredRoomNetworkDestination;
        var sourceRoomId = (IsTeleporting || IsHopping || networkDestination == id) ? CurrentRoom?.Id ?? 0 : 0;
        WiredRoomNetworkDestination = 0;
        WiredRoomEntrySourceRoomId = 0;
        WiredRoomEntryDestinationRoomId = 0;
        var admitted = AdmittedRoomId == id;
        AdmittedRoomId = 0;
        DoorbellRoomId = 0;

        if (Client == null || Client.GetHabbo() == null) {
            return false;
        }

        if (Client.GetHabbo().InRoom) {
            var oldRoom = Client.GetHabbo().CurrentRoom;
            var users = oldRoom?.GetRoomUserManager();

            if (users != null) {
                users.RemoveUserFromRoom(Client, false);
            }
            else {
                Client.EndCameraContext();
                Client.GetHabbo().CurrentRoom = null;
            }
        }

        if (arrival != 0 && arrival != id) {
            Client.Send(new CloseConnectionComposer());

            return false;
        }

        if (RefusedBeforeLoad(Client, id, password, openConnection, arrival, admitted)) {
            return false;
        }

        if (!HotelRooms.TryLoadRoom(id, out var room)) {
            Client.Send(new CloseConnectionComposer());

            return false;
        }

        if (room.IsCrashed) {
            Client.SendNotification("This room has crashed! :(");
            Client.Send(new CloseConnectionComposer());

            return false;
        }

        if (room.GetRoomUserManager().UserCount >= room.UsersMax && !Access.Can(PermissionKeys.RoomEnterFull) && Client.GetHabbo().Id != room.OwnerId) {
            Client.Send(new CantConnectComposer(RoomConnectionError.Full));
            Client.Send(new CloseConnectionComposer());

            return false;
        }

        if (!Access.Can(PermissionKeys.RoomBanOverride) && room.GetBans().IsBanned(Id)) {
            Client.Send(new CantConnectComposer(RoomConnectionError.Banned));
            Client.Send(new CloseConnectionComposer());

            return false;
        }

        // A WIRED room forward opens the room without OpenConnection.
        if (openConnection) {
            Client.Send(new OpenConnectionComposer(room.Id));
        }

        if (!room.CheckRights(Client, true) && arrival != id && !admitted) {
            // A room hidden by Builders Club furni overrides its door mode (notification.builders_club.room_locked); staff still enter.
            if (!Access.Can(PermissionKeys.RoomEnterLocked) && _buildersClub?.HidesRoom(room) == true) {
                Client.Send(new FlatAccessDeniedComposer(room.Id, ""));
                Client.Send(new CloseConnectionComposer());

                return false;
            }

            if (room.Access == RoomAccess.Doorbell && !Access.Can(PermissionKeys.RoomEnterLocked)) {
                if (room.UserCount > 0) {
                    DoorbellRoomId = room.Id;
                    Client.Send(new DoorbellComposer(""));
                    room.SendPacket(new DoorbellComposer(Client.GetHabbo().Username), true);

                    return false;
                }

                Client.Send(new FlatAccessDeniedComposer(room.Id, ""));
                Client.Send(new CloseConnectionComposer());

                return false;
            }

            if (room.Access == RoomAccess.Password && !Access.Can(PermissionKeys.RoomEnterLocked)) {
                if (WrongPassword(password, room.Password)) {
                    Client.Send(new GenericErrorComposer(GenericError.WrongRoomPassword));
                    Client.Send(new CloseConnectionComposer());

                    return false;
                }
            }
        }

        // Asked after every check of the room, so a stopped entry ends like an entry that the room refuses.
        if (room.Plugins?.RoomEntering(this, room) == false) {
            Client.Send(new CloseConnectionComposer());

            return false;
        }

        WiredRoomNetworkDestination = networkDestination == id ? id : 0;
        WiredRoomEntrySourceRoomId = sourceRoomId;
        WiredRoomEntryDestinationRoomId = id;

        if (!EnterRoom(room)) {
            WiredRoomNetworkDestination = 0;
            WiredRoomEntrySourceRoomId = 0;
            WiredRoomEntryDestinationRoomId = 0;
            Client.Send(new CloseConnectionComposer());

            return false;
        }

        return true;
    }

    // A room that is not loaded has nobody inside, so its row answers the full, doorbell and password checks without loading it.
    private bool RefusedBeforeLoad(GameClient client, uint id, string password, bool openConnection, uint arrival, bool admitted)
    {
        if (_roomData == null || HotelRooms.TryGetRoom(id, out _) || !_roomData.TryGetData(id, out var data)) {
            return false;
        }

        if (data.UsersMax <= 0 && !Access.Can(PermissionKeys.RoomEnterFull) && Id != data.OwnerId) {
            client.Send(new CantConnectComposer(RoomConnectionError.Full));
            client.Send(new CloseConnectionComposer());

            return true;
        }

        var owner = (Id == data.OwnerId && data.Type == "private") || Access.Can(PermissionKeys.RoomOwnerAny);

        if (owner || admitted || arrival == id || Access.Can(PermissionKeys.RoomEnterLocked)) {
            return false;
        }

        var doorbell = data.Access == RoomAccess.Doorbell;

        if (!doorbell && (data.Access != RoomAccess.Password || !WrongPassword(password, data.Password))) {
            return false;
        }

        if (openConnection) {
            client.Send(new OpenConnectionComposer(id));
        }

        client.Send(doorbell ? new FlatAccessDeniedComposer(id, "") : new GenericErrorComposer(GenericError.WrongRoomPassword));
        client.Send(new CloseConnectionComposer());

        return true;
    }

    private static bool WrongPassword(string given, string password) => given.ToLower() != password.ToLower() || string.IsNullOrWhiteSpace(given);

    private void EndTravel()
    {
        IsTeleporting = false;
        TeleporterId = 0;
        IsHopping = false;
        HopperId = 0;
    }

    public bool EnterRoom(Room? room)
    {
        if (room == null || Client == null || !room.TryBeginEntry()) {
            return false;
        }

        try {
            EnterOpenRoom(Client, room);
        }
        finally {
            room.EndEntry();
        }

        return true;
    }

    private void EnterOpenRoom(GameClient client, Room room)
    {
        // A repeated entry packet from a user who is already in the room changes nothing.
        if (room.GetRoomUserManager().GetRoomUserByHabbo(Id) is { } admitted && ReferenceEquals(admitted.GetClient(), client)) {
            return;
        }

        client.GetHabbo().CurrentRoom = room;
        // The NFT chat styles come before RoomReady, the entry tile right after it.
        client.Send(new Plus.Communication.Packets.Outgoing.Rooms.Session.UserNftChatStylesComposer());
        client.Send(new RoomReadyComposer(room.RoomId, room.ModelName));

        if (room.GetGameMap()?.Model is { } model) {
            client.Send(new Plus.Communication.Packets.Outgoing.Rooms.FloorPlan.RoomEntryTileComposer(model.DoorX, model.DoorY, model.DoorOrientation));
        }

        if (room.Wallpaper != "0.0") {
            client.Send(new RoomPropertyComposer("wallpaper", room.Wallpaper));
        }

        if (room.Floor != "0.0") {
            client.Send(new RoomPropertyComposer("floor", room.Floor));
        }

        client.Send(new RoomPropertyComposer("landscape", room.Landscape));
        _roomVisits.RecordEntry(client.GetHabbo().Id, room.RoomId);

        if (room.OwnerId != Id) {
            if (HabboStats is { } stats) {
                stats.RoomVisits += 1;
            }

            _roomAchievements.ProgressAchievement(client, "ACH_RoomEntry", 1);
        }

        // The server sends the room data right after opening it; the client asks for nothing.
        _roomEntry?.Enter(client);
    }

    // UserDataFactory wires every loaded user; a hand-built user has no hotel to unregister from or enter rooms in.
    private IGameClientManager HotelClients => _clients ?? throw new InvalidOperationException("The user is not connected to the hotel services.");
    private IRoomManager HotelRooms => _rooms ?? throw new InvalidOperationException("The user is not connected to the hotel services.");

    internal void SetHotelServices(IGameClientManager clients, IRoomManager rooms, IBuildersClubService? buildersClub = null, IRoomEntryService? roomEntry = null, IRoomDataLoader? roomData = null)
    {
        _clients = clients;
        _rooms = rooms;
        _buildersClub = buildersClub;
        _roomEntry = roomEntry;
        _roomData = roomData;
    }

    internal void SetRoomVisitRecorder(IRoomVisitRecorder roomVisits, IAchievementManager achievements)
    {
        _roomVisits = roomVisits;
        _roomAchievements = achievements;
    }
}
