using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Items.Wired.Configuration;
using Xunit;

namespace Plus.Tests;

public partial class PlacedFurniRoomTests
{
    private static readonly DateTimeOffset SlotStart = DateTimeOffset.FromUnixTimeMilliseconds(1_797_862_000_000);

    [Fact]
    public async Task ASecondActionSaveInTheSameSlotIsRefusedWithOnlyTheActionNotice()
    {
        var (clock, service) = FastSaveRoom();

        Assert.Equal("saved", await SaveAt(clock, service, 0, FastAction, [400, 1]));
        Assert.Equal("refused", await SaveAt(clock, service, 145, FastAction, [700, 0]));

        var notice = Assert.Single(_client.Packets);
        Assert.Equal(ServerPacketHeader.RateLimitedComposer, notice.Header);
        Assert.Equal([0x00, 0x00, 0x0B, 0xEB], notice.Body);
        Assert.Equal([400, 1], StoredInts(FastAction));
    }

    [Fact]
    public async Task ConditionAndTriggerRefusalsNameTheirOwnSaveType()
    {
        var (clock, service) = FastSaveRoom();

        Assert.Equal("saved", await SaveAt(clock, service, 0, FastCondition, []));
        Assert.Equal("refused", await SaveAt(clock, service, 10, FastCondition, []));
        Assert.Equal([0x00, 0x00, 0x0B, 0xEC], Assert.Single(_client.Packets).Body);

        Assert.Equal("saved", await SaveAt(clock, service, 20, FastTrigger, []));
        Assert.Equal("refused", await SaveAt(clock, service, 30, FastTrigger, []));
        Assert.Equal([0x00, 0x00, 0x0B, 0xEA], Assert.Single(_client.Packets).Body);
    }

    [Fact]
    public async Task ShortGapsAcrossASlotBorderAreAccepted()
    {
        var (clock, service) = FastSaveRoom();

        Assert.Equal("saved", await SaveAt(clock, service, 180, FastAction, [400, 1]));
        Assert.Equal("saved", await SaveAt(clock, service, 220, FastAction, [500, 1]));
        Assert.Equal("saved", await SaveAt(clock, service, 590, FastAction, [600, 1]));
        Assert.Equal("saved", await SaveAt(clock, service, 610, FastAction, [700, 1]));
        Assert.Equal([700, 1], StoredInts(FastAction));
    }

    [Fact]
    public async Task TheSaveTypesHaveTheirOwnSlots()
    {
        var (clock, service) = FastSaveRoom();

        Assert.Equal("saved", await SaveAt(clock, service, 0, FastAction, [400, 1]));
        Assert.Equal("saved", await SaveAt(clock, service, 10, FastCondition, []));
        Assert.Equal("saved", await SaveAt(clock, service, 20, FastTrigger, []));
        Assert.Equal("refused", await SaveAt(clock, service, 30, FastAction, [400, 1]));
    }

    [Fact]
    public async Task ARefusedSaveDoesNotMoveTheSlotGrid()
    {
        var (clock, service) = FastSaveRoom();

        Assert.Equal("saved", await SaveAt(clock, service, 20, FastAction, [400, 1]));
        Assert.Equal("refused", await SaveAt(clock, service, 120, FastAction, [400, 1]));
        Assert.Equal("saved", await SaveAt(clock, service, 220, FastAction, [400, 1]));
    }

    [Fact]
    public async Task ABurstKeepsOnlyTheFirstSaveOfEachSlot()
    {
        var (clock, service) = FastSaveRoom();
        var answers = new List<string>();

        for (var at = 150; at <= 500; at += 50) {
            answers.Add(await SaveAt(clock, service, at, FastAction, [400, 1]));
        }

        Assert.Equal(["saved", "saved", "refused", "refused", "refused", "saved", "refused", "refused"], answers);
    }

    [Fact]
    public async Task SavesTwoHundredMillisecondsApartAreAllAccepted()
    {
        var (clock, service) = FastSaveRoom();

        for (var save = 0; save < 10; save++) {
            Assert.Equal("saved", await SaveAt(clock, service, 37 + save * 200, FastAction, [400, 1]));
        }
    }

    [Theory]
    [InlineData(WiredBoxCategory.Selector, new byte[] { 0x00, 0x00, 0x0B, 0xF2 })]
    [InlineData(WiredBoxCategory.Addon, new byte[] { 0x00, 0x00, 0x0B, 0xEF })]
    [InlineData(WiredBoxCategory.Variable, new byte[] { 0x00, 0x00, 0x0B, 0xF3 })]
    public void SelectorAddonAndVariableSavesHaveTheSameSlotRule(WiredBoxCategory envelope, byte[] notice)
    {
        var (clock, service) = FastSaveRoom();

        Assert.Empty(EnvelopeSaveAt(clock, service, 20, envelope));
        Assert.Empty(EnvelopeSaveAt(clock, service, 25, WiredBoxCategory.Action));

        var refused = Assert.Single(EnvelopeSaveAt(clock, service, 180, envelope));
        Assert.Equal(ServerPacketHeader.RateLimitedComposer, refused.Header);
        Assert.Equal(notice, refused.Body);

        Assert.Empty(EnvelopeSaveAt(clock, service, 200, envelope));
    }

    [Fact]
    public void EverySaveTypeHasItsOwnSlot()
    {
        var (clock, service) = FastSaveRoom();

        foreach (var envelope in Enum.GetValues<WiredBoxCategory>()) {
            Assert.Empty(EnvelopeSaveAt(clock, service, 10, envelope));
        }

        foreach (var envelope in Enum.GetValues<WiredBoxCategory>()) {
            Assert.Contains(EnvelopeSaveAt(clock, service, 20, envelope), packet => packet.Header == ServerPacketHeader.RateLimitedComposer);
        }
    }

    private const uint FastAction = CineBox;
    private const uint FastCondition = CineBox + 1;
    private const uint FastTrigger = CineBox + 2;

    private (SpeechClock Clock, WiredConfigurationService Service) FastSaveRoom()
    {
        CinematicRoom();
        PlaceSavedBox(FastAction, "wf_act_cine_stop_camera", 0, 0, 1);
        PlaceSavedBox(FastCondition, "wf_cnd_cine_camera_controlled", 1, 0, 1);
        PlaceSavedBox(FastTrigger, "wf_trg_cine_skip_camera", 2, 0, 0);
        var clock = new SpeechClock { Now = SlotStart };

        return (clock, new WiredConfigurationService(TestWiredConfigurationStore.Instance, null!, new FakeWordFilter(),
            TestLogging.For<WiredConfigurationService>(), clock));
    }

    private async Task<string> SaveAt(SpeechClock clock, WiredConfigurationService service, int atMs, uint id, int[] ints)
    {
        clock.Now = SlotStart.AddMilliseconds(atMs);
        var name = id switch
        {
            FastAction => "wf_act_cine_stop_camera",
            FastCondition => "wf_cnd_cine_camera_controlled",
            _ => "wf_trg_cine_skip_camera"
        };
        var answer = await SaveCine(id, name, ints, service: service);

        return answer == "dropped" && _client.Packets.Any(packet => packet.Header == ServerPacketHeader.RateLimitedComposer) ? "refused" : answer;
    }

    // A save of a missing box stores nothing and sends nothing, so only the limit can answer it.
    private IReadOnlyList<(uint Header, byte[] Body)> EnvelopeSaveAt(SpeechClock clock, WiredConfigurationService service, int atMs, WiredBoxCategory envelope)
    {
        clock.Now = SlotStart.AddMilliseconds(atMs);
        _client.Packets.Clear();
        service.Save(_client, new(CineBox + 99, envelope, new()));

        return _client.Packets.Select(packet => (packet.Header, packet.Body)).ToArray();
    }

    private int[] StoredInts(uint id)
    {
        Assert.True(_room.GetWired().TryGet(id, out var box));

        return ((IWiredConfiguredItem)box).Configuration.IntParams.ToArray();
    }
}
