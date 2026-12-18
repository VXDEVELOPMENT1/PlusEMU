using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Rooms.PathFinding;
using Xunit;

namespace Plus.Tests;

// A use turns the user to the vending machine. A user who already faces it gets no status update.
public partial class PlacedFurniRoomTests
{
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task AUseOfAVendingMachineUpdatesTheUserOnlyWhenTheUserTurns(bool faces, int statusUpdates)
    {
        var (clock, manager) = GridRoom();
        var vending = VendingMachine(148);
        var actor = ExecutorActor(2, 1);
        var towards = Rotation.Calculate(actor.X, actor.Y, vending.GetX, vending.GetY);
        actor.RotBody = actor.RotHead = faces ? towards : (towards + 4) % 8;
        clock.Ms += 130;
        RunRoom(manager, clock, clock.Ms + 600, period: 25);
        _client.Packets.Clear();
        var usedAt = clock.Ms;

        List<GridPass> log = [await UseVendingAt(clock, vending, _client)];
        log.AddRange(RunRoom(manager, clock, usedAt + 2500, period: 25));

        Assert.Equal(["state 1", "carry 1 148", "state 0"], VendingTimeline(log));
        Assert.Equal(statusUpdates, log.SelectMany(pass => pass.Packets).Count(packet => packet.Header == ServerPacketHeader.UserUpdateComposer));
        Assert.Equal((towards, towards), (actor.RotBody, actor.RotHead));
    }
}
