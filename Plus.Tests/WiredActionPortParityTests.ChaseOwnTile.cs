using System.Collections.Concurrent;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Rooms;
using Xunit;

namespace Plus.Tests;

public sealed partial class WiredActionPortParityTests
{
    // A user on a walkable mover's own tile does not hold a chase.
    [Fact]
    public void ChaseStepsAtRandomWhenTheOnlyUserStandsOnTheMover()
    {
        var (room, map, items) = World();
        var mover = WalkableMover(map, items, 2, 2);
        var rider = Avatar(room, 1, 2, 2);
        var events = new List<WiredRuntimeEvent>();
        var action = Box(room, "wf_act_chase", [100], [mover.Id], events.Add);

        Assert.True(action.Execute(Context(room, [mover], [rider])));
        Assert.Contains((mover.GetX, mover.GetY), new[] { (1, 2), (3, 2), (2, 1), (2, 3) });
        Assert.Empty(events);
    }

    [Fact]
    public void ChaseFollowsAnotherUserWhenAUserStandsOnTheMover()
    {
        var (room, map, items) = World();
        var mover = WalkableMover(map, items, 2, 2);
        var rider = Avatar(room, 1, 2, 2);
        var other = Avatar(room, 2, 5, 2);
        var events = new List<WiredRuntimeEvent>();
        var action = Box(room, "wf_act_chase", [100], [mover.Id], events.Add);

        Assert.True(action.Execute(Context(room, [mover], [rider, other])));
        Assert.Equal((3, 2), (mover.GetX, mover.GetY));
        Assert.Empty(events);
    }

    [Fact]
    public void ChaseStaysNextToAnotherUserWhenAUserStandsOnTheMover()
    {
        var (room, map, items) = World();
        var mover = WalkableMover(map, items, 2, 2);
        var rider = Avatar(room, 1, 2, 2);
        var other = Avatar(room, 2, 3, 2);
        var events = new List<WiredRuntimeEvent>();
        var action = Box(room, "wf_act_chase", [100], [mover.Id], events.Add);

        Assert.True(action.Execute(Context(room, [mover], [rider, other])));
        Assert.Equal((2, 2), (mover.GetX, mover.GetY));
        var collision = Assert.Single(events);
        Assert.Equal((WiredEventKind.Collision, other.VirtualId), (collision.Kind, collision.Actor?.VirtualId));
    }

    [Fact]
    public void ChaseIgnoresAUserOnAnyTileOfABiggerMover()
    {
        var (room, map, items) = World();
        var mover = WalkableMover(map, items, 2, 2, length: 2);
        var rider = Avatar(room, 1, 2, 3);
        var events = new List<WiredRuntimeEvent>();
        var action = Box(room, "wf_act_chase", [100], [mover.Id], events.Add);

        Assert.True(action.Execute(Context(room, [mover], [rider])));
        Assert.NotEqual((2, 2), (mover.GetX, mover.GetY));
        Assert.Empty(events);
    }

    [Fact]
    public void FleeStillCollidesWithAUserOnTheMover()
    {
        var (room, map, items) = World();
        var mover = WalkableMover(map, items, 2, 2);
        var rider = Avatar(room, 1, 2, 2);
        var events = new List<WiredRuntimeEvent>();
        var action = Box(room, "wf_act_flee", [100], [mover.Id], events.Add);

        Assert.True(action.Execute(Context(room, [mover], [rider])));
        Assert.Equal((2, 2), (mover.GetX, mover.GetY));
        var collision = Assert.Single(events);
        Assert.Equal((WiredEventKind.Collision, rider.VirtualId), (collision.Kind, collision.Actor?.VirtualId));
    }

    private static Item WalkableMover(Gamemap map, ConcurrentDictionary<uint, Item> items, int x, int y, int length = 1)
    {
        var mover = Floor(1, x, y);
        mover.Definition.Walkable = true;
        mover.Definition.Length = length;
        Place(map, items, mover);

        return mover;
    }
}
