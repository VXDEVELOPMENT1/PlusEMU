namespace Plus.HabboHotel.Earnings;

/// <summary>The rows of Habbo's vault, numbered the way the client numbers them.</summary>
public enum IncomeRewardCategory : byte
{
    Tutorial = 0,
    DailyGift = 1,
    Achievements = 2,
    Marketplace = 3,
    HabboClub = 4,
    LevelProgression = 5,
    RoomBundleSales = 6,
    BonusBag = 7,
    Donation = 8,
    Surprise = 9,
    Snowstorm = 10,
    Games = 11,
    WiredChest = 12,
    Agency = 13
}

public enum IncomeRewardType : byte
{
    Duckets = 0,
    Credits = 1
}

public sealed record IncomeReward(IncomeRewardCategory Category, IncomeRewardType Type, int Amount);
