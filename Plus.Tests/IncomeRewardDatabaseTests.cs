using Dapper;
using MySqlConnector;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Catalog.Marketplace;
using Plus.HabboHotel.Earnings;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

[Collection("ClubDatabase")]
public sealed class IncomeRewardDatabaseTests : IDisposable
{
    private const int User = 957021, Other = 957022;
    private readonly HabbiconDatabaseTests.TestDatabase _database;
    private readonly IncomeRewardService _service;
    private readonly Habbo _habbo;
    private readonly List<(uint Header, byte[] Body)> _sent;

    public IncomeRewardDatabaseTests()
    {
        var connection = Environment.GetEnvironmentVariable(ClubDatabaseFactAttribute.Variable)!;

        if (!new MySqlConnectionStringBuilder(connection).Database.StartsWith("task_acl_tests_", StringComparison.Ordinal)) {
            throw new InvalidOperationException("Disposable database required.");
        }

        _database = new(connection);
        Clean();
        Sql("INSERT INTO users (id, username, auth_ticket, credits) VALUES (957021, 'vault_test', '', 1000), (957022, 'vault_other', '', 0); " +
            "INSERT INTO user_currencies (user_id, type, amount) VALUES (957021, 0, 10)");
        _habbo = new Habbo { Id = User, Username = "vault_test", Credits = 1000, Duckets = 10 };
        var (client, sent) = HabbiconTestSupport.Client(_habbo);
        _sent = sent;
        _habbo.Client = client;
        _service = new(_database, new MarketplaceOfferStore(_database));
    }

    [ClubDatabaseFact]
    public void AddedRewardsAddUpPerCategoryAndType()
    {
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 10);
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 4);
        Add(IncomeRewardCategory.Achievements, IncomeRewardType.Duckets, 20);
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 99, Other);

        Assert.Equal(new IncomeReward[] { new(IncomeRewardCategory.Achievements, IncomeRewardType.Duckets, 20), new(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14) },
            _service.Pending(User).OrderBy(reward => reward.Category));
    }

    [ClubDatabaseFact]
    public void ANewUserHasNothingPending() => Assert.Empty(_service.Pending(User));

    [ClubDatabaseFact]
    public void SoldMarketplaceOffersArePendingMarketplaceCredits()
    {
        Offer(30, sold: true);
        Offer(12, sold: true);
        Offer(500, sold: false);

        Assert.Equal(new IncomeReward(IncomeRewardCategory.Marketplace, IncomeRewardType.Credits, 42), Assert.Single(_service.Pending(User)));
    }

    [ClubDatabaseFact]
    public void ClaimingOneCategoryPaysOnlyThatCategory()
    {
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14);
        Add(IncomeRewardCategory.Achievements, IncomeRewardType.Duckets, 20);

        Assert.True(_service.Claim(_habbo, IncomeRewardCategory.HabboClub));

        Assert.Equal(1014, _habbo.Credits);
        Assert.Equal(1014, Scalar("SELECT credits FROM users WHERE id = 957021"));
        Assert.Equal(10, _habbo.Duckets);
        Assert.Equal(new IncomeReward(IncomeRewardCategory.Achievements, IncomeRewardType.Duckets, 20), Assert.Single(_service.Pending(User)));
        Assert.Contains(_sent, packet => packet.Header == ServerPacketHeader.CreditBalanceComposer);
    }

    [ClubDatabaseFact]
    public void ClaimingDucketsPaysTheDucketWallet()
    {
        Add(IncomeRewardCategory.Achievements, IncomeRewardType.Duckets, 20);

        Assert.True(_service.Claim(_habbo, IncomeRewardCategory.Achievements));

        Assert.Equal(30, _habbo.Duckets);
        Assert.Equal(30, Scalar("SELECT amount FROM user_currencies WHERE user_id = 957021 AND type = 0"));
        Assert.Empty(_service.Pending(User));
        Assert.Contains(_sent, packet => packet.Header == ServerPacketHeader.HabboActivityPointNotificationComposer);
    }

    [ClubDatabaseFact]
    public void ClaimingAllPaysEveryCategoryAndTheSoldMarketplaceOffers()
    {
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14);
        Add(IncomeRewardCategory.Achievements, IncomeRewardType.Duckets, 20);
        Offer(30, sold: true);

        Assert.True(_service.Claim(_habbo, null));

        Assert.Equal(1044, _habbo.Credits);
        Assert.Equal(1044, Scalar("SELECT credits FROM users WHERE id = 957021"));
        Assert.Equal(30, _habbo.Duckets);
        Assert.Empty(_service.Pending(User));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM catalog_marketplace_offers WHERE user_id = 957021"));
    }

    [ClubDatabaseFact]
    public void ClaimingTheMarketplaceRowRedeemsTheSoldOffers()
    {
        Offer(30, sold: true);
        Offer(500, sold: false);

        Assert.True(_service.Claim(_habbo, IncomeRewardCategory.Marketplace));

        Assert.Equal(1030, _habbo.Credits);
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM catalog_marketplace_offers WHERE user_id = 957021"));
        Assert.Empty(_service.Pending(User));
    }

    [ClubDatabaseFact]
    public void ClaimingAnEmptyCategoryPaysNothing()
    {
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14);

        Assert.False(_service.Claim(_habbo, IncomeRewardCategory.DailyGift));

        Assert.Equal(1000, _habbo.Credits);
        Assert.Single(_service.Pending(User));
        Assert.Empty(_sent);
    }

    [ClubDatabaseFact]
    public void ClaimingWithNothingPendingPaysNothing() => Assert.False(_service.Claim(_habbo, null));

    [ClubDatabaseFact]
    public void AClaimThatWouldOverflowTheWalletKeepsTheReward()
    {
        Sql("UPDATE users SET credits = 2147483640 WHERE id = 957021");
        _habbo.Credits = 2147483640;
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14);

        Assert.False(_service.Claim(_habbo, IncomeRewardCategory.HabboClub));

        Assert.Equal(2147483640, _habbo.Credits);
        Assert.Equal(2147483640, Scalar("SELECT credits FROM users WHERE id = 957021"));
        Assert.Single(_service.Pending(User));
    }

    [ClubDatabaseFact]
    public void AClosedWalletClaimsNothing()
    {
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14);
        _habbo.CurrencyPersistenceUncertain = true;

        Assert.False(_service.Claim(_habbo, null));

        Assert.Equal(1000, Scalar("SELECT credits FROM users WHERE id = 957021"));
        Assert.Single(_service.Pending(User));
    }

    [ClubDatabaseFact]
    public async Task ConcurrentClaimsPayOnce()
    {
        Add(IncomeRewardCategory.HabboClub, IncomeRewardType.Credits, 14);

        var results = await Task.WhenAll(Task.Run(() => _service.Claim(_habbo, null)), Task.Run(() => _service.Claim(_habbo, IncomeRewardCategory.HabboClub)));

        Assert.Single(results, paid => paid);
        Assert.Equal(1014, _habbo.Credits);
        Assert.Equal(1014, Scalar("SELECT credits FROM users WHERE id = 957021"));
    }

    private void Add(IncomeRewardCategory category, IncomeRewardType type, int amount, int user = User)
    {
        using var connection = _database.Connection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        IncomeRewardStore.Add(connection, transaction, user, category, type, amount);
        transaction.Commit();
    }

    private void Offer(int price, bool sold) =>
        Sql("INSERT INTO catalog_marketplace_offers (item_id, user_id, asking_price, total_price, public_name, sprite_id, state, extra_data, furni_id) " +
            $"SELECT MIN(id), 957021, {price}, {price + 1}, 'chair', 1, '{(sold ? 2 : 1)}', '', 0 FROM furniture");

    private void Sql(string sql)
    {
        using var connection = _database.Connection();
        connection.Execute(sql);
    }

    private long Scalar(string sql)
    {
        using var connection = _database.Connection();

        return connection.ExecuteScalar<long>(sql);
    }

    private void Clean() => Sql("DELETE FROM user_income_rewards WHERE user_id IN (957021, 957022); DELETE FROM catalog_marketplace_offers WHERE user_id = 957021; " +
        "DELETE FROM marketplace_operations WHERE user_id = 957021; DELETE FROM user_currencies WHERE user_id = 957021; DELETE FROM users WHERE id IN (957021, 957022)");

    public void Dispose() => Clean();
}
