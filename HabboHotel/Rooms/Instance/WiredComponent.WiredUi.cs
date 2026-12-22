using System.Collections.Immutable;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Outgoing.Handshake;
using Plus.Communication.Packets.Outgoing.Rooms.Engine;
using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.Communication.Packets.Outgoing.Rooms.Notifications;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Items.Wired.Ui;

namespace Plus.HabboHotel.Rooms.Instance;

/// <summary>The room's UI furni windows and the windows each user has open.</summary>
public partial class WiredComponent
{
    private IWiredUiWindowStore? _uiStore;
    private readonly WiredUiRoom _ui = new();

    /// <summary>The saved windows of the UI furni; tests replace the database store.</summary>
    public IWiredUiWindowStore UiWindowStore
    {
        get => _uiStore ??= new DatabaseWiredUiWindowStore(_database);
        set => _uiStore = value;
    }

    /// <summary>A user with wired rights used a UI furni: the client opens its editor and asks for the window.</summary>
    internal void OpenUiEditor(GameClient session, Item item)
    {
        if (Settings.CanModify(session) && UiFurni(item.Id) != null) {
            session.Send(new WiredUiOpenConfigurationComposer(item.Id));
        }
    }

    internal void SendUiEditor(GameClient session, uint furniId) => _engine.Mutate(() =>
    {
        if (!Settings.CanModify(session) || UiFurni(furniId) is not { } item || UiWindow(item) is not { } window) {
            return false;
        }

        session.Send(new WiredUiConfigurationComposer(window));

        return true;
    });

    /// <summary>
    /// A save of a UI furni editor. A block that does not fit the furni's own layout gets no answer. A saved window is stored with its
    /// texts through <paramref name="filter"/>, and the editor gets an object data update before its result.
    /// </summary>
    internal void SaveUiWindow(GameClient session, IIncomingPacket packet, Func<string, string> filter) => _engine.Mutate(() =>
    {
        if (!WiredUiWindowCodec.TryReadHeader(packet, out var header)) {
            return false;
        }

        var furniId = header.FurniId;
        var item = UiFurni(furniId);
        var result = WiredUiRules.Admission(Settings.CanModify(session), item != null);

        if (result == null) {
            var layout = WiredUiRules.TypeOf(item!.Definition.ItemName)!.Value;

            if (!WiredUiWindowCodec.TryReadContent(packet, layout, out var content)) {
                return false;
            }

            if (content is WiredUiCutscene { Options.Length: > WiredUiRules.MaxCutsceneOptions }) {
                session.Send(new ErrorReportComposer(WiredUiRules.TooManyCutsceneOptionsReport, 1, _clock.GetUtcNow()));

                return false;
            }

            var window = header.Window(content);
            result = WiredUiRules.Check(layout, header.Type, window, OtherCutsceneIds(furniId));

            if (result == WiredUiSaveResult.Ok) {
                var filtered = false;
                var saved = WiredUiRules.Stored(window, text =>
                {
                    var clean = filter(text);
                    filtered |= clean != text;

                    return clean;
                });
                UiWindowStore.Save(saved, item.Definition.ItemName);
                _ui.Remember(saved);

                if (filtered) {
                    session.Send(new RoomNotificationComposer("content_moderation.message_blocked", new Dictionary<string, string>
                    {
                        { "context", "WIRED_CHAT" },
                        { "message", "Bobba! That text was flagged by our system. Please try again." }
                    }));
                }

                session.Send(new ObjectDataUpdateComposer(furniId, ""));
            }
        }

        session.Send(new WiredUiUpdateResultComposer(furniId, result.Value));

        return true;
    });

    /// <summary>An input from a user's window. Its UI Input stacks run at once, so their output comes before the input's answer.</summary>
    internal void UiInput(GameClient session, uint furniId, int requestId, string input) =>
        RunForUser(session, user => _ui.Input(user.HabboId, furniId, requestId, input, _engine.NowMilliseconds));

    internal void UiUserClosed(GameClient session, uint furniId) => RunForUser(session, user => _ui.UserClosed(user.HabboId, furniId));

    /// <summary>Open UI: shows each picked window to each user. Runs inside the effect of <paramref name="context"/>.</summary>
    internal bool OpenUi(WiredRuntimeContext context, RoomUser[] users, uint[] picks, bool closeExisting)
    {
        var windows = picks.Select(furniId => UiFurni(furniId) is { } item ? UiWindow(item) : null).OfType<WiredUiWindow>().ToArray();
        var changed = false;

        foreach (var user in users) {
            changed |= RunUi(user, _ui.Open(user.HabboId, windows, closeExisting), context);
        }

        return changed;
    }

    /// <summary>Close UI: closes each picked window, and with <paramref name="sameGroup"/> the open window of its group.</summary>
    internal bool CloseUi(WiredRuntimeContext context, RoomUser[] users, uint[] picks, bool sameGroup)
    {
        var changed = false;

        foreach (var user in users) {
            changed |= RunUi(user, _ui.Close(user.HabboId, picks, sameGroup), context);
        }

        return changed;
    }

    internal bool UiIsOpen(int habboId, uint furniId, bool sameGroup) => _ui.IsOpen(habboId, furniId, sameGroup);

    private void RunForUser(GameClient session, Func<RoomUser, List<WiredUiStep>> decide)
    {
        if (_room.GetRoomUserManager()?.GetRoomUserByHabbo(session.GetHabbo().Id) is not { } user) {
            return;
        }

        WithRoomOwner(true, () => _engine.Mutate(() => RunUi(user, decide(user))));
        FlushSpeechOutput();
    }

    // The packets wait with the chat output of the stacks the steps fire, so the user gets both in the order of the steps. Inside an
    // effect, the effects of the UI Closed stacks run after that effect, so the steps after them wait for them.
    private bool RunUi(RoomUser user, IReadOnlyList<WiredUiStep> steps, WiredRuntimeContext? effect = null)
    {
        void Send(IServerPacket packet)
        {
            if (user.GetClient() is { } client) {
                AfterFlash(() => client.Send(packet));
            }
        }

        for (var index = 0; index < steps.Count; index++) {
            var step = steps[index];

            switch (step.Kind) {
                case WiredUiStepKind.Show:
                    Send(new WiredUiShowComposer(step.Window!));
                    break;
                case WiredUiStepKind.Close:
                    Send(new WiredUiCloseComposer(step.FurniId));
                    break;
                case WiredUiStepKind.Result:
                    Send(new WiredUiInputResultComposer(step.FurniId, step.RequestId, step.Input, step.Result, ""));
                    break;
                case WiredUiStepKind.Input:
                    FireUi(WiredEventKind.UiInput, user, step.FurniId, step.Input);
                    break;
                case WiredUiStepKind.Closed:
                    FireUi(WiredEventKind.UiClosed, user, step.FurniId, "");

                    if (effect != null && index + 1 < steps.Count) {
                        var rest = steps.Skip(index + 1).ToArray();

                        if (_engine.ScheduleAux(effect, 0, () => RunUi(user, rest, effect))) {
                            return true;
                        }
                    }

                    break;
            }
        }

        return steps.Count > 0;
    }

    // The UI triggers run at once, inside the input or the stack that caused them.
    private void FireUi(WiredEventKind kind, RoomUser user, uint furniId, string input) => _engine.DispatchAtOnce(new(kind)
    {
        Actor = user,
        EventItem = UiFurni(furniId),
        SourceId = furniId,
        Message = input,
        Visits = _room.GetRoomUserManager()?.Visits ?? int.MaxValue
    });

    private ImmutableArray<string> ListenedUiInputs() =>
        WiredUiRules.ListenedInputs(ConfiguredBoxes(WiredUiRules.InputTrigger).Select(box => box.Configuration.Text));

    /// <summary>
    /// The key a save of a UI box is refused with, or null. Every picked furni must be a UI furni, and UI Input must list inputs of the
    /// room's UI furni.
    /// </summary>
    internal string? UiSaveRefusal(string name, WiredNativeEditorConfiguration native)
    {
        if (!WiredUiRules.UiBoxes.Contains(name)) {
            return null;
        }

        string? refusal = null;
        _engine.Mutate(() =>
        {
            if ((native.FurniSourceTypes.IsDefaultOrEmpty || native.FurniSourceTypes[0] == WiredSources.Selected)
                && native.PrimaryItems.Any(pick => _room.GetRoomItemHandler()?.GetItem(pick.ItemId) is { } picked && (picked.IsTemporary || !WiredUiRules.IsUiFurni(picked)))) {
                refusal = WiredUiRules.RequireUiFurniture;
            }
            else if (name == WiredUiRules.InputTrigger && !WiredUiRules.ValidTriggerInputs(native.Text, RoomUiInputs())) {
                refusal = WiredUiRules.InputsInvalid;
            }

            return true;
        });

        return refusal;
    }

    /// <summary>Editor context 10 of UI Input: every input of the room's UI furni.</summary>
    internal ImmutableArray<string> UiInputOptions()
    {
        var inputs = ImmutableArray<string>.Empty;
        _engine.Mutate(() =>
        {
            inputs = RoomUiInputs();

            return true;
        });

        return inputs;
    }

    private string[] OtherCutsceneIds(uint furniId) =>
        [.. UiFurniInRoom().Where(item => item.Id != furniId).Select(UiWindow).Select(window => window is null ? null : WiredUiRules.CutsceneId(window)).OfType<string>()];

    private ImmutableArray<string> RoomUiInputs() => WiredUiRules.RoomInputs(UiFurniInRoom().Select(UiWindow).OfType<WiredUiWindow>());

    private IEnumerable<Item> UiFurniInRoom() => _room.GetRoomItemHandler()?.GetFloor.Where(item => !item.IsTemporary && WiredUiRules.IsUiFurni(item)) ?? [];

    private Item? UiFurni(uint furniId) => _room.GetRoomItemHandler()?.GetItem(furniId) is { IsTemporary: false } item && WiredUiRules.IsUiFurni(item) ? item : null;

    private WiredUiWindow? UiWindow(Item item) => _ui.Window(item.Id) ?? _ui.Load(item, UiWindowStore);

    private void UiFurniDetached(Item item)
    {
        if (!item.IsTemporary && WiredUiRules.IsUiFurni(item) && _room.GetRoomItemHandler()?.GetItem(item.Id) is null) {
            _ui.PickedUp(item.Id);
        }
    }

    private void UiFurniAttached(Item item)
    {
        if (!item.IsTemporary && WiredUiRules.IsUiFurni(item) && ReferenceEquals(_room.GetRoomItemHandler()?.GetItem(item.Id), item)) {
            _ui.Load(item, UiWindowStore);
        }
    }
}
