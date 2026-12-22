using System.Collections.Immutable;
using Microsoft.Extensions.Logging.Abstractions;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.HabboHotel.Items.Wired.Cinematic;
using Plus.HabboHotel.Items.Wired.Configuration;
using Xunit;

namespace Plus.Tests;

// The cinematic boxes, the user effect boxes and Play Trax Sound: Habbo's codes, the editor shape the client reads, the save checks
// with Habbo's error keys, the Trax sample ids and the new packets.
public sealed class CinematicWiredEditorTests
{
    public static TheoryData<string, WiredBoxCategory, int> Codes => new()
    {
        { "wf_act_cine_stop_camera", WiredBoxCategory.Action, 70 },
        { "wf_act_cine_camera_shake", WiredBoxCategory.Action, 71 },
        { "wf_act_cine_move_camera", WiredBoxCategory.Action, 72 },
        { "wf_act_cine_follow_object", WiredBoxCategory.Action, 73 },
        { "wf_act_cine_zoom_camera", WiredBoxCategory.Action, 74 },
        { "wf_act_cine_camera_fx", WiredBoxCategory.Action, 75 },
        { "wf_act_cine_control_camera", WiredBoxCategory.Action, 76 },
        { "wf_act_user_walk_to_furni", WiredBoxCategory.Action, 78 },
        { "wf_act_cine_darkness", WiredBoxCategory.Action, 79 },
        { "wf_act_cine_speech", WiredBoxCategory.Action, 80 },
        { "wf_act_play_trax_sound", WiredBoxCategory.Action, 85 },
        { "wf_act_cine_close_speech", WiredBoxCategory.Action, 86 },
        { "wf_cnd_cine_camera_controlled", WiredBoxCategory.Condition, 48 },
        { "wf_cnd_cine_no_camera_control", WiredBoxCategory.Condition, 51 },
        { "wf_trg_cine_skip_camera", WiredBoxCategory.Trigger, 34 }
    };

    [Theory]
    [MemberData(nameof(Codes))]
    public void EachBoxUsesItsHabboCode(string name, WiredBoxCategory category, int code)
    {
        Assert.True(WiredBoxRegistry.TryGet(name, out var descriptor), name);
        Assert.Equal((category, code), (descriptor.Category, descriptor.EditorCode));
        Assert.True(WiredNativeEditorProjection.Supports(name));
    }

    // Owned ints, furni source slots, user source slots and variable slots of a fresh box.
    public static TheoryData<string, int[], int[], int[], int> Shapes => new()
    {
        { "wf_act_cine_control_camera", [0, 0, 0, 200, 800, 0, 1, 0, 0, 0], [], [0], 0 },
        { "wf_act_cine_stop_camera", [800, 1], [], [0], 0 },
        { "wf_act_cine_camera_shake", [1000, 8], [], [0], 0 },
        { "wf_act_cine_move_camera", [800, 1, 0], [100], [0, 0], 0 },
        { "wf_act_cine_follow_object", [0], [100], [0, 0], 0 },
        { "wf_act_cine_zoom_camera", [800, 200], [], [0], 0 },
        { "wf_act_cine_camera_fx", [0, 1000, 50, 0], [], [0], 0 },
        { "wf_act_cine_darkness", [0, 0, 90, -20, 0, 6, -20, 3, 2, 0, 1], [0, 0, 100], [0, 0, 0, 0], 2 },
        { "wf_act_cine_speech", [1, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 3], [100, 0], [0, 0, 0], 2 },
        { "wf_act_cine_close_speech", [1], [100], [0, 0], 0 },
        { "wf_act_user_walk_to_furni", [], [100], [0], 0 },
        { "wf_act_play_trax_sound", [80, 0, 1, -20, 0, 0], [100, 0], [0, 0], 1 },
        { "wf_cnd_cine_camera_controlled", [], [], [0], 0 },
        { "wf_cnd_cine_no_camera_control", [], [], [0], 0 },
        { "wf_trg_cine_skip_camera", [], [], [], 0 }
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AFreshBoxOpensWithTheSlotsTheClientEditorReads(string name, int[] ints, int[] furni, int[] users, int variables)
    {
        Assert.True(WiredBoxRegistry.TryGet(name, out var descriptor));
        var native = WiredNativeEditorProjection.DefaultNative(descriptor);

        Assert.Equal(ints, native.OwnedIntParams.ToArray());
        Assert.Equal(furni, native.FurniSourceTypes.ToArray());
        Assert.Equal(users, native.UserSourceTypes.ToArray());
        Assert.Equal(variables, native.VariableIds.Length);
        Assert.StartsWith("ok", WiredR102EditorSave.Show(WiredR102EditorSave.Save(name, ints)));
    }

    [Theory]
    [InlineData("wf_cnd_cine_camera_controlled")]
    public void TheConditionsCountUsers(string name) => Assert.Equal(2, WiredNativeEditorProjection.Metadata(name).QuantifierType);

    // Habbo sends isInvert true for the negative box, so its editor shows the ".neg." quantifier labels.
    [Theory]
    [InlineData("wf_cnd_cine_camera_controlled", false)]
    [InlineData("wf_cnd_cine_no_camera_control", true)]
    public void OnlyTheNegativeConditionIsInverted(string name, bool invert)
    {
        var metadata = WiredNativeEditorProjection.Metadata(name);
        Assert.Equal(2, metadata.QuantifierType);
        Assert.Equal(invert, metadata.Invert);
    }

    // The furni sources each slot offers and whether a wall furni may be picked, as Habbo's editors read them.
    public static TheoryData<string, int[], bool> Pickers => new()
    {
        { "wf_act_cine_move_camera", [0, 100, 200, 201], false },
        { "wf_act_cine_follow_object", [0, 100, 200, 201], true },
        { "wf_act_cine_close_speech", [0, 100, 200, 201], true },
        { "wf_act_user_walk_to_furni", [0, 100, 200, 201], false },
        { "wf_act_cine_darkness", [0, 100, 101, 200, 201], true },
        { "wf_act_cine_speech", [0, 100, 101, 200, 201], true },
        { "wf_act_play_trax_sound", [0, 100, 101, 200, 201], false }
    };

    [Theory]
    [MemberData(nameof(Pickers))]
    public void EachFurniSlotOffersHabbosSources(string name, int[] sources, bool wall)
    {
        var metadata = WiredNativeEditorProjection.Metadata(name);

        Assert.All(metadata.FurniAllowed, slot => Assert.Equal(sources, slot.ToArray()));
        Assert.Equal(wall, metadata.AllowWall);
    }

    // Habbo stores odd values in a normal form instead of refusing the save: sent ints, then the stored ints.
    public static TheoryData<string, int[], int[]> StoredForms => new()
    {
        { "wf_act_cine_control_camera", [0, 0, 0, 49, 800, 0, 1, 0, 0, 0], [0, 0, 0, 50, 800, 0, 1, 0, 0, 0] },
        { "wf_act_cine_control_camera", [0, 0, 0, 1601, 800, 0, 1, 0, 0, 0], [0, 0, 0, 1600, 800, 0, 1, 0, 0, 0] },
        { "wf_act_cine_control_camera", [0, 0, 0, 200, -1, 0, 1, 0, 0, 0], [0, 0, 0, 200, 0, 0, 1, 0, 0, 0] },
        { "wf_act_cine_control_camera", [0, 0, 0, 200, 20001, 0, 1, 0, 0, 0], [0, 0, 0, 200, 20000, 0, 1, 0, 0, 0] },
        { "wf_act_cine_control_camera", [2, 2, 2, 200, 800, 2, 2, 2, 2, 2], [1, 1, 1, 200, 800, 1, 1, 1, 1, 1] },
        { "wf_act_cine_control_camera", [0, 1, 0, 200, 800, 0, 1, 0, 0, 0], [0, 0, 0, 200, 800, 0, 1, 0, 0, 0] },
        { "wf_act_cine_control_camera", [1, 1, 1, 300, 500, 1, 0, 1, 0, 0, 0], [0, 0, 0, 200, 800, 0, 1, 0, 0, 0] },
        { "wf_act_cine_control_camera", [1, 1, 1, 300, 500, 1, 0, 1, 0], [0, 0, 0, 200, 800, 0, 1, 0, 0, 0] },
        { "wf_act_cine_control_camera", [], [0, 0, 0, 200, 800, 0, 1, 0, 0, 0] },
        { "wf_act_cine_stop_camera", [-1, 2], [0, 1] },
        { "wf_act_cine_stop_camera", [20001, 0], [20000, 0] },
        { "wf_act_cine_camera_shake", [-1, 0], [0, 1] },
        { "wf_act_cine_camera_shake", [60001, 21], [60000, 20] },
        { "wf_act_cine_move_camera", [99, 0, 2], [100, 1, 1] },
        { "wf_act_cine_move_camera", [20001, 5, 1], [20000, 1, 1] },
        { "wf_act_cine_move_camera", [800, 4, 1], [800, 4, 1] },
        { "wf_act_cine_follow_object", [2], [1] },
        { "wf_act_cine_follow_object", [], [0] },
        { "wf_act_cine_zoom_camera", [-5, 49], [0, 50] },
        { "wf_act_cine_zoom_camera", [20001, 1601], [20000, 1600] },
        { "wf_act_cine_camera_fx", [7, 1000, 50, 0], [0, 1000, 50, 0] },
        { "wf_act_cine_camera_fx", [10, 1000, 50, 0], [0, 1000, 50, 0] },
        { "wf_act_cine_camera_fx", [-1, 1000, 50, 0], [0, 1000, 50, 0] },
        { "wf_act_cine_camera_fx", [0, 0, 50, 0], [0, 1000, 50, 0] },
        { "wf_act_cine_camera_fx", [1, 0, 50, 0], [1, 0, 50, 0] },
        { "wf_act_cine_camera_fx", [0, 999, 50, 0], [0, 1000, 50, 0] },
        { "wf_act_cine_camera_fx", [0, 60001, 101, 1], [0, 60000, 100, 1] },
        { "wf_act_cine_camera_fx", [5, 1000, -1, 1], [5, 1000, 0, 1] },
        { "wf_act_cine_camera_fx", [0, -5, 50, 0], [0, 1000, 50, 0] },
        { "wf_act_cine_darkness", [0, 0, 101, -20, 0, 26, -20, 3, 2, 0, 1], [0, 0, 100, -20, 0, 25, -20, 3, 2, 0, 1] },
        { "wf_act_cine_darkness", [0, 0, -1, -20, 0, 0, -20, 3, 2, 0, 1], [0, 0, 0, -20, 0, 1, -20, 3, 2, 0, 1] },
        { "wf_act_cine_darkness", [2, 0, 50, -20, 0, 5, -20, 4, 3, 2, 2], [0, 0, 50, -20, 0, 5, -20, 0, 0, 0, 1] },
        { "wf_act_cine_darkness", [1, 0, 50, -20, 0, 5, -20, 0, 0, 1, 1], [1, 0, 50, -20, 0, 5, -20, 0, 0, 1, 1] },
        { "wf_act_cine_speech", [2, 2, 999, 2, 2, 60001, 99, 2, 5, 5, 2, 32], [1, 1, 1000, 1, 1, 60000, 0, 1, 5, 0, 0, 0] },
        { "wf_act_cine_speech", [-1, 1, -1, -1, 1, -1, -1, 0, -1, 0, -1, -1], [1, 1, 1000, 1, 1, 0, 0, 0, -1, 0, 0, 31] },
        { "wf_act_cine_speech", [1, 1, 60000, 0, 0, 0, 1, 0, 1, 1, 1, 31], [1, 1, 60000, 0, 0, 0, 1, 0, 1, 1, 1, 31] },
        { "wf_act_cine_speech", [1, 0, 3000, 1, 1, 1000, 41, 0, 1, 1, 0, 3], [1, 0, 3000, 1, 1, 1000, 41, 0, 1, 1, 0, 3] },
        { "wf_act_cine_speech", [1, 0, 3000, 1, 1, 1000, 7, 0, 1, 1, 0, 3], [1, 0, 3000, 1, 1, 1000, 0, 0, 1, 1, 0, 3] },
        { "wf_act_cine_close_speech", [2], [1] },
        { "wf_act_user_walk_to_furni", [1, 2], [] },
        { "wf_act_play_trax_sound", [80, 0, 0, -20, 0, 0], [80, 0, 1, -20, 0, 0] },
        { "wf_act_play_trax_sound", [80, 0, 10, -20, 0, 0], [80, 0, 9, -20, 0, 0] },
        { "wf_act_play_trax_sound", [80], [80, 0, 1, -20, 0, 0] },
        { "wf_trg_cine_skip_camera", [5], [] }
    };

    [Theory]
    [MemberData(nameof(StoredForms))]
    public void ASaveIsStoredInHabbosForm(string name, int[] sent, int[] stored)
    {
        var result = WiredR102EditorSave.Save(name, sent, text: name == "wf_act_cine_speech" ? "hi" : "x");

        Assert.True(result.Accepted, WiredR102EditorSave.Show(result));
        Assert.Equal(stored, result.Ints);
        Assert.Equal(name == "wf_act_cine_speech" ? "hi" : "", result.Text);
    }

    [Fact]
    public void ASpeechKeeps400CharactersAndRefusesANinthLine()
    {
        int[] ints = [1, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 3];
        Assert.True(WiredBoxRegistry.TryGet("wf_act_cine_speech", out var descriptor));
        var native = WiredNativeEditorProjection.DefaultNative(descriptor) with { OwnedIntParams = [.. ints] };

        Assert.Equal(new string('a', 400), WiredR102EditorSave.Save("wf_act_cine_speech", ints, text: new string('a', 401)).Text);
        Assert.Null(WiredNativeEditorProjection.SaveRefusal(descriptor, native with { Text = string.Join('\n', Enumerable.Repeat("a", 8)) }));
        Assert.Equal(WiredCinematicRules.TooManyNewlines,
            WiredNativeEditorProjection.SaveRefusal(descriptor, native with { Text = string.Join('\n', Enumerable.Repeat("a", 9)) }));
    }

    [Theory]
    [InlineData("n,n")]
    [InlineData("")]
    [InlineData("nosuchvar,n")]
    public void AnEmptyVariableSlotIsStoredAsZero(string sent)
    {
        var variables = sent.Length == 0 ? [] : sent.Split(',');
        var result = WiredR102EditorSave.Save("wf_act_cine_darkness", [0, 0, 50, -20, 0, 5, -20, 0, 0, 1, 1], variables: variables);

        Assert.True(result.Accepted, WiredR102EditorSave.Show(result));
        Assert.Equal(["0", "0"], result.Variables);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheCameraConditionsStoreQuantifiersZeroToTwo(int quantifier)
    {
        Assert.True(WiredBoxRegistry.TryGet("wf_cnd_cine_camera_controlled", out var descriptor));
        var native = WiredNativeEditorProjection.DefaultNative(descriptor) with { Quantifier = quantifier };

        Assert.True(WiredNativeEditorProjection.TryCompile(1, descriptor, native, out var runtime));
        Assert.Equal([quantifier], runtime.IntParams.ToArray());
    }

    [Fact]
    public void TheConfigurationStatesCarryTheCameraDisabler()
    {
        Assert.Equal(new object[] { false, false, false, false, false, true },
            Writes(new Plus.Communication.Packets.Outgoing.Rooms.Furni.ConfigurationItemStatesComposer(false, false, false, true)));
        Assert.Equal(Plus.HabboHotel.Items.InteractionType.CameraDisabler, Plus.HabboHotel.Items.InteractionTypes.GetTypeFromString("camera_disable"));
    }

    // The keys Habbo answers a refused save with.
    public static TheoryData<string, int[], int[]?, string?> Refusals => new()
    {
        { "wf_act_play_trax_sound", [80, 0, 1, -20, 1, 0], null, null },
        { "wf_act_play_trax_sound", [72, 0, 9, -20, 1, 0], null, null },
        { "wf_act_play_trax_sound", [80, 0, 10, -20, 1, 0], null, null },
        { "wf_act_play_trax_sound", [73, 0, 1, -20, 1, 0], null, WiredCinematicRules.InvalidTraxConfiguration },
        { "wf_act_play_trax_sound", [79, 0, 1, -20, 0, 0], null, WiredCinematicRules.InvalidTraxConfiguration },
        { "wf_act_play_trax_sound", [82, 0, 1, -20, 0, 0], null, WiredCinematicRules.InvalidTraxConfiguration },
        { "wf_act_play_trax_sound", [0, 0, 1, -20, 1, 0], null, WiredCinematicRules.InvalidTraxConfiguration },
        { "wf_act_play_trax_sound", [80, 0, 1, -20, 2, 0], null, WiredCinematicRules.InvalidTraxConfiguration },
        { "wf_act_play_trax_sound", [80, 0, 1, -20, 0, 2], null, WiredCinematicRules.InvalidTraxConfiguration }
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void ARefusedSaveGetsHabbosKey(string name, int[] ints, int[]? furni, string? key)
    {
        Assert.True(WiredBoxRegistry.TryGet(name, out var descriptor));
        var native = WiredNativeEditorProjection.DefaultNative(descriptor) with
        {
            OwnedIntParams = [.. ints],
            FurniSourceTypes = furni is null ? WiredNativeEditorProjection.DefaultNative(descriptor).FurniSourceTypes : [.. furni]
        };

        Assert.Equal(key, WiredCinematicRules.SaveRefusal(name, native));
        Assert.Equal(key, WiredNativeEditorProjection.SaveRefusal(descriptor, native));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 9, 9)]
    [InlineData(2, 1, 10)]
    [InlineData(72, 9, 648)]
    [InlineData(80, 1, 737)]
    [InlineData(80, 9, 745)]
    [InlineData(81, 1, 746)]
    [InlineData(81, 9, 754)]
    [InlineData(80, 0, 0)]
    [InlineData(80, 10, 0)]
    [InlineData(73, 1, 0)]
    [InlineData(79, 1, 0)]
    [InlineData(0, 1, 0)]
    public void ATraxSampleIdComesFromItsPackAndIndexLikeHabbo(int pack, int index, int sample) =>
        Assert.Equal(sample, WiredCinematicRules.TraxSampleId(pack, index));

    [Fact]
    public void TheTraxPacksAreTheEditorList()
    {
        Assert.All(Enumerable.Range(1, 72).Append(80).Append(81), pack => Assert.True(WiredCinematicRules.IsTraxPack(pack)));
        Assert.All(new[] { 0, 73, 79, 82, -1 }, pack => Assert.False(WiredCinematicRules.IsTraxPack(pack)));
    }

    [Fact]
    public void TheNewPacketsUseTheirHabboHeaderIds()
    {
        Assert.Equal((848u, 2303u), (ServerPacketHeader.CinematicWiredComposer, ServerPacketHeader.WiredPlayTraxSoundComposer));
        Assert.Equal((1992u, 628u), (ClientPacketHeader.CompleteCinematicSpeechEvent, ClientPacketHeader.SkipCinematicCameraEvent));
        using var manager = new PacketManager([new CompleteCinematicSpeechEvent(), new SkipCinematicCameraEvent()], NullLogger<PacketManager>.Instance);

        Assert.True(manager.IsRegistered(1992));
        Assert.True(manager.IsRegistered(628));
    }

    [Fact]
    public void CinematicWiredWritesEachOperationAndTheTextOnlyForSpeech() => Assert.Equal(
        new object[] { 42, 3, 71, 2, 1000, 8, 80, 7, 100, 3, 4000, 1, -1, 7, 0, "Hi", 70, 0 },
        Writes(new CinematicWiredComposer(42, [new(71, [1000, 8]), new(80, [100, 3, 4000, 1, -1, 7, 0], "Hi"), new(70, [])])));

    [Fact]
    public void WiredPlayTraxSoundWritesTheRoomAndTheSample() =>
        Assert.Equal(new object[] { 42, 739 }, Writes(new WiredPlayTraxSoundComposer(42, 739)));

    private static WiredConfiguration Stored(string name, int[] ints, int delay)
    {
        Assert.True(WiredBoxRegistry.TryGet(name, out var descriptor));
        var native = WiredNativeEditorProjection.DefaultNative(descriptor) with { OwnedIntParams = [.. ints], Delay = delay };
        Assert.True(WiredNativeEditorProjection.TryCompile(1, descriptor, native, out var runtime));

        return runtime;
    }

    private static List<object> Writes(IServerPacket composer)
    {
        var packet = new HabbiconTestSupport.RecordingPacket();
        composer.Compose(packet);

        return packet.Writes;
    }
}
