using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Games.Teams;
using Plus.HabboHotel.Rooms.PathFinding;

namespace Plus.HabboHotel.Items.Wired.Modern.Actions;

/// <summary>What built-in effects do to an avatar or a furni. Effects of plugins call the same functions, so the client sees the same packets.</summary>
internal static class WiredActionVerbs
{
    private const int TeleportEffectId = 4;
    private const int FastTeleportEffectId = 235;

    /// <summary>The message of Show Message for one avatar: a whisper, or chat to the room. False when the avatar cannot get it now.</summary>
    internal static bool ShowMessage(WiredRuntimeContext context, RoomUser user, Func<string> text, bool shownToRoom, int style, int bubbleWidth)
    {
        var client = user.GetClient();

        // A message shown to everyone for a bot is said by the bot (Bot Reached Furni/Avatar + Show Message). A private one has nobody to go to.
        if (client == null && !(user.IsBot && shownToRoom)) {
            return false;
        }

        var shownAt = context.NowMilliseconds;

        if (!shownToRoom && !WiredChatRate.For(user).TryAdmit(shownAt)) {
            return false;
        }

        var packet = new WiredChatComposer(user.VirtualId, user.VirtualId, text(), style, bubbleWidth, !shownToRoom);

        var room = context.Room;
        var target = client;
        // A bot saying the message to everyone turns heads like its own chat.
        var turnsHeads = shownToRoom && user.IsBot && !user.IsPet;

        room.GetWired().AfterFlash(() =>
        {
            if (packet.Private) {
                target!.Send(packet);
            }
            else {
                room.SendChat(receiver => packet with { ReceiverVirtualId = receiver }, receiver => WiredChatRate.For(receiver).TryAdmit(shownAt));
            }

            if (turnsHeads) {
                room.GetRoomUserManager().TurnHeadsToward(user);
            }

            // A Show Message wakes a sleeping user on the next room tick, as their own chat does. An awake user's idle time is not touched.
            if (!user.IsBot && user.IsAsleep) {
                user.UnIdle(atRoomTick: true);
            }
        }, context);

        return true;
    }

    /// <summary>The state write of Toggle State: the new state goes out with the room's state batch and raises Furni State Changed.</summary>
    internal static void SetState(WiredRuntimeContext context, Item item, string state, Action<WiredRuntimeEvent> publish)
    {
        var mark = FurnitureStateEvents.Mark();
        item.LegacyDataString = state;

        context.Room.GetWired().PublishState(item, true);

        if (FurnitureStateEvents.TakeWriteSince(item, mark)) {
            publish(new(WiredEventKind.StateChanged) { Actor = FurnitureStateEvents.Present(context.Room, context.Event.Actor), EventItem = item });
        }
    }

    /// <summary>Sets a state as Toggle State does. In a room with sequenced gates, a gate goes through its sequencer.</summary>
    internal static bool WriteState(WiredRuntimeContext context, Item item, string state, Action<WiredRuntimeEvent> publish)
    {
        if (GateTransitionService.For(context.Room) == null) {
            SetState(context, item, state, publish);

            return true;
        }

        return GateTransitionService.ToggleState(item, current => current == state ? null : state, GateCloseReason.Wired, afterWrite: _ =>
        {
            if (FurnitureStateEvents.TakeFollowedWrite(item)) {
                publish(new(WiredEventKind.StateChanged) { Actor = FurnitureStateEvents.Present(context.Room, context.Event.Actor), EventItem = item });
            }
        }) is GateTransition.Applied or GateTransition.Queued;
    }

    /// <summary>The join of Join Team for one avatar, with its effect on the next state update and the YouArePlayingGame packet.</summary>
    internal static bool JoinTeam(WiredRuntimeContext context, RoomUser user, int type, Team team, int mode)
    {
        // A frozen user keeps the freeze effect when it joins or leaves a Wired, Battle Banzai or Freeze team. Unfreeze then shows the
        // effect of its team at that time (223 Wired Red, 36 Battle Banzai Yellow, 40 Freeze Red), or 0 without a team.
        var frozen = WiredAvatarState.For(context.Room);
        var moved = WiredGameState.For(context.Room).Join(context.Room, user, type, team, mode, context.Targets.AllUsers(),
            (member, joined, effect) => DeliverOnStateUpdate(context, () =>
            {
                if (member.IsAttachedTo(context.Room) && member.Team == joined
                    && !frozen.SetEffectAfterThaw(member, _ => effect)) {
                    member.ApplyEffect(effect);
                }
            }));

        // YouArePlayingGame goes out with the join (true) and the leave (false), in the same tick and ahead of the team effect
        // (223 on join, 0 on leave) of the next state update. A join into the user's own team sends nothing.
        if (moved) {
            user.GetClient()?.Send(new YouArePlayingGameComposer(true));
        }

        return moved;
    }

    /// <summary>The leave of Leave Team for one avatar. A leave sends YouArePlayingGame even outside a team.</summary>
    internal static bool LeaveTeam(WiredRuntimeContext context, RoomUser user)
    {
        var frozen = WiredAvatarState.For(context.Room);
        var moved = WiredGameState.For(context.Room).Leave(context.Room, user, (member, effect) => DeliverOnStateUpdate(context, () =>
        {
            if (!member.IsAttachedTo(context.Room) || member.Team != Team.None
                || frozen.SetEffectAfterThaw(member, previous => previous == effect ? 0 : previous)) {
                return;
            }

            if (member.GetClient()?.GetHabbo()?.Effects?.CurrentEffect == effect) {
                member.ApplyEffect(0);
            }
        }));

        user.GetClient()?.Send(new YouArePlayingGameComposer(false));

        return moved;
    }

    // The own avatar's effect change reaches the client on the next 500 ms state update, for joins and leaves alike.
    private static void DeliverOnStateUpdate(WiredRuntimeContext context, Action apply)
    {
        if (!context.Room.GetWired().ScheduleAux(context, 0, apply, alignToStateUpdate: true)) {
            apply();
        }
    }

    /// <summary>The teleport of Teleport To Furni, with its effect and the room ticks of its steps.</summary>
    internal static bool Teleport(WiredRuntimeContext context, WiredRoomMovement movement, RoomUser user, Item target, bool fast)
    {
        // A freeze that ends on teleport ends before the move, including when the user is already there.
        WiredAvatarState.For(context.Room).Thaw(user, true, out var effectAfterFreeze);

        if (!context.Targets.ResolveFurni(context, [target.Id], 100, raw: true).Any(attached => ReferenceEquals(attached, target))) {
            return false;
        }

        // A user already on the target is teleported all the same: it is republished at +1.5 s and relocated onto the target at +2.0 s.
        var room = context.Room;

        bool Relocate(bool raiseWalkOn = true)
        {
            var (x, y) = TeleportLanding(room, user, target);

            return movement.MoveAvatar(context, user, x, y, false, 2, ignoreOccupants: true, raiseWalkOn: raiseWalkOn);
        }

        var effects = user.GetClient()?.GetHabbo()?.Effects;

        if (!user.IsBot && effects == null) {
            return Relocate();
        }

        // Every step counts in room ticks from the first tick after the firing.
        // Normal: effect 4 at the firing, the avatar republished on the 3rd tick, relocated on the 4th and the effect dropped on the 7th
        // (1500 ms after the landing); the walk is not stopped. Fast: effect 235, the walk ends on the tile being stepped onto, the avatar
        // is republished on the 1st tick, lands on the 2nd and the effect drops on the 3rd. A fast teleport from a walk-off stack fired
        // with a step's announce arrives on the next tick and lands on the one after.
        // Each step runs at the start of its tick's room pass, so it goes out with that tick's avatar updates, whatever the phase of the
        // firing against the 500 ms Wired clock.
        var wired = room.GetWired();
        var firstTick = wired.FirstRoomTickAfter(context.NowMilliseconds);
        var tick = WiredFlashStates.StateUpdateMilliseconds;
        var (republish, relocate, effectEnd) = fast
            ? (firstTick, firstTick + tick, firstTick + 2 * tick)
            : (firstTick + 2 * tick, firstTick + 3 * tick, firstTick + 6 * tick);
        var release = () => { };

        // Nothing is applied unless the firing can hold its three scheduled steps; the effect starts with the first one.
        if (!wired.ScheduleOnRoomTick(context, republish, () =>
            {
                if (!user.IsAttachedTo(room)) {
                    return;
                }

                user.UpdateNeeded = true;
                var (landingX, landingY) = TeleportLanding(room, user, target);
                EffectFurni.Teleporting(room, user, landingX, landingY);

                // A normal teleport raises Walks On with the republish; the landing then raises only Walks Off.
                if (!fast) {
                    void RaiseWalkOn(RoomUser actor)
                    {
                        var (landingX, landingY) = TeleportLanding(room, actor, target);
                        var map = room.GetGameMap();
                        var left = map.GetCoordinatedItems(actor.Coordinate).Select(item => item.Id).ToHashSet();

                        wired.DispatchWalkTransition(actor, [],
                            map.GetCoordinatedItems(new(landingX, landingY)).Where(item => !left.Contains(item.Id)));
                    }

                    if (RoomOwnerScope.IsOwner(room)) {
                        RaiseWalkOn(user);
                    }
                    else {
                        room.GetGameMap().Navigation!.RunOwner(user, (actor, _) => RaiseWalkOn(actor));
                    }
                }

                // Bot Teleport fires Bot Reaches Furni with the republish, before the landing.
                if (user is { IsBot: true, IsPet: false }) {
                    var (x, y) = TeleportLanding(room, user, target);

                    foreach (var item in room.GetGameMap().GetCoordinatedItems(new(x, y))) {
                        wired.Dispatch(new(WiredEventKind.BotReachedFurni) { Actor = user, EventItem = item });
                    }
                }
            }, () => release())) {
            return Relocate();
        }

        var restore = WiredTemporaryEffects.For(room).Acquire(user, () => user.CurrentEffect, user.ApplyEffect, () => user.IsAttachedTo(room),
            fast ? FastTeleportEffectId : TeleportEffectId, effectAfterFreeze);
        release = restore;

        if (fast) {
            StopAfterCurrentStep(user);
        }

        if (!wired.ScheduleOnRoomTick(context, relocate, () =>
            {
                if (user.IsAttachedTo(room)) {
                    Relocate(raiseWalkOn: fast);
                }
            })) {
            restore();

            return Relocate();
        }

        // When the glow ends on a tick that also sends the avatar's status update, the status update goes first and the effect change follows it.
        if (!wired.ScheduleOnRoomTick(context, effectEnd, restore, restore, afterAvatarUpdates: true)) {
            restore();
        }

        return true;
    }

    // A teleport lands past users standing on the target, and onto furni nobody can stand on it does not land: the user lands on a free
    // tile next to it, trying north of the target first.
    private static readonly (int X, int Y)[] TeleportNeighbours = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    private static (int X, int Y) TeleportLanding(Room room, RoomUser user, Item target)
    {
        var map = room.GetGameMap();
        var (x, y) = (target.GetX, target.GetY);

        if (!map.ValidTile(x, y) || map.Model.SqState[x, y] != SquareState.Open || WiredRoomOperations.AvatarCanStand(map, x, y)) {
            return (x, y);
        }

        foreach (var (dx, dy) in TeleportNeighbours) {
            var (nx, ny) = (x + dx, y + dy);

            if (map.ValidTile(nx, ny) && map.Model.SqState[nx, ny] == SquareState.Open && WiredRoomOperations.AvatarCanStand(map, nx, ny)
                && !map.GetRoomUsers(new(nx, ny)).Any(other => !ReferenceEquals(other, user))) {
                return (nx, ny);
            }
        }

        return (x, y);
    }

    // The step in progress still lands; the walk ends there.
    private static void StopAfterCurrentStep(RoomUser user)
    {
        if (!user.IsWalking) {
            return;
        }

        if (user.SetStep) {
            user.MoveTo(user.SetX, user.SetY, MoveOrigin.Wired);
        }
        else {
            user.ClearMovement(true);
        }
    }
}
