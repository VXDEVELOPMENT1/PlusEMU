using System.Text.Json;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Quests;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Users.Inventory.Furniture;
using Xunit;

namespace Plus.Tests;

public class RewardTrackTests
{
    [Fact]
    public void ChatProgressPaysCrossedLevelsAndBoostsPremium()
    {
        var track = ChatTrack();
        var task = track.Tasks[0];

        var plain = new UserRewardTrackState(track.Id, 0, false);
        var five = RewardTrackRules.Advance(track, plain, task, 5);
        Assert.Equal(10, five.PointsGranted);
        Assert.Equal(5, five.Count);
        Assert.Equal(10, plain.Points);

        var premium = new UserRewardTrackState(track.Id, 0, true);
        var boosted = RewardTrackRules.Advance(track, premium, task, 5);
        Assert.Equal(15, boosted.PointsGranted);

        var full = new UserRewardTrackState(track.Id, 0, false);
        var capped = RewardTrackRules.Advance(track, full, task, 100);
        Assert.Equal(70, capped.PointsGranted);
        Assert.Equal(100, capped.Count);

        var boostedFull = new UserRewardTrackState(track.Id, 0, true);
        var boostedCap = RewardTrackRules.Advance(track, boostedFull, task, 100);
        Assert.Equal(105, boostedCap.PointsGranted);
        Assert.Equal(105, boostedFull.Points);
    }

    [Fact]
    public void ASecondClimbOverTheSamePeakPaysNothing()
    {
        var track = ChatTrack();
        var task = track.Tasks[0];
        var state = new UserRewardTrackState(track.Id, 0, false);
        var first = RewardTrackRules.Advance(track, state, task, 5);
        Assert.Equal(10, first.PointsGranted);
        state.SetStoredCount(task.Id, 0);

        var second = RewardTrackRules.Advance(track, state, task, 5);

        Assert.Equal(0, second.PointsGranted);
        Assert.Equal(10, state.Points);
        Assert.Equal(5, state.ProgressOf(task.Id));
        Assert.Equal(5, state.PeakOf(task.Id));
    }

    [Fact]
    public void WiredScoreAddsInAddModeAndRaisesToTheScoreInSetMode()
    {
        var track = ChatTrack();
        var task = track.Tasks[0];
        var state = new UserRewardTrackState(track.Id, 0, false);

        var added = RewardTrackRules.PlanScore(track, state, task, 5, addToExisting: true);
        Assert.Equal((true, 5, 10), (added.Changed, added.Count, added.PointsGranted));
        state.Apply(added);

        var set = RewardTrackRules.PlanScore(track, state, task, 25, addToExisting: false);
        Assert.Equal((true, 25, 20), (set.Changed, set.Count, set.PointsGranted));
        state.Apply(set);

        var again = RewardTrackRules.PlanScore(track, state, task, 25, addToExisting: true);
        Assert.Equal((true, 50, 0), (again.Changed, again.Count, again.PointsGranted));
    }

    [Fact]
    public void WiredSetModeNeverLowersProgress()
    {
        var track = ChatTrack();
        var task = track.Tasks[0];
        var state = new UserRewardTrackState(track.Id, 0, false);
        state.Apply(RewardTrackRules.PlanScore(track, state, task, 25, addToExisting: false));

        var lower = RewardTrackRules.PlanScore(track, state, task, 5, addToExisting: false);
        var same = RewardTrackRules.PlanScore(track, state, task, 25, addToExisting: false);

        Assert.False(lower.Changed);
        Assert.False(same.Changed);
        Assert.Equal(25, state.ProgressOf(task.Id));
    }

    [Fact]
    public void ProgressStopsAtTheLastLevel()
    {
        var track = ChatTrack();
        var task = track.Tasks[0];
        var state = new UserRewardTrackState(track.Id, 0, false);
        var step = RewardTrackRules.Advance(track, state, task, 100);
        Assert.Equal(100, step.Count);
        Assert.Equal(70, state.Points);

        var again = RewardTrackRules.Advance(track, state, task, 50);

        Assert.False(again.Changed);
        Assert.Equal(100, state.ProgressOf(task.Id));
        Assert.Equal(70, state.Points);
    }

    [Fact]
    public void ClaimRejectsMissingPointsPremiumLockRepeatsAndUnknownPrizes()
    {
        var track = ChatTrack();
        var broke = new UserRewardTrackState(track.Id, 0, false);
        Assert.Equal(RewardTrackResults.NotEnoughPoints, RewardTrackRules.PreviewClaim(track, broke, "track_champ"));

        var locked = new UserRewardTrackState(track.Id, 200, false);
        Assert.Equal(RewardTrackResults.PremiumRequired, RewardTrackRules.PreviewClaim(track, locked, "track_champ_premium"));

        var ready = new UserRewardTrackState(track.Id, 50, false);
        Assert.Equal(RewardTrackResults.Ok, RewardTrackRules.PreviewClaim(track, ready, "track_champ"));
        ready.MarkClaimed("track_champ");
        Assert.Equal(RewardTrackResults.AlreadyClaimed, RewardTrackRules.PreviewClaim(track, ready, "track_champ"));
        Assert.Equal(RewardTrackResults.Unknown, RewardTrackRules.PreviewClaim(track, ready, "missing"));
    }

    [Fact]
    public void FurniPrizeInHabboFormatIsClaimable()
    {
        var track = ChatTrack();
        track.AddPrize(new RewardTrackPrize("free_010", 50, 1, "1534", "", 10, false, 3));
        var state = new UserRewardTrackState(track.Id, 50, false);

        Assert.Equal(RewardTrackResults.Ok, RewardTrackRules.PreviewClaim(track, state, "free_010"));
    }

    [Fact]
    public void EachHabboPrizeTypeGrantsItsProduct()
    {
        Assert.Equal(new RewardTrackFurniGrant(ItemType.Floor, 1534, 10), RewardTrackRules.Grant(Prize(1, "1534", "", 10)));
        Assert.Equal(new RewardTrackFurniGrant(ItemType.Wall, 4001, 1), RewardTrackRules.Grant(Prize(0, "4001", "", 1)));
        Assert.Equal(new RewardTrackBadgeGrant("ACH_TraderPass1"), RewardTrackRules.Grant(Prize(4, "ACH_TraderPass1", "", 1)));
        Assert.Equal(new RewardTrackCurrencyGrant(0, 50), RewardTrackRules.Grant(Prize(8, "0", "", 50)));
        Assert.Equal(new RewardTrackCurrencyGrant(5, 25), RewardTrackRules.Grant(Prize(8, "5", "", 25)));
        Assert.Equal(new RewardTrackCurrencyGrant(104, 100), RewardTrackRules.Grant(Prize(8, "104", "", 100)));
        Assert.Equal(new RewardTrackCurrencyGrant(-1, 5), RewardTrackRules.Grant(Prize(8, "-1", "", 5)));
        Assert.Equal(new RewardTrackHabbiconGrant(32), RewardTrackRules.Grant(Prize(12, "32", "", 1)));
    }

    [Fact]
    public void PetPrizeGrantsItsPetFigure() =>
        Assert.Equal(new RewardTrackPetGrant(1, "1 0 ABABAB", 1), RewardTrackRules.Grant(Prize(10, "1", "1 0 ABABAB", 1)));

    [Fact]
    public void BotPrizeGrantsABotOfItsAiTypeWithItsFigure() =>
        Assert.Equal(new RewardTrackBotGrant("generic", "hr-3020-34.hd-3091-2", 1), RewardTrackRules.Grant(Prize(6, "GENERIC", "hr-3020-34.hd-3091-2", 1)));

    [Theory]
    [InlineData(10, "1", "", 1)]
    [InlineData(10, "cat", "1 0 ABABAB", 1)]
    [InlineData(10, "2", "1 0 ABABAB", 1)]
    [InlineData(10, "1", "1 0 ABABAB", 0)]
    [InlineData(6, "GENERIC", "", 1)]
    [InlineData(6, "WAITER", "hr-3020-34.hd-3091-2", 1)]
    [InlineData(1, "furni", "club_sofa", 1)]
    [InlineData(1, "1534", "", 0)]
    [InlineData(8, "0", "", 0)]
    [InlineData(8, "-2", "", 5)]
    [InlineData(8, "duckets", "", 5)]
    [InlineData(4, " ", "", 1)]
    [InlineData(12, "abc", "", 1)]
    [InlineData(12, "0", "", 1)]
    public void PrizesTheServerCannotGrantAreUnknown(int productType, string rewardType, string extraParams, int amount)
    {
        var track = ChatTrack();
        track.AddPrize(new RewardTrackPrize("odd", 1, productType, rewardType, extraParams, amount, false, 3));
        var state = new UserRewardTrackState(track.Id, 50, false);

        Assert.Null(RewardTrackRules.Grant(track.GetPrize("odd")!));
        Assert.Equal(RewardTrackResults.Unknown, RewardTrackRules.PreviewClaim(track, state, "odd"));
    }

    [Fact]
    public void PremiumPurchaseChecksCreditsThenAppliesOnce()
    {
        var track = ChatTrack();
        var state = new UserRewardTrackState(track.Id, 0, false);
        var poor = RewardTrackRules.Quote(track, state, 24, 0);
        Assert.Equal(RewardTrackResults.NotEnoughCurrency, poor.Result);
        Assert.Equal(24, poor.Credits);
        Assert.False(state.Premium);
        Assert.Equal(0, state.Points);

        var bought = RewardTrackRules.Quote(track, state, 25, 0);
        Assert.Equal(RewardTrackResults.Ok, bought.Result);
        Assert.Equal(0, bought.Credits);
        Assert.Equal(0, bought.Diamonds);
        Assert.Equal(25, bought.Points);
        state.ApplyPremium(bought.Points);
        Assert.True(state.Premium);
        Assert.Equal(25, state.Points);

        var again = RewardTrackRules.Quote(track, state, 100, 0);
        Assert.Equal(RewardTrackResults.AlreadyPremium, again.Result);
        Assert.True(state.Premium);
        Assert.Equal(25, state.Points);
    }

    [Fact]
    public void CurrentHeadersMatchTheDirectContract()
    {
        Assert.Equal(9450u, ClientPacketHeader.GetRewardTracksEvent);
        Assert.Equal(1069u, ClientPacketHeader.ClaimRewardTrackPrizeEvent);
        Assert.Equal(541u, ClientPacketHeader.PurchaseRewardTrackPremiumEvent);
        Assert.Equal(2268u, ServerPacketHeader.RewardTracksComposer);
        Assert.Equal(1449u, ServerPacketHeader.RewardTrackClaimResultComposer);
        Assert.Equal(3353u, ServerPacketHeader.RewardTrackProgressComposer);
        Assert.Equal(1186u, ServerPacketHeader.RewardTrackPremiumPurchaseResultComposer);
        Assert.Equal(3373u, ServerPacketHeader.UserChangeComposer);
        Assert.NotEqual(ServerPacketHeader.UserChangeComposer, ServerPacketHeader.RewardTrackPremiumPurchaseResultComposer);

    }

    [Fact]
    public void TrackPacketMatchesTheClientFieldOrder()
    {
        var track = ChatTrack();
        var state = new UserRewardTrackState(track.Id, 10, false);
        state.SetStoredCount("chat_with_users", 5);
        var packet = new RecordingPacket();
        new RewardTracksComposer(false, [RewardTrackWireSnapshot.Capture(track, state)], false).Compose(packet);

        Assert.Equal(new object[]
        {
            false, 1,
            "introduction", "blue", 10, true, 1.5, 25, 0, 25, false, false, false,
            1,
            "chat_with_users", "chat_with_someone", "", 5, false,
            3,
            5, 10, false,
            25, 20, false,
            100, 40, false,
            2,
            "track_champ", 50, (short)4, "ACH_RewardTracksCompleted1", "", 1, false, false, false,
            "track_champ_premium", 200, (short)4, "ACH_RewardTracksCompleted2", "", 1, true, false, false,
            false
        }, packet.Writes);

        var progress = new RecordingPacket();
        new RewardTrackProgressComposer("introduction", "chat_with_users", 5, 10).Compose(progress);
        Assert.Equal(new object[] { "introduction", "chat_with_users", 5, 10 }, progress.Writes);
        var claim = new RecordingPacket();
        new RewardTrackClaimResultComposer("introduction", "track_champ", RewardTrackResults.NotEnoughPoints).Compose(claim);
        Assert.Equal(new object[] { "introduction", "track_champ", 2 }, claim.Writes);
        var premium = new RecordingPacket();
        new RewardTrackPremiumPurchaseResultComposer("introduction", RewardTrackResults.NotEnoughCurrency, 0).Compose(premium);
        Assert.Equal(new object[] { "introduction", 5, 0 }, premium.Writes);
    }

    private static RewardTrack ChatTrack()
    {
        var track = new RewardTrack("introduction", "blue", 0, null, null, true, 1.5, 25, 0, 25);
        track.AddTask(new RewardTrackTask("chat_with_users", RewardTrackActions.ChatWithSomeone, "", false, 1, new[]
        {
            new RewardTrackLevel(5, 10, false),
            new RewardTrackLevel(25, 20, false),
            new RewardTrackLevel(100, 40, false)
        }));
        track.AddPrize(new RewardTrackPrize("track_champ", 50, 4, "ACH_RewardTracksCompleted1", "", 1, false, 1));
        track.AddPrize(new RewardTrackPrize("track_champ_premium", 200, 4, "ACH_RewardTracksCompleted2", "", 1, true, 2));

        return track;
    }

    private static RewardTrackPrize Prize(int productType, string rewardType, string extraParams, int amount) =>
        new("prize", 1, productType, rewardType, extraParams, amount, false, 1);

    private sealed class RecordingPacket : IOutgoingPacket
    {
        public List<object> Writes { get; } = new();
        public int MessageId { get; set; }
        public ReadOnlyMemory<byte> Buffer => ReadOnlyMemory<byte>.Empty;
        public void WriteByte(byte value) => Writes.Add(value);
        public void WriteShort(short value) => Writes.Add(value);
        public void WriteInt(int value) => Writes.Add(value);
        public void WriteInteger(int value) => Writes.Add(value);
        public void WriteUInt(uint value) => Writes.Add(value);
        public void WriteUInteger(uint value) => Writes.Add(value);
        public void WriteBool(bool value) => Writes.Add(value);
        public void WriteBoolean(bool value) => Writes.Add(value);
        public void WriteString(string value) => Writes.Add(value ?? "");
        public void WriteDouble(double value) => Writes.Add(value);
    }
}
