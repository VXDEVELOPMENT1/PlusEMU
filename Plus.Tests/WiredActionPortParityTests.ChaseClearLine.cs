using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired.Runtime;
using Xunit;

namespace Plus.Tests;

public sealed partial class WiredActionPortParityTests
{
    // A furni the mover cannot stand on hides the user, also one users can walk on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChaseWalksAtRandomWhenAFurniNextToTheMoverHidesTheUser(bool walkable)
    {
        var (room, map, items) = World();
        var mover = Floor(1, 1, 2);
        Place(map, items, mover);
        var blocker = Floor(2, 2, 2);
        blocker.Definition.Walkable = walkable;
        Place(map, items, blocker);
        var user = Avatar(room, 1, 4, 2);
        var events = new List<WiredRuntimeEvent>();
        var action = Box(room, "wf_act_chase", [100], [mover.Id], events.Add);

        Assert.True(action.Execute(Context(room, [mover], [user])));
        Assert.Contains((mover.GetX, mover.GetY), new[] { (1, 1), (1, 3), (0, 2) });
        Assert.Empty(events);
    }

    [Fact]
    public void ChaseDoesNotFollowAUserHiddenByAFurniNextToTheUser()
    {
        var landings = new HashSet<(int X, int Y)>();

        for (var trial = 0; trial < 40; trial++) {
            var (room, map, items) = World();
            var mover = Floor(1, 1, 2);
            Place(map, items, mover);
            Place(map, items, Floor(2, 3, 2));
            var user = Avatar(room, 1, 4, 2);
            var action = Box(room, "wf_act_chase", [100], [mover.Id]);

            Assert.True(action.Execute(Context(room, [mover], [user])));
            landings.Add((mover.GetX, mover.GetY));
        }

        Assert.Subset(new HashSet<(int X, int Y)> { (2, 2), (1, 1), (1, 3), (0, 2) }, landings);
        Assert.Contains(landings, landing => landing != (2, 2));
    }

    [Fact]
    public void ChaseFollowsASecondUserInClearLineWhenTheNearestUserIsHidden()
    {
        var (room, map, items) = World();
        var mover = Floor(1, 2, 3);
        Place(map, items, mover);
        Place(map, items, Floor(2, 2, 2));
        var hidden = Avatar(room, 1, 2, 1);
        var clear = Avatar(room, 2, 5, 3);
        var action = Box(room, "wf_act_chase", [100], [mover.Id]);

        Assert.True(action.Execute(Context(room, [mover], [hidden, clear])));
        Assert.Equal((3, 3), (mover.GetX, mover.GetY));
    }

    // A roller and a stackable furni do not hide the user: the chase steps onto them.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChaseStepsOntoARollerOrAStackableFurniBetweenItAndTheUser(bool roller)
    {
        var (room, map, items) = World();
        var mover = Floor(1, 1, 2);
        Place(map, items, mover);
        var between = Floor(2, 2, 2);
        between.Definition.Stackable = true;
        between.Definition.Height = roller ? 0.5 : 1;
        between.Definition.InteractionType = roller ? InteractionType.Roller : InteractionType.None;
        Place(map, items, between);
        var user = Avatar(room, 1, 4, 2);
        var action = Box(room, "wf_act_chase", [100], [mover.Id]);

        Assert.True(action.Execute(Context(room, [mover], [user])));
        Assert.Equal((2, 2, between.Definition.Height), (mover.GetX, mover.GetY, mover.GetZ));
    }

    [Fact]
    public void FleeStillStepsStraightAwayFromAUserBehindAFurni()
    {
        var (room, map, items) = World();
        var mover = Floor(1, 2, 2);
        Place(map, items, mover);
        Place(map, items, Floor(2, 3, 2));
        var user = Avatar(room, 1, 5, 2);
        var action = Box(room, "wf_act_flee", [100], [mover.Id]);

        Assert.True(action.Execute(Context(room, [mover], [user])));
        Assert.Equal((1, 2), (mover.GetX, mover.GetY));
    }
}
