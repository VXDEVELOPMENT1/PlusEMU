using System.Drawing;
using System.Runtime.CompilerServices;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.AI;
using Plus.HabboHotel.Rooms.AI.Types;
using Plus.HabboHotel.Rooms.PathFinding;
using Xunit;

namespace Plus.Tests;

// Pet walks to Furni sends the pet with the saved name (any case) on a normal walk to one picked furni it can stand on.
public partial class ModernWiredRuntimeTests
{
    [Fact]
    public void ThePetMoveEditorOpensLikeHabbo()
    {
        Assert.True(WiredBoxRegistry.TryGet("wf_act_pet_move", out var descriptor));
        var native = WiredNativeEditorProjection.DefaultNative(descriptor);
        var metadata = WiredNativeEditorProjection.Metadata("wf_act_pet_move");

        Assert.Equal(77, descriptor.EditorCode);
        Assert.Empty(native.OwnedIntParams);
        Assert.Equal([100], native.FurniSourceTypes.ToArray());
        Assert.Equal([102], native.UserSourceTypes.ToArray());
        Assert.Equal([[0, 100, 200, 201]], metadata.FurniAllowed.Select(slot => slot.ToArray()).ToArray());
        Assert.Equal([[0, 102, 200, 201]], metadata.UsersAllowed.Select(slot => slot.ToArray()).ToArray());
        Assert.False(metadata.AllowWall);
        Assert.Equal($"ok ints=[] furni=[100] users=[102] text='{new string('r', 32)}'",
            WiredR102EditorSave.Show(WiredR102EditorSave.Save("wf_act_pet_move", [], text: new string('r', 32))));
    }

    [Fact]
    public void ThePetWithTheNameInAnyCaseWalksToThePickedFurni()
    {
        using var f = new TeleportFixture(actionName: "wf_act_pet_move", intParams: [100, 102], text: "rexy", heightmap: FollowRoom);
        PlaceTarget(f, walkable: true);
        var pet = AddPet(f, 9, "Rexy", 4, 4);
        var bot = AddNamedBot(f, 10, "Rexy", 4, 3);
        pet.Statusses["lay"] = "0.0";

        f.Fire();

        Assert.Equal(new Point(1, 1), WalkGoal(pet));
        Assert.False(pet.Statusses.ContainsKey("lay"));
        Assert.Null(WalkGoal(bot));
    }

    [Fact]
    public void AnEmptyNameMovesNoPet()
    {
        using var f = new TeleportFixture(actionName: "wf_act_pet_move", intParams: [100, 102], text: "", heightmap: FollowRoom);
        PlaceTarget(f, walkable: true);
        var pet = AddPet(f, 9, "Rexy", 4, 4);

        f.Fire();

        Assert.Null(WalkGoal(pet));
    }

    [Fact]
    public void ARiddenPetDoesNotMove()
    {
        using var f = new TeleportFixture(actionName: "wf_act_pet_move", intParams: [100, 102], text: "Rexy", heightmap: FollowRoom);
        PlaceTarget(f, walkable: true);
        var pet = AddPet(f, 9, "Rexy", 4, 4);
        pet.RidingHorse = true;

        f.Fire();

        Assert.Null(WalkGoal(pet));
    }

    [Fact]
    public void APetDoesNotMoveToAFurniItCannotStandOn()
    {
        using var f = new TeleportFixture(actionName: "wf_act_pet_move", intParams: [100, 102], text: "Rexy", heightmap: FollowRoom);
        PlaceTarget(f, walkable: false);
        var pet = AddPet(f, 9, "Rexy", 4, 4);
        pet.Statusses["lay"] = "0.0";

        f.Fire();

        Assert.Null(WalkGoal(pet));
        Assert.True(pet.Statusses.ContainsKey("lay"));
    }

    [Fact]
    public void APetDoesNotMoveToAFurniAnAvatarStandsOn()
    {
        using var f = new TeleportFixture(actionName: "wf_act_pet_move", intParams: [100, 102], text: "Rexy", heightmap: FollowRoom);
        PlaceTarget(f, walkable: true);
        var pet = AddPet(f, 9, "Rexy", 4, 4);
        f.AddPlayer(8, 1, 1);

        f.Fire();

        Assert.Null(WalkGoal(pet));
    }

    // The triggering user of a user trigger is no pet, so nobody moves.
    [Fact]
    public void TheTriggeringUserSourceMovesNoPetForAUserTrigger()
    {
        using var f = new TeleportFixture(actionName: "wf_act_pet_move", intParams: [100, 0], text: "Rexy", heightmap: FollowRoom);
        PlaceTarget(f, walkable: true);
        var pet = AddPet(f, 9, "Rexy", 4, 4);

        f.Fire();

        Assert.Null(WalkGoal(pet));
        Assert.Null(WalkGoal(f.User));
    }

    // The pet acts on its own again only once it is at the furni, and then after one to three seconds.
    [Fact]
    public void ThePetKeepsWalkingToTheFurniUntilItArrives()
    {
        using var f = new TeleportFixture(actionName: "wf_act_pet_move", intParams: [100, 102], text: "Rexy", heightmap: FollowRoom);
        PlaceTarget(f, walkable: true);
        var pet = AddPet(f, 9, "Rexy", 4, 4);
        f.Fire();
        var walk = pet.Movement.Commands.Read();
        pet.Movement.HasIntent = true;

        for (var tick = 0; tick < 10; tick++) {
            pet.BotAi!.OnTimerTick();
        }

        Assert.Same(walk, pet.Movement.Commands.Read());
        pet.Movement.HasIntent = false;

        for (var tick = 0; tick < 7; tick++) {
            pet.BotAi!.OnTimerTick();
        }

        Assert.NotSame(walk, pet.Movement.Commands.Read());
    }

    private static void PlaceTarget(TeleportFixture f, bool walkable)
    {
        f.Target.Definition.Walkable = walkable;
        f.Room.GetGameMap().AddToMap(f.Target);
        f.Room.GetGameMap().Navigation.Inputs.Attach(f.Target);
    }

    private static RoomUser AddPet(TeleportFixture f, int virtualId, string name, int x, int y)
    {
        using var ownerScope = RoomOwnerScope.Enter(f.Room);
        var pet = Bot(f.Room, virtualId);
        pet.BotData!.AiType = BotAiType.Pet;
        pet.PetData = (Pet)RuntimeHelpers.GetUninitializedObject(typeof(Pet));
        pet.PetData.Name = name;
        pet.PetData.VirtualId = virtualId;
        pet.PetData.Type = 99;
        pet.PetData.ExperienceLevels = [100];
        pet.BotAi = new PetBot(virtualId, new SilentPetLocale(), null!);
        pet.BotAi.Init(1, virtualId, f.Room.Id, pet, f.Room);
        pet.SetPos(x, y, 0);

        return pet;
    }

    private sealed class SilentPetLocale : Plus.HabboHotel.Rooms.Chat.Pets.Locale.IPetLocale
    {
        public void Init() { }
        public string[] GetValue(string key) => [];
    }
}
