using Plus.Communication.Flash;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Earnings;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Earnings;
using Plus.HabboHotel.Earnings;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public sealed class IncomeRewardProtocolTests
{
    [Fact]
    public void TheVaultPacketsUseTheOfficialIds()
    {
        Assert.Equal(3726u, ClientPacketHeader.IncomeRewardStatusEvent);
        Assert.Equal(1472u, ClientPacketHeader.IncomeRewardClaimEvent);
        Assert.Equal(3667u, ServerPacketHeader.IncomeRewardStatusComposer);
        Assert.Equal(33u, ServerPacketHeader.IncomeRewardClaimResponseComposer);
        Assert.Equal(2534u, ServerPacketHeader.IncomeRewardNotificationComposer);
    }

    [Fact]
    public void StatusWritesEachRewardAsCategoryTypeAmountAndAnEmptyProductCode()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new IncomeRewardStatusComposer([
            new(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14),
            new(IncomeRewardCategory.Achievements, IncomeRewardType.Duckets, 20)
        ]).Compose(packet);

        Assert.Equal(new object[] { 2, (byte)4, (byte)1, 14, "", (byte)2, (byte)0, 20, "" }, packet.Writes);
    }

    [Fact]
    public void AnEmptyStatusIsOnlyTheCount()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new IncomeRewardStatusComposer([]).Compose(packet);

        Assert.Equal(new object[] { 0 }, packet.Writes);
    }

    [Fact]
    public void ClaimResponseWritesTheCategoryByteAndTheResult()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new IncomeRewardClaimResponseComposer(255, true).Compose(packet);

        Assert.Equal(new object[] { (byte)255, true }, packet.Writes);
    }

    [Fact]
    public void NotificationWritesTheCategoryByte()
    {
        var packet = new HabbiconTestSupport.RecordingPacket();

        new IncomeRewardNotificationComposer(IncomeRewardCategory.Marketplace).Compose(packet);

        Assert.Equal(new object[] { (byte)3 }, packet.Writes);
    }

    [Fact]
    public async Task TheStatusRequestAnswersWithThePendingRewards()
    {
        var service = new FakeRewards { Rewards = [new(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14)] };
        var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = 41 });

        await new IncomeRewardStatusEvent(service).Parse(client, new FlashIncomingPacket { Buffer = Array.Empty<byte>() });

        var (header, body) = Assert.Single(sent);
        Assert.Equal(ServerPacketHeader.IncomeRewardStatusComposer, header);
        Assert.Equal(new byte[] { 0, 0, 0, 1, 4, 1, 0, 0, 0, 14, 0, 0 }, body);
        Assert.Equal(41, service.PendingFor);
    }

    [Theory]
    [InlineData(255, null, true)]
    [InlineData(4, IncomeRewardCategory.HabboClub, true)]
    [InlineData(3, IncomeRewardCategory.Marketplace, false)]
    public async Task AClaimPaysTheCategoryOrEverythingAndAnswersWithTheSameByte(byte wire, IncomeRewardCategory? category, bool paid)
    {
        var service = new FakeRewards { Pays = paid };
        var habbo = new Habbo { Id = 41 };
        var (client, sent) = HabbiconTestSupport.Client(habbo);

        await new IncomeRewardClaimEvent(service).Parse(client, new FlashIncomingPacket { Buffer = new[] { wire } });

        Assert.Equal((habbo, category), Assert.Single(service.Claims));
        var (header, body) = Assert.Single(sent);
        Assert.Equal(ServerPacketHeader.IncomeRewardClaimResponseComposer, header);
        Assert.Equal(new byte[] { wire, paid ? (byte)1 : (byte)0 }, body);
    }

    [Theory]
    [InlineData(14)]
    [InlineData(254)]
    public async Task AnUnknownCategoryIsRefusedWithoutAClaim(byte wire)
    {
        var service = new FakeRewards { Pays = true };
        var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = 41 });

        await new IncomeRewardClaimEvent(service).Parse(client, new FlashIncomingPacket { Buffer = new[] { wire } });

        Assert.Empty(service.Claims);
        var (header, body) = Assert.Single(sent);
        Assert.Equal(ServerPacketHeader.IncomeRewardClaimResponseComposer, header);
        Assert.Equal(new byte[] { wire, 0 }, body);
    }

    private sealed class FakeRewards : IIncomeRewardService
    {
        public IReadOnlyList<IncomeReward> Rewards { get; init; } = [];
        public bool Pays { get; init; }
        public int? PendingFor { get; private set; }
        public List<(Habbo Habbo, IncomeRewardCategory? Category)> Claims { get; } = [];

        public IReadOnlyList<IncomeReward> Pending(int userId)
        {
            PendingFor = userId;

            return Rewards;
        }

        public bool Claim(Habbo habbo, IncomeRewardCategory? category)
        {
            Claims.Add((habbo, category));

            return Pays;
        }
    }
}
