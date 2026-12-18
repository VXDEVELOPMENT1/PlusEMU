using System.Collections.Concurrent;
using System.Reflection;
using Plus.Communication.Flash;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

// A busy vending machine still serves: a user next to it who uses it gets the hand item 1250 ms after the use, and a user who walks up gets it
// 1250 ms after arriving. Such a use does not change the state and does not move the running cycle.
public partial class PlacedFurniRoomTests
{
    private const int VendingGuestId = 8;

    [Fact]
    public async Task AUserWhoUsesABusyVendingMachineAgainGetsASecondHandItem()
    {
        var (clock, manager) = GridRoom();
        var vending = VendingMachine(148);
        var actor = ExecutorActor(2, 1);
        clock.Ms += 130;
        var usedAt = clock.Ms;

        List<GridPass> log = [await UseVendingAt(clock, vending, _client)];
        log.AddRange(RunRoom(manager, clock, usedAt + 500, period: 25));
        var againAt = clock.Ms;
        log.Add(await UseVendingAt(clock, vending, _client));
        log.AddRange(RunRoom(manager, clock, againAt + 2500, period: 25));

        Assert.Equal(["state 1", "carry 1 148", "state 0", "carry 1 148"], VendingTimeline(log));
        var carries = CarryTimes(log, actor);
        Assert.Equal(2, carries.Length);
        Assert.InRange(carries[0] - usedAt, 1250, 1299);
        Assert.InRange(carries[1] - againAt, 1250, 1299);
        Assert.InRange(ResetTime(log) - usedAt, 1500, 1549);
        Assert.Equal(148, actor.CarryItemId);
    }

    [Fact]
    public async Task ASecondUserNextToABusyVendingMachineGetsTheHandItemToo()
    {
        var (clock, manager) = GridRoom();
        var vending = VendingMachine(148);
        var actor = ExecutorActor(2, 1);
        var (guest, guestClient) = VendingGuest(1, 1);
        clock.Ms += 130;
        var usedAt = clock.Ms;

        List<GridPass> log = [await UseVendingAt(clock, vending, _client)];
        log.AddRange(RunRoom(manager, clock, usedAt + 400, period: 25));
        var guestUsedAt = clock.Ms;
        log.Add(await UseVendingAt(clock, vending, guestClient));
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 2500, period: 25));

        Assert.Equal(["state 1", "carry 1 148", "state 0", "carry 2 148"], VendingTimeline(log));
        Assert.InRange(Assert.Single(CarryTimes(log, actor)) - usedAt, 1250, 1299);
        Assert.InRange(Assert.Single(CarryTimes(log, guest)) - guestUsedAt, 1250, 1299);
        Assert.InRange(ResetTime(log) - usedAt, 1500, 1549);
        Assert.Equal(148, guest.CarryItemId);
        Assert.Equal((1, 1), (guest.X, guest.Y));
    }

    [Fact]
    public async Task AUserWhoWalksUpToABusyVendingMachineGetsTheHandItemAfterArriving()
    {
        var (clock, manager) = GridRoom();
        var vending = VendingMachine(148);
        Assert.True(_room.GetRoomItemHandler().SetFloorItem(null!, vending, 2, 0, 4, false, false, false));
        var actor = ExecutorActor(3, 1);
        var (guest, guestClient) = VendingGuest(1, 2);
        clock.Ms += 130;
        var usedAt = clock.Ms;

        List<GridPass> log = [await UseVendingAt(clock, vending, _client)];
        log.AddRange(RunRoom(manager, clock, usedAt + 200, period: 25));
        var guestUsedAt = clock.Ms;
        log.Add(await UseVendingAt(clock, vending, guestClient));
        log.AddRange(RunRoom(manager, clock, guestUsedAt + 3000, period: 25));

        var arrival = log.First(pass => pass.At >= guestUsedAt && UserTile(pass, guest) is { } tile
            && Gamemap.TilesTouching(tile.X, tile.Y, vending.GetX, vending.GetY));
        Assert.True(arrival.At - usedAt < 1500);
        Assert.Equal(["state 1", "carry 1 148", "state 0", "carry 2 148"], VendingTimeline(log));
        Assert.InRange(Assert.Single(CarryTimes(log, actor)) - usedAt, 1250, 1299);
        Assert.InRange(Assert.Single(CarryTimes(log, guest)) - arrival.At, 1250, 1299);
        Assert.InRange(ResetTime(log) - usedAt, 1500, 1549);
        Assert.True(Gamemap.TilesTouching(guest.X, guest.Y, vending.GetX, vending.GetY));
        Assert.Equal(148, guest.CarryItemId);
    }

    // A use while busy leaves a hand-over due after the reset; a use after the reset starts a new cycle without dropping it.
    [Fact]
    public async Task AUseOfAVendingMachineAfterItsResetStartsAFullCycleAgain()
    {
        var (clock, manager) = GridRoom();
        var vending = VendingMachine(148);
        var actor = ExecutorActor(2, 1);
        clock.Ms += 130;
        var usedAt = clock.Ms;

        List<GridPass> log = [await UseVendingAt(clock, vending, _client)];
        log.AddRange(RunRoom(manager, clock, usedAt + 1350, period: 25));
        var busyAt = clock.Ms;
        log.Add(await UseVendingAt(clock, vending, _client));
        log.AddRange(RunRoom(manager, clock, usedAt + 1600, period: 25));
        var againAt = clock.Ms;
        log.Add(await UseVendingAt(clock, vending, _client));
        log.AddRange(RunRoom(manager, clock, againAt + 2500, period: 25));

        Assert.Equal(["state 1", "carry 1 148", "state 0", "state 1", "carry 1 148", "carry 1 148", "state 0"], VendingTimeline(log));
        var carries = CarryTimes(log, actor);
        Assert.Equal(3, carries.Length);
        Assert.InRange(carries[0] - usedAt, 1250, 1299);
        Assert.InRange(carries[1] - busyAt, 1250, 1299);
        Assert.InRange(carries[2] - againAt, 1250, 1299);
        var resets = log.Where(pass => VendingStates(pass.Packets).Contains("0")).Select(pass => pass.At).ToArray();
        Assert.Equal(2, resets.Length);
        Assert.InRange(resets[0] - usedAt, 1500, 1549);
        Assert.InRange(resets[1] - againAt, 1500, 1549);
        Assert.Equal("0", vending.LegacyDataString);
        Assert.Equal(0, vending.InteractingUser);
    }

    // Uses the machine as the client at the current time and keeps what the room got as a pass at that time.
    private async Task<GridPass> UseVendingAt(GridClock clock, Item vending, TestClient client)
    {
        _client.Packets.Clear();
        await UseVending(vending, client);

        return new(clock.Ms, false, [.. _client.Packets]);
    }

    private (RoomUser User, TestClient Client) VendingGuest(int x, int y)
    {
        var client = new TestClient();
        client.SetHabbo(new Habbo { Id = VendingGuestId, Username = "guest", CurrentRoom = _room, Access = UserAccess.Empty });
        client.GetHabbo().Effects = new Plus.HabboHotel.Users.Effects.EffectsComponent(new FixedTimeProvider(FixedTimeProvider.Epoch));
        client.GetHabbo().HabboStats = new(0, 0, 0, 0, 0, 0, 0, 0, 0, "");
        var guest = new RoomUser(VendingGuestId, RoomId, 2, _room, client, TestChatEmotions.Unused, new TestRewardProgress()) { X = x, Y = y };
        var users = (ConcurrentDictionary<int, RoomUser>)typeof(RoomUserManager).GetField("_users", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(_room.GetRoomUserManager())!;
        users.TryAdd(2, guest);
        guest.InternalRoomId = guest.VirtualId;
        guest.UserId = VendingGuestId;
        _room.GetGameMap().Navigation!.Admit(guest);
        ExecutorTick();

        return (guest, client);
    }

    // The vending states and hand items in the order the room got them, as "state 1" and "carry <virtual id> <hand item>".
    private static string[] VendingTimeline(IEnumerable<GridPass> log) => [.. log.SelectMany(pass => pass.Packets).SelectMany(packet =>
        packet.Header == ServerPacketHeader.CarryObjectComposer ? [CarryText(packet.Body)]
        : VendingStates([packet]).Select(state => "state " + state))];

    private static string CarryText(byte[] body)
    {
        var input = new FlashIncomingPacket { Buffer = body };

        return $"carry {input.ReadInt()} {input.ReadInt()}";
    }

    private static long[] CarryTimes(IEnumerable<GridPass> log, RoomUser user) => [.. log.SelectMany(pass => pass.Packets
        .Where(packet => packet.Header == ServerPacketHeader.CarryObjectComposer && CarryText(packet.Body).StartsWith($"carry {user.VirtualId} ", StringComparison.Ordinal))
        .Select(_ => pass.At))];

    private static long ResetTime(IEnumerable<GridPass> log) => Assert.Single(log, pass => VendingStates(pass.Packets).Contains("0")).At;

    private static (int X, int Y)? UserTile(GridPass pass, RoomUser user)
    {
        foreach (var packet in pass.Packets.Where(packet => packet.Header == ServerPacketHeader.UserUpdateComposer)) {
            var body = new FlashIncomingPacket { Buffer = packet.Body };

            for (var count = body.ReadInt(); count > 0; count--) {
                var id = body.ReadInt();
                var x = body.ReadInt();
                var y = body.ReadInt();
                body.ReadString();
                body.ReadInt();
                body.ReadInt();
                body.ReadInt();
                body.ReadString();
                body.ReadInt();

                if (id == user.VirtualId) {
                    return (x, y);
                }
            }
        }

        return null;
    }
}
