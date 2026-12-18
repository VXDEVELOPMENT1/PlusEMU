using Plus.Communication.Packets.Incoming.Rooms.Engine;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms;
using Xunit;

namespace Plus.Tests;

// A use of a vending machine from further away walks the user up to it and then uses it on arrival, whatever the machine did during the
// walk: an idle machine starts a full cycle, a busy machine gives only the hand item 1250 ms after arriving.
// The user walks to the front tile, or to the free neighbour tile nearest to the user when the front tile is taken.
public partial class PlacedFurniRoomTests
{
    [Fact]
    public async Task AUserWhoWalksToABusyVendingMachineAndArrivesAfterItsResetStartsAFullCycle()
    {
        var (clock, manager) = GridRoom();
        var vending = FrontVendingMachine();
        var actor = ExecutorActor(3, 0);
        var (guest, guestClient) = VendingGuest(0, 3);
        clock.Ms += 130;
        var usedAt = clock.Ms;

        List<GridPass> log = [await UseVendingAt(clock, vending, _client)];
        log.AddRange(RunRoom(manager, clock, usedAt + 800, period: 25));
        var guestUsedAt = clock.Ms;
        log.Add(await UseVendingFromAfar(clock, vending, guestClient));
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 4000, period: 25));

        var arrival = Arrival(log, guest, vending, guestUsedAt);
        Assert.True(arrival.At - usedAt >= 1500);
        Assert.Equal(["state 1", "carry 1 148", "state 0", "state 1", "carry 2 148", "state 0"], VendingTimeline(log));
        var starts = log.Where(pass => VendingStates(pass.Packets).Contains("1")).Select(pass => pass.At).ToArray();
        Assert.Equal([usedAt, arrival.At], starts);
        Assert.InRange(Assert.Single(CarryTimes(log, actor)) - usedAt, 1250, 1299);
        Assert.InRange(Assert.Single(CarryTimes(log, guest)) - arrival.At, 1250, 1299);
        var resets = log.Where(pass => VendingStates(pass.Packets).Contains("0")).Select(pass => pass.At).ToArray();
        Assert.Equal(2, resets.Length);
        Assert.InRange(resets[0] - usedAt, 1500, 1549);
        Assert.InRange(resets[1] - arrival.At, 1500, 1549);
        Assert.Equal(vending.SquareInFront, guest.Coordinate);
        Assert.Equal(148, guest.CarryItemId);
        Assert.Equal("0", vending.LegacyDataString);
        Assert.Equal(0, vending.InteractingUser);
    }

    [Fact]
    public async Task AUserWhoWalksToAnIdleVendingMachineThatAnotherUserStartsGetsTheHandItemAfterArriving()
    {
        var (clock, manager) = GridRoom();
        var vending = FrontVendingMachine();
        var actor = ExecutorActor(3, 0);
        var (guest, guestClient) = VendingGuest(0, 3);
        clock.Ms += 130;
        var guestUsedAt = clock.Ms;

        List<GridPass> log = [await UseVendingFromAfar(clock, vending, guestClient)];
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 200, period: 25));
        var usedAt = clock.Ms;
        log.Add(await UseVendingAt(clock, vending, _client));
        log.AddRange(RunRoom(manager, clock, usedAt + 3500, period: 25));

        var arrival = Arrival(log, guest, vending, guestUsedAt);
        Assert.True(arrival.At - usedAt < 1500);
        Assert.Equal(["state 1", "carry 1 148", "state 0", "carry 2 148"], VendingTimeline(log));
        Assert.InRange(Assert.Single(CarryTimes(log, actor)) - usedAt, 1250, 1299);
        Assert.InRange(Assert.Single(CarryTimes(log, guest)) - arrival.At, 1250, 1299);
        Assert.InRange(ResetTime(log) - usedAt, 1500, 1549);
        Assert.Equal(vending.SquareInFront, guest.Coordinate);
        Assert.Equal(148, guest.CarryItemId);
    }

    [Fact]
    public async Task AUserWhoUsesAnIdleVendingMachineWhoseFrontTileIsTakenWalksToAFreeNeighbourTileAndStartsAFullCycle()
    {
        var (clock, manager) = GridRoom();
        var vending = FrontVendingMachine();
        var actor = ExecutorActor(2, 1);
        var (guest, guestClient) = VendingGuest(0, 3);
        clock.Ms += 130;
        var guestUsedAt = clock.Ms;

        List<GridPass> log = [await UseVendingFromAfar(clock, vending, guestClient)];
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 3500, period: 25));

        var arrival = Arrival(log, guest, vending, guestUsedAt);
        Assert.Equal((1, 1), UserTile(arrival, guest));
        Assert.Equal(["state 1", "carry 2 148", "state 0"], VendingTimeline(log));
        Assert.Equal(arrival.At, log.Single(pass => VendingStates(pass.Packets).Contains("1")).At);
        Assert.InRange(Assert.Single(CarryTimes(log, guest)) - arrival.At, 1250, 1299);
        Assert.InRange(ResetTime(log) - arrival.At, 1500, 1549);
        Assert.Equal((1, 1), (guest.X, guest.Y));
        Assert.Equal((2, 1), (actor.X, actor.Y));
        Assert.Equal(148, guest.CarryItemId);
    }

    [Fact]
    public async Task AUserWhoUsesABusyVendingMachineWhoseFrontTileIsTakenWalksToAFreeNeighbourTileAndGetsTheHandItem()
    {
        var (clock, manager) = GridRoom();
        var vending = FrontVendingMachine();
        var actor = ExecutorActor(2, 1);
        var (guest, guestClient) = VendingGuest(0, 3);
        clock.Ms += 130;
        var usedAt = clock.Ms;

        List<GridPass> log = [await UseVendingAt(clock, vending, _client)];
        log.AddRange(RunRoom(manager, clock, usedAt + 200, period: 25));
        var guestUsedAt = clock.Ms;
        log.Add(await UseVendingFromAfar(clock, vending, guestClient));
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 3500, period: 25));

        var arrival = Arrival(log, guest, vending, guestUsedAt);
        Assert.Equal((1, 1), UserTile(arrival, guest));
        Assert.True(arrival.At - usedAt < 1500);
        Assert.Equal(["state 1", "carry 1 148", "state 0", "carry 2 148"], VendingTimeline(log));
        Assert.InRange(Assert.Single(CarryTimes(log, actor)) - usedAt, 1250, 1299);
        Assert.InRange(Assert.Single(CarryTimes(log, guest)) - arrival.At, 1250, 1299);
        Assert.InRange(ResetTime(log) - usedAt, 1500, 1549);
        Assert.Equal(148, guest.CarryItemId);
    }

    [Fact]
    public async Task AUserWhoWalksToAVendingMachineThatIsPickedUpDuringTheWalkGetsNothing()
    {
        var (clock, manager) = GridRoom();
        var vending = FrontVendingMachine();
        ExecutorActor(3, 3);
        var (guest, guestClient) = VendingGuest(0, 3);
        clock.Ms += 130;
        var guestUsedAt = clock.Ms;

        List<GridPass> log = [await UseVendingFromAfar(clock, vending, guestClient)];
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 200, period: 25));
        _room.GetRoomItemHandler().RemoveFurniture(_client, vending.Id);
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 3500, period: 25));

        Assert.Empty(VendingTimeline(log));
        Assert.Empty(CarryTimes(log, guest));
        Assert.Equal(0, guest.CarryItemId);
        Assert.True(guest.CanWalk);
    }

    [Fact]
    public async Task AUserWhoWalksToAVendingMachineThatIsMovedDuringTheWalkGetsNothing()
    {
        var (clock, manager) = GridRoom();
        var vending = FrontVendingMachine();
        ExecutorActor(3, 3);
        var (guest, guestClient) = VendingGuest(0, 3);
        clock.Ms += 130;
        var guestUsedAt = clock.Ms;

        List<GridPass> log = [await UseVendingFromAfar(clock, vending, guestClient)];
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 200, period: 25));
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(_client, vending, 3, 0, 4, false, false, true));
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 3500, period: 25));

        Assert.Empty(VendingTimeline(log));
        Assert.Empty(CarryTimes(log, guest));
        Assert.Equal(0, guest.CarryItemId);
        Assert.Equal("0", vending.LegacyDataString);
        Assert.Equal(0, vending.InteractingUser);
    }

    // A machine at (2, 0) that faces (2, 1).
    private Item FrontVendingMachine()
    {
        var vending = VendingMachine(148);
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, vending, 2, 0, 4, false, false, false));
        Assert.Equal((2, 1), (vending.SquareInFront.X, vending.SquareInFront.Y));

        return vending;
    }

    // Uses the machine from a tile that does not touch it, so the use only starts the walk.
    private async Task<GridPass> UseVendingFromAfar(GridClock clock, Item vending, TestClient client)
    {
        _client.Packets.Clear();
        var use = new UseFurnitureEvent(new FurnitureUseService(new FurnitureUseStore(_database), Proxy<IQuestManager>((_, _) => null)));
        await use.Parse(_room, client, ClientPacket((int)vending.Id, 0));

        return new(clock.Ms, false, [.. _client.Packets]);
    }

    private static GridPass Arrival(IEnumerable<GridPass> log, RoomUser user, Item vending, long usedAt)
        => log.First(pass => pass.At >= usedAt && UserTile(pass, user) is { } tile && Gamemap.TilesTouching(tile.X, tile.Y, vending.GetX, vending.GetY));
}
