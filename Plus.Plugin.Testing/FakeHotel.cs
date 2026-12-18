using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Plus.Plugin.Testing;

/// <summary>
/// A small fake emulator for unit tests. It loads a plugin's classes the way the emulator does, without a server and without a plugin process.
/// A test makes things happen in the hotel and then checks what the plugin did.
/// Plugin code runs on one queue, as in the emulator. Each step of a test returns after the queue is empty.
/// </summary>
public sealed partial class FakeHotel : IAsyncDisposable
{
    private const string HostSdk = "1.5";
    private const int LongestRconAnswer = 32_000;
    private const string HookCallError = "A hook cannot make calls, because the game waits for its answer. Use IPluginQueue.Post for work that makes calls.";
    private const int LargestFromClient = 8 * 1024;
    private const int LargestToClient = 64 * 1024;

    // The reason of a stopped action is cut like a chat line that is too long.
    private const int LongestReason = 512;

    private static readonly TimeSpan ShortestJobInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan PlayerDataSaves = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan OnceKeysKept = TimeSpan.FromDays(90);
    private static readonly TimeSpan LongAgo = TimeSpan.FromDays(1);

    private static readonly HashSet<Type> Events =
    [
        typeof(PlayerLoggedIn), typeof(PlayerLoggedOut), typeof(PlayerEnteredRoom), typeof(PlayerLeftRoom), typeof(PlayerChatted), typeof(PlayerStepped),
        typeof(FurniPlaced), typeof(FurniMoved), typeof(FurniRotated), typeof(FurniPickedUp), typeof(FurniUsed), typeof(PurchaseCompleted), typeof(TradeCompleted),
        typeof(AchievementUnlocked), typeof(GameScoreChanged), typeof(RoomLoaded), typeof(ClientPartReady), typeof(BallScored),
    ];

    private static readonly HashSet<Type> Hooks =
        [typeof(PlayerChatting), typeof(PlayerWalkRequested), typeof(FurniUsing), typeof(FurniPlacing), typeof(FurniMoving), typeof(Purchasing), typeof(RoomEntering)];

    private static readonly HashSet<Type> EventsWithSteps =
        [typeof(PlayerLoggedIn), typeof(PlayerLoggedOut), typeof(PlayerEnteredRoom), typeof(PlayerLeftRoom), typeof(PlayerChatted), typeof(ClientPartReady)];

    private readonly FakeHotelOptions _options;
    private readonly ServiceCollection _services = new();
    private readonly Queue<(string What, Func<ValueTask> Work, Action<Exception>? Failed)> _queue = new();
    private readonly List<Failure> _failures = [];
    private readonly List<LogLine> _log = [];
    private readonly List<FakePlayer> _players = [];
    private readonly List<TableModel> _tables = [];
    private readonly Dictionary<(Type Table, PlayerId Player), HeldRow> _data = [];
    private readonly Dictionary<Type, List<HandlerBinding>> _handlers = [];
    private readonly Dictionary<string, CommandBinding> _commands = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Type> _rconCommands = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MessageBinding> _messages = new(StringComparer.Ordinal);
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
    private readonly List<Timer> _timers = [];
    private readonly List<IChangeListener> _listeners = [];
    private readonly Dictionary<string, (TimeSpan At, bool Forever)> _onceKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<PlayerId, TimeSpan> _lastWalk = [];
    private readonly CancellationTokenSource _stopping = new();
    private readonly PluginBase _plugin;
    private IServiceProvider? _provider;
    private bool _stopped;
    private bool _draining;
    private bool _answering;
    private Exception? _callInHook;
    private int _failuresSeen;
    private int _lastFurniId;

    private FakeHotel(FakeHotelOptions options, PluginInfo plugin, PluginBase instance)
    {
        _options = options;
        Plugin = plugin;
        _plugin = instance;
        Settings = new(plugin.Id, message => AddLog(PluginLogLevel.Warning, message));
        Texts = new(plugin.Id, message => AddLog(PluginLogLevel.Warning, message));
        Storage = new MemoryStorage(this);
        Rooms = new(this);
    }

    /// <summary>Loads the plugin and starts it. Its commands, handlers, hooks, settings and tables are ready when this returns.</summary>
    public static async Task<FakeHotel> StartAsync<TPlugin>(Action<FakeHotelOptions>? configure = null) where TPlugin : PluginBase, new()
    {
        var options = new FakeHotelOptions();
        configure?.Invoke(options);
        var assembly = typeof(TPlugin).Assembly;
        var (id, version) = options.PluginId is { } given ? (CheckId(given), "1.0.0") : ReadManifest(assembly);
        var types = options.Classes is { } classes ? new[] { typeof(TPlugin) }.Concat(classes).Distinct().ToArray() : TypesOf(assembly);
        var entries = types.Where(type => type is { IsAbstract: false } && typeof(PluginBase).IsAssignableFrom(type)).ToList();

        if (options.Classes == null && entries.Count != 1) {
            throw new InvalidOperationException($"The plugin has {entries.Count} classes that derive from PluginBase. It must have one.");
        }

        var data = Directory.CreateTempSubdirectory($"plus-plugin-{id}-").FullName;
        var hotel = new FakeHotel(options, new(id, id, version, data), new TPlugin());
        hotel.Load(types.Where(type => type.IsClass && (!type.IsAbstract || type.IsSealed)).ToArray());
        await hotel.StartPluginAsync();

        return hotel;
    }

    public PluginInfo Plugin { get; }

    /// <summary>The object of the plugin's class that derives from <see cref="PluginBase"/>.</summary>
    public PluginBase Instance => _plugin;

    /// <summary>The plugin's own container. A test can take a service of the plugin from it.</summary>
    public IServiceProvider Services => _provider ?? throw new InvalidOperationException("The plugin's services are not built yet.");

    /// <summary>The plugin's tables, to set up rows before a step or to read them after it.</summary>
    public IStorage Storage { get; }

    public IReadOnlyList<LogLine> Log => _log;

    public IReadOnlyList<Failure> Failures => _failures;

    /// <summary>The fake time since the start. Only <see cref="AdvanceAsync"/> moves it.</summary>
    public TimeSpan Now { get; private set; }

    internal ValueStore Settings { get; }
    internal ValueStore Texts { get; }
    internal Dictionary<TableModel, SortedDictionary<object[], object[]>> Rows { get; } = [];
    internal IReadOnlyList<FakePlayer> Known => _players;
    internal Dictionary<PlayerId, string> Ready { get; } = [];
    internal CancellationToken Stopping => _stopping.Token;

    /// <summary>Makes a player who exists in the hotel and is offline.</summary>
    public FakePlayer AddPlayer(string name, int? id = null)
    {
        if (_players.Any(player => string.Equals(player.Name, name, StringComparison.OrdinalIgnoreCase))) {
            throw new ArgumentException($"The hotel has a player named {name} already.", nameof(name));
        }

        var playerId = id ?? Enumerable.Range(1, int.MaxValue - 1).First(candidate => _players.All(player => player.Id.Value != candidate));

        if (_players.Any(player => player.Id.Value == playerId)) {
            throw new ArgumentException($"The hotel has a player with the id {playerId} already.", nameof(id));
        }

        var made = new FakePlayer(this, new(playerId), name);
        _players.Add(made);

        return made;
    }

    /// <summary>Logs a player in by name. The hotel makes the player when there is none with that name.</summary>
    public async Task<FakePlayer> LoginAsync(string name)
    {
        var player = _players.FirstOrDefault(known => string.Equals(known.Name, name, StringComparison.OrdinalIgnoreCase)) ?? AddPlayer(name);
        await LoginAsync(player);

        return player;
    }

    /// <summary>Logs a player in. The player's data rows are loaded before the plugin hears of the login.</summary>
    public async Task LoginAsync(FakePlayer player)
    {
        RequireRunning();

        if (player.IsOnline) {
            throw new InvalidOperationException($"{player} is online already.");
        }

        player.IsOnline = true;

        foreach (var table in _tables.Where(table => table.PlayerData)) {
            var row = RowsOf(table).TryGetValue(table.KeyCells([player.Id]), out var stored) ? table.Row(stored) : table.NewRow(player.Id);
            _data[(table.Class, player.Id)] = new(row, table.Cells(row));
        }

        Publish(new PlayerLoggedIn(player));
        await StepAsync();
    }

    /// <summary>Logs a player out. A player in a room leaves it first. The player's data rows are saved after the logout event.</summary>
    public async Task LogoutAsync(FakePlayer player)
    {
        RequireRunning();
        RequireOnline(player);

        if (player.RoomId is { } room) {
            player.RoomId = null;
            Publish(new PlayerLeftRoom(player, room));
        }

        player.IsOnline = false;
        Ready.Remove(player.Id);
        Publish(new PlayerLoggedOut(player));
        Post("save player data", () =>
        {
            Save(player.Id);

            foreach (var table in _tables) {
                _data.Remove((table.Class, player.Id));
            }

            return ValueTask.CompletedTask;
        });
        await StepAsync();
    }

    /// <summary>
    /// The player enters a room. A player in another room leaves it first. Then the room entry hooks are asked.
    /// A stopped player is in no room and gets the reason as an alert.
    /// </summary>
    public async Task<HookResult> EnterRoomAsync(FakePlayer player, RoomInfo room)
    {
        RequireRunning();
        RequireOnline(player);

        if (player.RoomId is { } old) {
            player.RoomId = null;
            Publish(new PlayerLeftRoom(player, old));
        }

        if (Decide(() => new RoomEntering(player, room)) is { } stopped) {
            return await StoppedAsync(player, stopped, alert: true);
        }

        player.RoomId = room.Id;
        player.Tile = default;
        Publish(new PlayerEnteredRoom(player, room));
        await StepAsync();

        return new(true, "");
    }

    /// <summary>The player uses a furni in their room. The furni use hooks are asked first. The player gets a reason as a whisper.</summary>
    public async Task<HookResult> UseFurniAsync(FakePlayer player, FurniInfo furni)
    {
        RequireRunning();
        var room = RequireRoom(player);

        if (Decide(() => new FurniUsing(player, room, furni)) is { } stopped) {
            return await StoppedAsync(player, stopped, alert: false);
        }

        Publish(new FurniUsed(player, room, furni));
        await StepAsync();

        return new(true, "");
    }

    /// <summary>
    /// The player places a furni from the inventory in their room. The furni placing hooks are asked first. The player gets a reason as a whisper.
    /// The furni that the plugin hears of gets a new id.
    /// </summary>
    public async Task<HookResult> PlaceFurniAsync(FakePlayer player, FurniDefinition furni, Tile tile, int rotation = 0)
    {
        RequireRunning();
        var room = RequireRoom(player);

        if (Decide(() => new FurniPlacing(player, room, furni, tile, rotation)) is { } stopped) {
            return await StoppedAsync(player, stopped, alert: false);
        }

        var (width, length) = Turned(rotation) ? (furni.Length, furni.Width) : (furni.Width, furni.Length);
        Publish(new FurniPlaced(player, room,
            new(new(++_lastFurniId), furni.Id, furni.ItemName, furni.InteractionName, tile, width, length, furni.Height, rotation, "", player.Id)));
        await StepAsync();

        return new(true, "");
    }

    /// <summary>The player moves or turns a furni in their room. The furni moving hooks are asked first. The player gets a reason as a whisper.</summary>
    public async Task<HookResult> MoveFurniAsync(FakePlayer player, FurniInfo furni, Tile target, int rotation)
    {
        RequireRunning();
        var room = RequireRoom(player);

        if (Decide(() => new FurniMoving(player, room, furni, target, rotation)) is { } stopped) {
            return await StoppedAsync(player, stopped, alert: false);
        }

        var moved = Turned(furni.Rotation) == Turned(rotation)
            ? furni with { Tile = target, Rotation = rotation }
            : furni with { Tile = target, Rotation = rotation, Width = furni.Length, Length = furni.Width };

        if (target != furni.Tile) {
            Publish(new FurniMoved(player, room, moved, furni.Tile));
        }

        if (rotation != furni.Rotation) {
            Publish(new FurniRotated(player, room, moved, furni.Rotation));
        }

        await StepAsync();

        return new(true, "");
    }

    /// <summary>The player buys an offer of the catalogue. The purchase hooks are asked first. The player gets a reason as an alert.</summary>
    /// <param name="amount">How many times the offer is bought.</param>
    public async Task<HookResult> PurchaseAsync(FakePlayer player, int pageId, int offerId, string offerName, int amount = 1, int credits = 0)
    {
        RequireRunning();
        RequireOnline(player);

        if (Decide(() => new Purchasing(player, pageId, offerId, offerName, amount)) is { } stopped) {
            return await StoppedAsync(player, stopped, alert: true);
        }

        Publish(new PurchaseCompleted(player, pageId, offerId, offerName, amount, credits, 0, Currency.Duckets));
        await StepAsync();

        return new(true, "");
    }

    public async Task LeaveRoomAsync(FakePlayer player)
    {
        RequireRunning();
        var room = RequireRoom(player);
        player.RoomId = null;
        Publish(new PlayerLeftRoom(player, room));
        await StepAsync();
    }

    /// <summary>
    /// The player says a line in their room. A line that starts with <c>:</c> and names a command of the plugin runs the command,
    /// when the player may use it. Any other line goes to the chat hooks, and then to the chat event when no hook stopped it.
    /// </summary>
    public async Task<ChatResult> SayAsync(FakePlayer player, string text, ChatKind kind = ChatKind.Talk)
    {
        RequireRunning();
        var room = RequireRoom(player);

        if (Command(text) is var (command, arguments) && MayUse(player, command.Attribute.Permission)) {
            Post($"command {command.Name}", () => command.ExecuteAsync(Services, new FakeCommandContext(this, player, arguments)),
                _ => player.Whispers.Add("Something went wrong with this command."));
            await StepAsync();

            return new(ChatOutcome.Command, text, "");
        }

        foreach (var hook in HooksOf(typeof(PlayerChatting))) {
            var question = new PlayerChatting(player, room, text, kind);
            var answered = Ask(hook, question);

            if (answered ? question.IsCancelled : hook.CancelOnError) {
                return await StoppedAsync(player, new(ChatOutcome.Stopped, text, answered ? question.Reason : ""));
            }

            text = answered ? question.Text : text;
        }

        if (text.Length == 0) {
            return await StoppedAsync(player, new(ChatOutcome.Stopped, text, ""));
        }

        Publish(new PlayerChatted(player, room, text, kind));
        await StepAsync();

        return new(ChatOutcome.Shown, text, "");
    }

    /// <summary>The player clicks a tile in their room. The walk hooks are asked first.</summary>
    public async Task<HookResult> WalkAsync(FakePlayer player, Tile target)
    {
        RequireRunning();
        var room = RequireRoom(player);
        var since = _lastWalk.TryGetValue(player.Id, out var last) && Now - last < LongAgo ? Now - last : LongAgo;

        if (Decide(() => new PlayerWalkRequested(player, room, player.Tile, target, since)) is { } stopped) {
            return await StoppedAsync(player, stopped, alert: false);
        }

        _lastWalk[player.Id] = Now;
        player.Tile = target;
        await StepAsync();

        return new(true, "");
    }

    /// <summary>Sends any other event to the plugin, such as <see cref="FurniPlaced"/> or <see cref="AchievementUnlocked"/>.</summary>
    public async Task PublishAsync(IPluginEvent e)
    {
        RequireRunning();

        if (!Events.Contains(e.GetType())) {
            throw new ArgumentException($"This emulator version does not send {e.GetType().Name}.", nameof(e));
        }

        if (EventsWithSteps.Contains(e.GetType())) {
            throw new ArgumentException($"Use the step of the fake hotel for {e.GetType().Name}, such as LoginAsync or SayAsync, so the players stay right.", nameof(e));
        }

        Publish(e);
        await StepAsync();
    }

    /// <summary>The client part of the plugin is ready for this player. The plugin gets <see cref="ClientPartReady"/>.</summary>
    public async Task ClientReadyAsync(FakePlayer player, string version = "1.0.0")
    {
        RequireRunning();
        RequireOnline(player);
        Ready[player.Id] = version;
        Publish(new ClientPartReady(player, version));
        await StepAsync();
    }

    /// <summary>The client part of a player sends a message. Returns false when the plugin dropped it, as for a message that has no handler.</summary>
    public async Task<bool> SendFromClientAsync(FakePlayer player, object message) => (await FromClientAsync(player, message)).Handled;

    /// <summary>
    /// The client part of a player sends a request. Returns the answer, after the trip through JSON.
    /// Throws when the plugin has no handler for the request, or when the handler failed.
    /// </summary>
    public async Task<TAnswer> RequestFromClientAsync<TAnswer>(FakePlayer player, IRequest<TAnswer> request) where TAnswer : class
    {
        var type = request.GetType();
        var name = Names.MessageName(type) ?? $"{type.Name} (no [Message] name)";

        if (!_messages.ContainsKey(name)) {
            throw new InvalidOperationException($"The plugin has no handler for '{name}'. Add a class that implements IRequestHandler<{type.Name}, {typeof(TAnswer).Name}>.");
        }

        var (handled, answer) = await FromClientAsync(player, request);

        return answer as TAnswer ?? throw new InvalidOperationException(handled
            ? $"The request '{name}' got no answer: its handler failed. See hotel.Failures."
            : $"The request '{name}' was dropped: its JSON is larger than {LargestFromClient / 1024} KB or does not fit the record.");
    }

    /// <summary>A website runs an RCON command of the plugin.</summary>
    public async Task<RconResult> RconAsync(string command, params string[] arguments)
    {
        RequireRunning();

        if (arguments.Length > 8 || arguments.Any(argument => argument.IndexOfAny([':', '\r', '\n']) >= 0)) {
            throw new ArgumentException("RCON gives at most 8 parameters, and a parameter has no colon and no line break.", nameof(arguments));
        }

        if (!_rconCommands.TryGetValue(command, out var type)) {
            throw new InvalidOperationException($"The plugin has no RCON command '{command}'.");
        }

        RconResult? result = null;
        Post($"rcon {command}", async () =>
        {
            var answer = await ((IRconCommand)Services.GetRequiredService(type)).ExecuteAsync(arguments, Stopping) ?? "";
            result = answer.Length <= LongestRconAnswer
                ? new(true, answer)
                : throw new InvalidOperationException($"The answer of the RCON command '{command}' has {answer.Length} characters. The limit is {LongestRconAnswer}.");
        });
        await StepAsync();

        return result ?? new(false, "");
    }

    /// <summary>The owner changes a setting, by its name such as <c>xp_per_chat</c>. The plugin gets <see cref="ISettings{TSettings}.Changed"/>.</summary>
    public async Task ChangeSettingAsync(string name, string value)
    {
        RequireRunning();
        Settings.Set(KnownKey(Settings, name, "setting"), value);
        Post("settings changed", () =>
        {
            foreach (var listener in _listeners.ToArray()) {
                listener.OnChanged();
            }

            return ValueTask.CompletedTask;
        });
        await StepAsync();
        CheckBalls("new numbers of the ball");
    }

    /// <summary>The owner changes a text, by its name such as <c>level_up</c>.</summary>
    public void ChangeText(string name, string value) => Texts.Set(KnownKey(Texts, name, "text"), value);

    /// <summary>
    /// Lets fake time pass. Scheduled jobs run and player data is saved at the times they are due.
    /// <see cref="TimeProvider"/> in the plugin moves with it.
    /// </summary>
    public async Task AdvanceAsync(TimeSpan time)
    {
        RequireRunning();
        var end = Now + time;

        while (_timers.Where(timer => timer.Due <= end).MinBy(timer => timer.Due) is { } next) {
            Now = next.Due;
            next.Due += next.Every;
            Post(next.What, next.Work);
            await StepAsync();
        }

        Now = end;
    }

    /// <summary>Stops the plugin as the emulator does before a reload: the plugin stops, then player data is saved.</summary>
    public async Task StopAsync()
    {
        if (_stopped) {
            return;
        }

        _stopped = true;
        _timers.Clear();
        Post("stop", () => _plugin.StopAsync(CancellationToken.None));
        Post("save player data", () =>
        {
            Save(null);

            return ValueTask.CompletedTask;
        });

        try {
            await StepAsync();
        }
        finally {
            await _stopping.CancelAsync();

            try {
                Directory.Delete(Plugin.DataDirectory, recursive: true);
            }
            catch (IOException) {
                // A file that plugin code still holds open stays in the temporary folder.
            }
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    internal TData DataOf<TData>(FakePlayer player) where TData : class, new()
    {
        if (!_tables.Any(table => table.Class == typeof(TData) && table.PlayerData)) {
            throw new InvalidOperationException($"{typeof(TData).Name} is not a player data class of this plugin. Mark it with [PlayerData].");
        }

        return _data.TryGetValue((typeof(TData), player.Id), out var held)
            ? (TData)held.Row
            : throw new InvalidOperationException($"The data of player {player.Id} is not loaded. Player data is there for players who are online. Use a table read for other players.");
    }

    /// <summary>A call of the plugin took the player out of the room. The plugin hears of it on its queue.</summary>
    internal async Task TakeOutOfRoomAsync(FakePlayer player)
    {
        if (player.RoomId is { } room) {
            player.RoomId = null;
            Publish(new PlayerLeftRoom(player, room));
            await DrainAsync();
        }
    }

    internal string Declared(string permissionKey) => _keys.Contains(permissionKey)
        ? permissionKey
        : throw new InvalidOperationException(
            $"The plugin did not declare the permission key '{permissionKey}'. Add [PermissionKey] to a const string field with the value \"{permissionKey}\", so the plugin gets it for every player.");

    /// <summary>The checks before a call to the emulator. A hook runs while the game waits, so it cannot make calls.</summary>
    internal ValueTask CallAsync(FakePlayer? player, bool online)
    {
        if (_answering) {
            // The hook may throw the task of the call away, so the error is kept and fails the hook after it returns.
            throw _callInHook = new InvalidOperationException(HookCallError);
        }

        if (online && player is { IsOnline: false }) {
            throw new PluginCallException(CallError.NotFound, $"The player {player.Id} is not online.");
        }

        return ValueTask.CompletedTask;
    }

    internal TableModel Table(Type row) =>
        _tables.FirstOrDefault(table => table.Class == row) ?? throw new InvalidOperationException($"{row.Name} is not a table class of this plugin. Mark it with [Table] or [PlayerData].");

    internal SortedDictionary<object[], object[]> RowsOf(TableModel table) => Rows.TryGetValue(table, out var rows) ? rows : Rows[table] = new(CellComparer.Instance);

    internal void AddLog(PluginLogLevel level, string message) => _log.Add(new(level, message));

    internal void Listen(IChangeListener listener)
    {
        if (!_listeners.Contains(listener)) {
            _listeners.Add(listener);
        }
    }

    internal void Post(string what, Func<ValueTask> work, Action<Exception>? failed = null) => _queue.Enqueue((what, work, failed));

    /// <summary>Lets a call run without waiting for it. A failure goes to the plugin's log.</summary>
    internal async void Forget(ValueTask call, string what)
    {
        try {
            await call;
        }
        catch (Exception e) {
            AddLog(PluginLogLevel.Warning, $"Could not {what}: {e.Message}");
        }
    }

    /// <summary>
    /// Does a gift or a take at most once per key. The key is taken first and given back when the hotel refuses.
    /// A key is kept for 90 days, or for ever when the plugin asks for that.
    /// </summary>
    internal GrantResult Once(OnceKey once, Action action)
    {
        var key = once.Value ?? "";

        if (key.Length == 0) {
            throw new PluginCallException(CallError.Invalid, "A call that gives or takes needs a once-only key, for example \"reward:42:level10\".");
        }

        if (_onceKeys.TryGetValue(key, out var used) && (used.Forever || Now - used.At < OnceKeysKept)) {
            return GrantResult.AlreadyDone;
        }

        _onceKeys[key] = (Now, once.KeepForever);

        try {
            action();
        }
        catch {
            _onceKeys.Remove(key);

            throw;
        }

        return GrantResult.Done;
    }

    /// <summary>
    /// Sends a message record to the client part of a player, through JSON as in the emulator. Returns what arrived, or null.
    /// An answer goes back with its request, so it needs no name of its own.
    /// </summary>
    internal async ValueTask<object?> SendToClientAsync(IPlayer player, object message, bool answer)
    {
        await CallAsync(null, false);
        ArgumentNullException.ThrowIfNull(message);
        var type = message.GetType();
        var name = Names.MessageName(type);

        if (!answer && name == null) {
            throw new InvalidOperationException($"{type.Name} needs [Message(\"{Plugin.Id}.<name>\")] to go to a client part.");
        }

        if (!answer && !Names.IsMessageOf(Plugin.Id, name!)) {
            throw new InvalidOperationException($"The message name '{name}' of {type.Name} does not belong to this plugin. It must start with '{Plugin.Id}.'.");
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(message, type, ClientJson.Options);

        if (json.Length > LargestToClient) {
            throw new PluginCallException(CallError.Invalid, $"A message to a client has at most {LargestToClient / 1024} KB of JSON.");
        }

        if (!answer && !Ready.ContainsKey(player.Id)) {
            return null;
        }

        var arrived = JsonSerializer.Deserialize(json, type, ClientJson.Options)!;

        if (!answer && _players.FirstOrDefault(known => known.Id == player.Id) is { } target) {
            target.Messages.Add(arrived);
        }

        return arrived;
    }

    private async Task<(bool Handled, object? Answer)> FromClientAsync(FakePlayer player, object message)
    {
        RequireRunning();
        RequireOnline(player);
        var name = Names.MessageName(message.GetType()) ?? "";
        var body = JsonSerializer.SerializeToUtf8Bytes(message, message.GetType(), ClientJson.Options);

        if (body.Length > LargestFromClient || !_messages.TryGetValue(name, out var binding) || ClientJson.Read(body, binding.Message) is not { } read) {
            return (false, null);
        }

        object? answer = null;
        Post($"message {name} in {binding.Class.Name}", async () =>
        {
            var result = await binding.RunAsync(Services.GetRequiredService(binding.Class), read, new FakeMessageContext(player, Stopping));

            if (result != null) {
                answer = await SendToClientAsync(player, result, answer: true);
            }
        });
        await StepAsync();

        return (true, answer);
    }

    private void Load(Type[] types)
    {
        _services.AddSingleton<IPluginContext>(new Context(this));
        _services.AddSingleton(Plugin);
        _services.AddSingleton<IPluginLog>(new FakeLog(this));
        _services.AddSingleton<TimeProvider>(new FakeClock(this, _options.StartsAt));
        _services.AddSingleton(typeof(ISettings<>), typeof(SettingsHolder<>));
        _services.AddSingleton(typeof(ITexts<>), typeof(TextsHolder<>));
        _services.AddSingleton(this);
        _services.AddSingleton<IPlayers>(new FakePlayers(this));
        _services.AddSingleton(Storage);
        _services.AddSingleton<IPluginQueue>(new FakeQueue(this));
        _services.AddSingleton<IClientMessages>(new FakeClient(this));
        _services.AddSingleton<IRooms>(Rooms);
        _services.AddSingleton<IFurniDirectory>(Rooms);
        _plugin.Configure(new Context(this));

        foreach (var type in types) {
            if (TableModel.Of(type, Plugin.Id) is not { } table) {
                continue;
            }

            if (_tables.Any(known => known.Name == table.Name)) {
                throw new InvalidOperationException($"The table `{table.Name}` is declared twice.");
            }

            _tables.Add(table);
        }

        foreach (var type in types) {
            Register(type);
        }

        FindFurni(types);
        _provider = _services.BuildServiceProvider();
        AddBoxesAndRows(types);
    }

    private void Register(Type type)
    {
        foreach (var (key, _, _) in DeclaredKeys.Of(type)) {
            _keys.Add(key);
        }

        if (type.GetCustomAttribute<CommandAttribute>() is { } attribute) {
            var command = new CommandBinding(type, attribute);

            if (attribute.Permission.Length > 0) {
                _keys.Add(attribute.Permission);
            }

            _services.TryAddSingleton(type);

            if (!Names.IsCommand(command.Name)) {
                AddLog(PluginLogLevel.Warning, $"The command '{command.Name}' was not added: A command name has 1 to 32 lower-case letters, digits and underscores.");
            }
            else if (!_commands.TryAdd(command.Name, command)) {
                AddLog(PluginLogLevel.Warning, $"The command '{command.Name}' was not added: The command '{command.Name}' already exists.");
            }
        }

        if (type.GetCustomAttribute<RconCommandAttribute>() is { } rcon && typeof(IRconCommand).IsAssignableFrom(type)) {
            _services.TryAddSingleton(type);

            if (Names.IsRconCommand(Plugin.Id, rcon.Name)) {
                _rconCommands.TryAdd(rcon.Name, type);
            }
            else {
                AddLog(PluginLogLevel.Warning,
                    $"The RCON command '{rcon.Name}' was not added: The name of an RCON command starts with '{Plugin.Id}.' and has lower-case letters, digits, '_' and '.', at most 64 characters.");
            }
        }

        if (type.GetCustomAttribute<ScheduleAttribute>() is { } schedule && typeof(IScheduledJob).IsAssignableFrom(type)) {
            var every = TimeSpan.Parse(schedule.Every, CultureInfo.InvariantCulture);
            _services.TryAddSingleton(type);
            _timers.Add(new($"job {type.Name}", every < ShortestJobInterval ? ShortestJobInterval : every, () => ((IScheduledJob)Services.GetRequiredService(type)).RunAsync(Stopping)));
        }

        foreach (var binding in HandlerBinding.Of(type)) {
            _services.TryAddSingleton(type);

            if (Events.Contains(binding.Subject) || Hooks.Contains(binding.Subject)) {
                (_handlers.TryGetValue(binding.Subject, out var list) ? list : _handlers[binding.Subject] = []).Add(binding);
            }
            else {
                AddLog(PluginLogLevel.Warning, $"{type.Name} handles {binding.Subject.Name}, which this emulator version does not send yet.");
            }
        }

        foreach (var binding in MessageBinding.Of(type)) {
            _services.TryAddSingleton(type);
            BindMessage(binding);
        }

        // The fake runs no Wired. A box class is in the container, so a test can call Run or Check itself.
        if (typeof(IWiredBox).IsAssignableFrom(type)) {
            _services.TryAddSingleton(type);
        }

        if (type.GetCustomAttribute<SettingsAttribute>() != null) {
            SetValues(Settings, type, _options.Settings);
        }

        if (type.GetCustomAttribute<TextsAttribute>() != null) {
            SetValues(Texts, type, _options.Texts);
        }
    }

    /// <summary>A handler whose record has no name of this plugin stops the start, so the test shows the mistake at once.</summary>
    private void BindMessage(MessageBinding binding)
    {
        var bound = Names.MessageName(binding.Message)
            ?? throw new InvalidOperationException($"{binding.Class.Name} handles {binding.Message.Name}, which needs [Message(\"{Plugin.Id}.<name>\")].");

        if (!Names.IsMessageOf(Plugin.Id, bound)) {
            throw new InvalidOperationException($"{binding.Class.Name} handles '{bound}'. A message name of this plugin must start with '{Plugin.Id}.'.");
        }

        if (!_messages.TryAdd(bound, binding)) {
            AddLog(PluginLogLevel.Warning, $"{binding.Class.Name} is not used: {_messages[bound].Class.Name} handles the message '{bound}' already.");
        }
    }

    /// <summary>A value that the owner set wins. Without one, the value is the default in the class.</summary>
    private static void SetValues(ValueStore store, Type type, Dictionary<string, string> owner)
    {
        foreach (var (key, value) in store.Defaults(type)) {
            store.Set(key, owner.FirstOrDefault(set => store.Key(set.Key) == key).Value ?? value);
        }
    }

    private async Task StartPluginAsync()
    {
        var unknown = _options.Settings.Keys.Where(name => !Settings.Has(Settings.Key(name))).Concat(_options.Texts.Keys.Where(name => !Texts.Has(Texts.Key(name)))).ToList();

        if (unknown.Count > 0) {
            throw new ArgumentException($"The plugin has no setting or text named {string.Join(", ", unknown)}. Use the name in snake case, such as xp_per_chat.");
        }

        if (_tables.Any(table => table.PlayerData)) {
            _timers.Add(new("save player data", PlayerDataSaves, () =>
            {
                Save(null);

                return ValueTask.CompletedTask;
            }));
        }

        Exception? error = null;
        Post("start", () => _plugin.StartAsync(new Context(this), Stopping), failed => error = failed);
        await DrainAsync();

        if (error != null) {
            ExceptionDispatchInfo.Throw(error);
        }

        PrepareHooks();
        CheckFurni();

        _failuresSeen = _failures.Count;

        foreach (var timer in _timers) {
            timer.Due = Now + timer.Every;
        }
    }

    /// <summary>The plugin makes its hook classes when it starts, so the first answer of a hook is short.</summary>
    private void PrepareHooks()
    {
        foreach (var hook in _handlers.Where(handlers => Hooks.Contains(handlers.Key)).SelectMany(handlers => handlers.Value).Select(binding => binding.Class).Distinct()) {
            try {
                Services.GetRequiredService(hook);
            }
            catch (Exception e) {
                AddLog(PluginLogLevel.Warning, $"The hook class {hook.Name} could not be made at the start. Its first answer may come late: {e.Message}");
            }
        }
    }

    /// <summary>
    /// Saves the player rows that changed since they were loaded or saved. A row that does not fit its columns is left out, and the log says why.
    /// Such a row is not tried again until it changes.
    /// </summary>
    private void Save(PlayerId? only)
    {
        foreach (var ((type, playerId), held) in _data.Where(held => only == null || held.Key.Player == only).ToList()) {
            var table = Table(type);
            var cells = table.Cells(held.Row);

            if (cells.SequenceEqual(held.Saved) || held.Refused != null && cells.SequenceEqual(held.Refused)) {
                continue;
            }

            if (table.Refusal(cells) is { } reason) {
                held.Refused = cells;
                AddLog(PluginLogLevel.Error, $"The data of player {playerId} in the table '{table.Name}' was not saved: {reason}");

                continue;
            }

            RowsOf(table)[table.KeyOf(cells)] = cells;
            held.Saved = cells;
            held.Refused = null;
        }
    }

    private void Publish(IPluginEvent e)
    {
        foreach (var handler in _handlers.GetValueOrDefault(e.GetType()) ?? []) {
            Post($"event {e.GetType().Name} in {handler.Class.Name}",
                () => (ValueTask)handler.Invoke(Services.GetRequiredService(handler.Class), e, new FakeEventContext(Stopping))!);
        }
    }

    /// <summary>The hooks of a question in the order of their priority. Hooks with the same priority keep the order of their classes.</summary>
    private List<HandlerBinding> HooksOf(Type subject) => _handlers.TryGetValue(subject, out var list) ? list.OrderBy(binding => binding.Priority).ToList() : [];

    /// <summary>Asks one hook class. False when it threw: the hook is then skipped, or it stops the action when it has "cancel on error".</summary>
    private bool Ask(HandlerBinding hook, IPluginHook question)
    {
        _answering = true;
        _callInHook = null;

        try {
            hook.Invoke(Services.GetRequiredService(hook.Class), question);

            if (_callInHook is { } call) {
                throw call;
            }

            return true;
        }
        catch (Exception e) {
            Fail($"hook {question.GetType().Name} in {hook.Class.Name}", e);

            return false;
        }
        finally {
            _answering = false;
        }
    }

    private async Task<ChatResult> StoppedAsync(FakePlayer player, ChatResult result)
    {
        await StoppedAsync(player, new HookResult(false, result.Reason), alert: false);

        return result;
    }

    /// <summary>The player gets the reason of a stopped action: a whisper, or an alert where the player may not be in a room. An empty reason shows nothing.</summary>
    private async Task<HookResult> StoppedAsync(FakePlayer player, HookResult result, bool alert)
    {
        if (result.Reason.Length > 0) {
            (alert ? player.Alerts : player.Whispers).Add(result.Reason.Length > LongestReason ? result.Reason[..LongestReason] : result.Reason);
        }

        await StepAsync();

        return result;
    }

    /// <summary>Asks the hook classes one by one. Returns how the first one that stops the action stopped it, or null.</summary>
    private HookResult? Decide<THook>(Func<THook> question) where THook : CancellableHook
    {
        foreach (var hook in HooksOf(typeof(THook))) {
            var asked = question();
            var answered = Ask(hook, asked);

            if (answered ? asked.IsCancelled : hook.CancelOnError) {
                return new(false, answered ? asked.Reason : "");
            }
        }

        return null;
    }

    private static bool Turned(int rotation) => rotation % 4 == 2;

    private (CommandBinding Command, string[] Arguments)? Command(string text)
    {
        if (!text.StartsWith(':') || string.IsNullOrWhiteSpace(text[1..])) {
            return null;
        }

        var words = text[1..].Split(' ');

        return _commands.TryGetValue(words[0].ToLowerInvariant(), out var command) ? (command, words[1..]) : null;
    }

    /// <summary>Runs the queue until it is empty, then throws the first new failure when the test asked for that.</summary>
    private async Task StepAsync()
    {
        await DrainAsync();

        if (_options.ThrowFailures && _failures.Count > _failuresSeen) {
            var first = _failures[_failuresSeen];
            _failuresSeen = _failures.Count;
            ExceptionDispatchInfo.Throw(first.Exception);
        }

        _failuresSeen = _failures.Count;
    }

    private async Task DrainAsync()
    {
        if (_draining) {
            return;
        }

        _draining = true;

        try {
            while (_queue.TryDequeue(out var item)) {
                try {
                    await item.Work();
                }
                catch (Exception e) {
                    item.Failed?.Invoke(e);
                    Fail(item.What, e);
                }
            }
        }
        finally {
            _draining = false;
        }
    }

    private void Fail(string what, Exception error)
    {
        if (error is not OperationCanceledException) {
            _failures.Add(new(what, error));
        }
    }

    private void RequireRunning()
    {
        if (_stopped) {
            throw new InvalidOperationException("The plugin is stopped.");
        }
    }

    private static void RequireOnline(FakePlayer player)
    {
        if (!player.IsOnline) {
            throw new InvalidOperationException($"{player} is offline. Call LoginAsync first.");
        }
    }

    private static RoomId RequireRoom(FakePlayer player)
    {
        RequireOnline(player);

        return player.RoomId ?? throw new InvalidOperationException($"{player} is not in a room. Call EnterRoomAsync first.");
    }

    private static string KnownKey(ValueStore store, string name, string what) =>
        store.Has(store.Key(name)) ? store.Key(name) : throw new ArgumentException($"The plugin has no {what} named '{name}'. Use the name in snake case, such as xp_per_chat.", nameof(name));

    private static string CheckId(string id)
    {
        if (!Names.IdRule().IsMatch(id)) {
            throw new InvalidOperationException($"The id '{id}' is not allowed. An id has 3 to 24 lower-case letters and digits and starts with a letter.");
        }

        return Names.ReservedIds.Contains(id) ? throw new InvalidOperationException($"The id '{id}' is reserved.") : id;
    }

    /// <summary>Reads the <c>plugin.json</c> that the build put in the DLL, with the checks of the emulator.</summary>
    private static (string Id, string Version) ReadManifest(Assembly assembly)
    {
        using var stream = assembly.GetManifestResourceStream("plugin.json")
                           ?? throw new InvalidOperationException(
                               $"{assembly.GetName().Name}.dll has no plugin.json. Put a plugin.json next to the project file of the plugin, or set FakeHotelOptions.PluginId.");
        using var document = JsonDocument.Parse(stream, new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;

        string Text(string field) =>
            root.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()!
                : throw new InvalidOperationException($"The plugin.json file needs a text value for '{field}'.");

        var id = CheckId(Text("id"));
        var (name, version, sdk) = (Text("name"), Text("version"), Text("sdk"));

        if (name.Length is 0 or > 64) {
            throw new InvalidOperationException("The name must have 1 to 64 characters.");
        }

        if (!Names.VersionRule().IsMatch(version)) {
            throw new InvalidOperationException($"The version '{version}' is not a semantic version such as 1.2.0.");
        }

        if (!Names.SdkRule().IsMatch(sdk) || Version.Parse(sdk) > Version.Parse(HostSdk)) {
            throw new InvalidOperationException($"The sdk version '{sdk}' must have two numbers and be at most {HostSdk}.");
        }

        return (id, version);
    }

    private static Type[] TypesOf(Assembly assembly)
    {
        try {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e) {
            return e.Types.Where(type => type != null).ToArray()!;
        }
    }

    private sealed class HeldRow(object row, object[] saved)
    {
        public object Row { get; } = row;

        /// <summary>The cells as the table has them. A row that nobody changed is not saved.</summary>
        public object[] Saved { get; set; } = saved;

        /// <summary>The cells that were refused last, or null.</summary>
        public object[]? Refused { get; set; }
    }

    private sealed class Timer(string what, TimeSpan every, Func<ValueTask> work)
    {
        public string What => what;
        public TimeSpan Every => every;
        public Func<ValueTask> Work => work;
        public TimeSpan Due { get; set; }
    }

    private sealed class Context(FakeHotel hotel) : IPluginContext, IPluginBuilder
    {
        public PluginInfo Plugin => hotel.Plugin;

        IServiceProvider IPluginContext.Services => hotel.Services;

        IServiceCollection IPluginBuilder.Services => hotel._services;
    }
}
