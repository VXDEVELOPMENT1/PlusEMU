using System.Data;
using Dapper;
using Plus.Communication.Packets.Outgoing.Inventory.Purse;
using Plus.Communication.Packets.Outgoing.Notifications;
using Plus.Database;
using Plus.HabboHotel.Catalog.Marketplace;
using Plus.HabboHotel.Users;

namespace Plus.HabboHotel.Earnings;

public interface IIncomeRewardService
{
    /// <summary>What the user can claim now, one entry per category and type.</summary>
    IReadOnlyList<IncomeReward> Pending(int userId);

    /// <summary>Pays one category, or every category when <paramref name="category"/> is null. False when nothing was paid.</summary>
    bool Claim(Habbo habbo, IncomeRewardCategory? category);
}

public sealed class IncomeRewardService(IDatabase database, IMarketplaceOfferStore marketplace) : IIncomeRewardService
{
    public IReadOnlyList<IncomeReward> Pending(int userId)
    {
        using var connection = database.Connection();
        var rewards = connection.Query<(byte Category, byte Type, int Amount)>("SELECT category, reward_type, amount FROM user_income_rewards WHERE user_id = @userId", new { userId })
            .Select(row => new IncomeReward((IncomeRewardCategory)row.Category, (IncomeRewardType)row.Type, row.Amount)).ToList();
        var sold = marketplace.SoldCredits(userId);

        // Sold offers stay in the marketplace table until they are claimed.
        if (sold > 0) {
            rewards.Add(new(IncomeRewardCategory.Marketplace, IncomeRewardType.Credits, (int)Math.Min(int.MaxValue, sold)));
        }

        return rewards;
    }

    public bool Claim(Habbo habbo, IncomeRewardCategory? category)
    {
        lock (habbo.WalletSync) {
            if (habbo.WalletClosed) {
                return false;
            }

            var credits = habbo.Credits;
            var duckets = habbo.Duckets;
            var paid = PayStored(habbo, category);

            if (category is null or IncomeRewardCategory.Marketplace) {
                paid |= MarketplaceRedemptionService.RedeemSold(marketplace, habbo);
            }

            if (habbo.Credits != credits) {
                habbo.Client?.Send(new CreditBalanceComposer(habbo.Credits));
            }

            if (habbo.Duckets != duckets) {
                habbo.Client?.Send(new HabboActivityPointNotificationComposer(habbo.Duckets, habbo.Duckets - duckets, ActivityPointType.Duckets));
            }

            return paid;
        }
    }

    private bool PayStored(Habbo habbo, IncomeRewardCategory? category)
    {
        using var connection = database.Connection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        var filter = new { id = habbo.Id, category = (byte?)category };

        if (connection.ExecuteScalar<int?>("SELECT id FROM users WHERE id = @id FOR UPDATE", filter, transaction) == null) {
            return false;
        }

        var rewards = connection.Query<(byte Type, int Amount)>("SELECT reward_type, amount FROM user_income_rewards WHERE user_id = @id AND (@category IS NULL OR category = @category) FOR UPDATE",
            filter, transaction).ToArray();
        var credits = rewards.Where(reward => reward.Type == (byte)IncomeRewardType.Credits).Sum(reward => (long)reward.Amount);
        var duckets = rewards.Where(reward => reward.Type == (byte)IncomeRewardType.Duckets).Sum(reward => (long)reward.Amount);

        // A reward the wallet cannot hold stays in the vault.
        if (rewards.Length == 0 || credits > int.MaxValue || duckets > int.MaxValue ||
            CreditBalance.AddToBalance(habbo.Credits, (int)credits) is not { } newCredits || CreditBalance.AddToBalance(habbo.Duckets, (int)duckets) is not { } newDuckets) {
            transaction.Rollback();

            return false;
        }

        connection.Execute("DELETE FROM user_income_rewards WHERE user_id = @id AND (@category IS NULL OR category = @category)", filter, transaction);

        if (credits > 0) {
            connection.Execute("UPDATE users SET credits = @newCredits WHERE id = @id", new { id = habbo.Id, newCredits }, transaction);
        }

        if (duckets > 0) {
            UserCurrencyStore.Set(connection, habbo.Id, ActivityPointType.Duckets, newDuckets, transaction);
        }

        transaction.Commit();
        habbo.Credits = newCredits;
        habbo.Duckets = newDuckets;

        return true;
    }
}

/// <summary>Writes earnings into the vault inside the caller's transaction.</summary>
public static class IncomeRewardStore
{
    public static void Add(IDbConnection connection, IDbTransaction? transaction, int userId, IncomeRewardCategory category, IncomeRewardType type, int amount)
    {
        if (amount <= 0) {
            return;
        }

        connection.Execute("INSERT INTO user_income_rewards (user_id, category, reward_type, amount) VALUES (@userId, @category, @type, @amount) " +
            "ON DUPLICATE KEY UPDATE amount = LEAST(amount + VALUES(amount), 2147483647)", new { userId, category = (byte)category, type = (byte)type, amount }, transaction);
    }
}
