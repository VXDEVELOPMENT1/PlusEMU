using System.Runtime.CompilerServices;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items.Wired.Cinematic;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Items.Wired.Variables;

namespace Plus.HabboHotel.Rooms.Instance;

/// <summary>The cinematic camera control of each user, the open cinematic speech cards and the skip and completion answers.</summary>
public partial class WiredComponent
{
    // A viewer has at most this many speech cards open.
    private const int MaxSpeechCards = 20;

    // The reasons a speech card disappears, as bits of the Speech box's mask.
    private const int SpeechNext = 1, SpeechTimeout = 2, SpeechReplaced = 4, SpeechClosed = 8, SpeechSpeakerLeft = 16;

    private readonly Lock _cinematicLock = new();
    // Keyed by the visit, so nothing given while a user leaves is there when the user comes back.
    private readonly ConditionalWeakTable<RoomUser, CinematicViewer> _cinematic = new();
    private readonly List<(RoomUser Viewer, object Key, Action Apply)> _cinematicOffers = [];
    private readonly List<CinematicPacket> _cinematicPackets = [];
    private int _speechIds;

    private sealed class CinematicPacket(WiredRuntimeEvent @event, long delay)
    {
        public WiredRuntimeEvent Event { get; } = @event;
        public long Delay { get; } = delay;
        public List<(RoomUser Viewer, CinematicWiredOperation Operation)> Operations { get; } = [];
    }

    private sealed class CinematicViewer
    {
        public CinematicControl? Control;
        public readonly Dictionary<(int Category, int Id), SpeechCard> Cards = [];
    }

    // The timeout is 0 and the Next delay -1 when the box does not offer them.
    private sealed record SpeechCard(int SpeechId, long OpenedAt, int TimeoutMs, int NextMs, CinematicSpeechChange? Change)
    {
        public bool Accepts(int reason, long now) => reason switch
        {
            0 => NextMs >= 0 && now - OpenedAt >= NextMs,
            1 => TimeoutMs > 0 && now - OpenedAt >= TimeoutMs,
            _ => true
        };
    }

    internal bool IsCameraControlled(RoomUser user)
    {
        lock (_cinematicLock) {
            return Control(user) != null;
        }
    }

    internal void ControlCamera(RoomUser user, CinematicControl control)
    {
        lock (_cinematicLock) {
            _cinematic.GetOrCreateValue(user).Control = control;
        }
    }

    /// <summary>While Wired controls the camera without the chat bar, the room ignores the user's chat and whispers.</summary>
    internal bool ChatBlockedByCamera(RoomUser user)
    {
        lock (_cinematicLock) {
            return Control(user) is { ChatBar: false };
        }
    }

    /// <summary>While Wired controls the camera without "allow walking", the room ignores the user's own walk requests.</summary>
    internal bool WalkBlockedByCamera(RoomUser user)
    {
        lock (_cinematicLock) {
            return Control(user) is { AllowWalk: false };
        }
    }

    /// <summary>While Wired controls the camera without "allow interacting with furniture", the user cannot use furni.</summary>
    internal bool FurniUseBlockedByCamera(RoomUser user)
    {
        lock (_cinematicLock) {
            return Control(user) is { AllowFurniUse: false };
        }
    }

    private CinematicControl? Control(RoomUser user) =>
        _cinematic.TryGetValue(user, out var viewer) ? viewer.Control : null;

    /// <summary>Ends the control and closes the speech cards of the user.</summary>
    internal void ReleaseCamera(RoomUser user)
    {
        CinematicViewer? released;

        lock (_cinematicLock) {
            _cinematic.Remove(user, out released);
        }

        ChangeOnSpeechEnd(user, released?.Cards.Values.ToArray() ?? [], SpeechClosed);
    }

    /// <summary>
    /// Opens or replaces the card of a speaker for a viewer and returns its new speech id. Null when the viewer already has the most
    /// cards open; a replace is always allowed.
    /// </summary>
    internal int? OpenSpeech(RoomUser viewer, (int Category, int Id) speaker, int timeoutMs, int nextMs, CinematicSpeechChange? change)
    {
        SpeechCard? replaced;
        int speechId;

        lock (_cinematicLock) {
            var cards = _cinematic.GetOrCreateValue(viewer).Cards;

            if (!cards.TryGetValue(speaker, out replaced) && cards.Count >= MaxSpeechCards) {
                return null;
            }

            speechId = ++_speechIds;
            cards[speaker] = new(speechId, _engine.NowMilliseconds, timeoutMs, nextMs, change);
        }

        ChangeOnSpeechEnd(viewer, replaced is null ? [] : [replaced], SpeechReplaced);

        return speechId;
    }

    /// <summary>Closes the viewer's card of the speaker. False when the viewer has none.</summary>
    internal bool CloseSpeech(RoomUser viewer, (int Category, int Id) speaker)
    {
        SpeechCard? closed = null;

        lock (_cinematicLock) {
            if (_cinematic.TryGetValue(viewer, out var state)) {
                state.Cards.Remove(speaker, out closed);
            }
        }

        if (closed is null) {
            return false;
        }

        ChangeOnSpeechEnd(viewer, [closed], SpeechClosed);

        return true;
    }

    /// <summary>
    /// An effect wants to do this for the viewer. When the effects that run together have made their offers, the viewer gets one random
    /// offer per key.
    /// </summary>
    internal void OfferCinematic(RoomUser viewer, object key, Action apply) => _cinematicOffers.Add((viewer, key, apply));

    private void SettleCinematicOffers(Random random)
    {
        var offers = _cinematicOffers.ToArray();
        _cinematicOffers.Clear();
        random.Shuffle(offers);

        foreach (var (_, _, apply) in offers.DistinctBy(offer => (offer.Viewer, offer.Key))) {
            apply();
        }
    }

    /// <summary>
    /// Queues one operation for a viewer. After the flash each viewer gets one packet per event and delay, with its operations in the
    /// order they were queued.
    /// </summary>
    internal void SendCinematic(WiredRuntimeContext context, RoomUser viewer, CinematicWiredOperation operation)
    {
        var delay = _engine.ExecutingDelay;
        CinematicPacket started;

        lock (_cinematicLock) {
            if (_cinematicPackets.Find(packet => ReferenceEquals(packet.Event, context.Event) && packet.Delay == delay) is { } open) {
                open.Operations.Add((viewer, operation));

                return;
            }

            started = new(context.Event, delay) { Operations = { (viewer, operation) } };
            _cinematicPackets.Add(started);
        }

        AfterFlash(() => FlushCinematic(started), context);
    }

    private void FlushCinematic(CinematicPacket packet)
    {
        lock (_cinematicLock) {
            _cinematicPackets.Remove(packet);
        }

        foreach (var group in packet.Operations.GroupBy(entry => entry.Viewer)) {
            group.Key.GetClient()?.Send(new CinematicWiredComposer(_room.Id, [.. group.Select(entry => entry.Operation)]));
        }
    }

    /// <summary>Skip: a controlled user may skip when the box allows it, or when the user can edit Wired and is not in play test mode.</summary>
    internal void SkipCinematicCamera(GameClient session)
    {
        if (session.GetHabbo() is not { } habbo || _room.GetRoomUserManager()?.GetRoomUserByHabbo(habbo.Id) is not { } user) {
            return;
        }

        int zoomBack;

        lock (_cinematicLock) {
            if (!_cinematic.TryGetValue(user, out var viewer) || viewer.Control is not { } control
                || !control.AllowSkip && (!Settings.CanModify(session) || habbo.WiredPreferences.PlayTestMode)) {
                return;
            }

            zoomBack = control.ZoomBackMs;
            _cinematic.Remove(user);
        }

        session.Send(new CinematicWiredComposer(_room.Id, [new(WiredCinematicActions.StopCode, [zoomBack, 0])]));
        // Unlike Stop Camera, a skip closes the cards without changing their variables.
        WithRoomOwner(true, () => _engine.Mutate(() => _engine.DispatchAtOnce(new(WiredEventKind.CameraSkip)
        {
            Actor = user,
            Visits = _room.GetRoomUserManager()?.Visits ?? int.MaxValue
        })));
        FlushSpeechOutput();
    }

    /// <summary>
    /// A viewer's card closed: 0 Next, 1 timeout, 2 the speaker is gone. Only the viewer's own open speech counts, once. Next and the timeout
    /// need their time to have passed. A speaker who is still here closes the card without a change.
    /// </summary>
    internal void CompleteCinematicSpeech(GameClient session, uint roomId, int speechId, int reason)
    {
        if (roomId != _room.Id || reason is < 0 or > 2 || session.GetHabbo() is not { } habbo
            || _room.GetRoomUserManager()?.GetRoomUserByHabbo(habbo.Id) is not { } user) {
            return;
        }

        (int Category, int Id) speaker;
        SpeechCard card;

        lock (_cinematicLock) {
            if (!_cinematic.TryGetValue(user, out var viewer)) {
                return;
            }

            (speaker, card) = viewer.Cards.FirstOrDefault(open => open.Value.SpeechId == speechId);

            if (card is null || !card.Accepts(reason, _engine.NowMilliseconds)) {
                return;
            }

            viewer.Cards.Remove(speaker);
        }

        if (reason != 2 || !IsInRoom(speaker)) {
            ChangeOnSpeechEnd(user, [card], reason switch { 0 => SpeechNext, 1 => SpeechTimeout, _ => SpeechSpeakerLeft });
        }
    }

    private bool IsInRoom((int Category, int Id) speaker) => speaker.Category == WiredCinematicRules.AvatarCategory
        ? _room.GetRoomUserManager()?.GetRoomUserByVirtualId(speaker.Id) != null
        : _room.GetRoomItemHandler().GetItem(unchecked((uint)speaker.Id)) != null;

    /// <summary>Changes the user variable of the viewer for each card whose mask lists the reason. Never call it while holding the cinematic lock.</summary>
    private void ChangeOnSpeechEnd(RoomUser viewer, IEnumerable<SpeechCard> cards, int reason)
    {
        var changes = cards.Select(card => card.Change).OfType<CinematicSpeechChange>()
            .Where(change => (change.Mask & reason) != 0).ToArray();

        if (changes.Length == 0) {
            return;
        }

        // Inside a Wired run the change joins the running pass, so the run's own publication is not flushed early.
        if (_engine.CurrentThreadOwnsPass) {
            Change();

            return;
        }

        WithRoomOwner(true, () => _engine.Mutate(Change));

        bool Change()
        {
            var holder = WiredVariableRuntimeFrames.UserHolder(viewer);
            var frame = new WiredVariableFrame(_room.Id, [holder]);

            foreach (var change in changes) {
                // Like Change Variable Value, the change never gives the viewer a variable it does not hold.
                if (Variables.Module.TryResolveCatalogId(change.VariableId, WiredVariableTarget.User, out var reference)
                    && change.Operand() is { } operand) {
                    Variables.Module.Change(reference, holder, WiredVariableMutation.Set,
                        current => WiredVariableArithmetic.Apply(change.Operator, current, operand), frame, notifyUnchanged: true);
                }
            }

            return true;
        }
    }

    private void ForgetCinematic(RoomUser user)
    {
        lock (_cinematicLock) {
            _cinematic.Remove(user);
        }
    }
}

/// <summary>
/// What a Speech card changes when it disappears: the viewer's user variable, the operator, the operand read at that moment (null when
/// its variable has no holder), and the mask of the reasons that count.
/// </summary>
internal sealed record CinematicSpeechChange(string VariableId, int Operator, Func<long?> Operand, int Mask);
