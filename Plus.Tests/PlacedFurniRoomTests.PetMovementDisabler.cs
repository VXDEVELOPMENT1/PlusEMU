using System.Reflection;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Rooms.AI.Types;
using Xunit;

namespace Plus.Tests;

// While a Pet Movement Disabler is on, pets stop walking around by themselves.
public partial class PlacedFurniRoomTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void APetWalksAroundByItselfOnlyWhileThePetMovementDisablerIsOff(bool on, bool walks)
    {
        PlaceConfiguration(80, InteractionType.PetMovementDisabler, on);
        var petUser = PetUser(CommandPet(0, 0, 100));
        var ai = CommandBot(petUser, -1);
        typeof(PetBot).GetField("_actionTimer", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(ai, 0);

        ai.OnTimerTick();

        Assert.Equal(walks, WalkTarget(petUser) != null);
    }
}
