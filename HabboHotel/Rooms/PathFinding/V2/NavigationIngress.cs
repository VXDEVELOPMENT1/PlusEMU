using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Interactor;

namespace Plus.HabboHotel.Rooms.PathFinding;

public sealed partial class RoomNavigation
{
    private readonly RoomCommandQueue _commands = new();
    private V2MovementEngine? _executor;
    private HorseMountService? _mounts;
    internal HorseMountService Mounts => _mounts ??= new(_room, this, Executor.Context);
    internal void TickMounts() => _mounts?.TickPending();
    public void Move(RoomUser actor, int x, int y, MoveOrigin origin, MoveFlags flags = MoveFlags.None,
        ApproachDescriptor? approach = null)
    {
        if (actor.Movement.State == NavState.Removing) {
            return;
        }

        var state = actor.Movement;
        state.Commands.Publish(new(state.NextSequence(), x, y, origin, flags, approach));
    }

    // Safe off the room task: only the item's published record and state generation are read; the
    // approach surface is bound by the owner at intake.
    internal ApproachDescriptor? DescribeApproach(Item item, int actionKind)
        => Inputs.Read(item.Id) is { Removed: false } record
            ? new(item.Id, record.Version, ApproachDescriptor.Unresolved, actionKind, item.StateGeneration) : null;

    /// <summary>Whether the actor can walk to the tile now. Run as the room owner.</summary>
    internal bool HasRoute(RoomUser actor, int x, int y)
    {
        ApplyDirty();

        return Executor.Context.HasRoute(actor, x, y);
    }

    internal void ItemStateChanged(Item item)
    {
        if (_executor?.Context.Approaches is { } approaches && approaches.Targets(item.Id)
            && item.Interactor is not IApproachInteractor { KeepsUseOnStateChange: true }) {
            approaches.CancelItem(item.Id);
        }
    }

    /// <summary>
    /// Lets the announced step finish and ends the walk there, dropping any approach it was on. Run as the actor's owner.
    /// Returns false when no step is pending.
    /// </summary>
    internal bool StopAfterStep(RoomUser actor)
    {
        var state = actor.Movement;

        if (!actor.SetStep || state.PendingCount <= 0) {
            return false;
        }

        _executor?.Context.Approaches.Cancel(actor);
        state.StopAfterPending = true;
        state.Route.Count = Math.Min(state.Route.Count, state.Cursor + state.PendingCount);

        return true;
    }

    public void InteractionStep(RoomUser actor, int x, int y)
    {
        Move(actor, x, y, MoveOrigin.Interaction);
    }

    public void RunOwner(RoomUser actor, Action<RoomUser, long> action)
        => Post(new(RoomCommandKind.ActorAction, actor, actor.Movement.LifetimeId,
            CommandSequence: actor.Movement.Commands.Read()?.Sequence ?? 0, Action: action));
    public void CancelThrough(RoomUser actor, long sequence)
        => Post(new(RoomCommandKind.Cancel, actor, actor.Movement.LifetimeId, CommandSequence: sequence));
    public void ForcePlaceThrough(RoomUser actor, int x, int y, double z, ForceResolution resolution, long sequence)
        => Post(new(RoomCommandKind.ForcePlace, actor, actor.Movement.LifetimeId, x, y, z, resolution, sequence));
    public void Shutdown()
    {

        lock (_room.NavigationSync) {
            var manager = _room.GetRoomUserManager();

            if (manager == null) {
                return;
            }

            using var owner = RoomOwnerScope.Enter(_room);

            foreach (var actor in manager.GetUserList()) {
                Remove(actor);
            }

            DrainCommands();
            Executor.Context.Approaches.Clear();
        }
    }
    public void Admit(RoomUser actor) => Post(new(RoomCommandKind.Admit, actor, actor.Movement.LifetimeId));
    public void Cancel(RoomUser actor) => Post(new(RoomCommandKind.Cancel, actor, actor.Movement.LifetimeId, CommandSequence: actor.Movement.Commands.Read()?.Sequence ?? 0));
    public void ForcePlace(RoomUser actor, int x, int y, double z, ForceResolution resolution)
        => Post(new(RoomCommandKind.ForcePlace, actor, actor.Movement.LifetimeId, x, y, z, resolution, actor.Movement.Commands.Read()?.Sequence ?? 0));
    public void Remove(RoomUser actor)
    {
        if (actor.Movement.State == NavState.Removing) {
            return;
        }

        actor.Movement.State = NavState.Removing;
        Post(new(RoomCommandKind.Remove, actor, actor.Movement.LifetimeId));
    }

    private void Post(RoomCommand command)
    {
        if (RoomOwnerScope.IsOwner(_room)) {
            Executor.Handle(command);
        }
        else {
            _commands.Enqueue(command);
        }
    }
    private IGateOccupancy? _gateOccupancy;
    internal IGateOccupancy GateOccupancy => _gateOccupancy ??= new ExecutorGateOccupancy(Grid, Executor.Claims);
    internal V2MovementEngine Executor => _executor ??= new(_room, this, _database, _rewards, _access);
    public void DrainCommands()
    {
        _commands.Drain(Executor.Handle);
    }
    public void RefreshPostures()
    {
        if (RoomOwnerScope.IsOwner(_room)) {
            ApplyDirty();
            Executor.RefreshPostures();
        }
    }
    /// <summary>The walking actors whose announced step now lands at another height, with that height in their mv status. Run as the room owner.</summary>
    internal RoomUser[] RefreshStepHeights(IReadOnlyCollection<RoomUser> actors)
    {
        if (actors.Count == 0 || !RoomOwnerScope.IsOwner(_room)) {
            return [];
        }

        ApplyDirty();

        return [.. actors.Where(Executor.RefreshStepHeight)];
    }
    public void CycleUsers() => Executor.Tick();
}
