using Plus.Communication.Packets.Outgoing.Inventory.Purse;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users;

namespace Plus.HabboHotel.Catalog.Marketplace;

public interface IMarketplaceRedemptionService
{
    void Redeem(GameClient session);
}

public sealed class MarketplaceRedemptionService(IMarketplaceOfferStore store) : IMarketplaceRedemptionService
{
    public void Redeem(GameClient session)
    {
        var habbo = session.GetHabbo();

        lock (habbo.WalletSync) {
            // A wallet saved for shutdown cannot receive credits; the sold offers stay queued for the next login.
            if (habbo.WalletClosed) {
                return;
            }

            if (RedeemSold(store, habbo)) {
                session.Send(new CreditBalanceComposer(habbo.Credits));
            }
        }
    }

    // The caller holds the wallet lock and has checked that the wallet is open.
    internal static bool RedeemSold(IMarketplaceOfferStore store, Habbo habbo)
    {
        // The store commits the claim only if the wallet can hold the total, so no sale is removed without being paid.
        if (MarketplaceCommit.Guard(habbo, () => store.ClaimSold(habbo.Id, owed => CreditBalance.AddToBalance(habbo.Credits, owed)), null) is not { } credits) {
            return false;
        }

        habbo.Credits = credits;

        return true;
    }
}
