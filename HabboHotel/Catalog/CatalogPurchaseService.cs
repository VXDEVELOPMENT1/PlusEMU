using Plus.HabboHotel.Users.Inventory.Bots;
using Microsoft.Extensions.Logging;
using Plus.Communication.Packets;
using Plus.HabboHotel.Rooms.AI;
using System.Globalization;
using Plus.Communication.Packets.Outgoing.Catalog;
using Plus.Communication.Packets.Outgoing.Inventory.AvatarEffect;
using Plus.Communication.Packets.Outgoing.Inventory.Bots;
using Plus.Communication.Packets.Outgoing.Inventory.Furni;
using Plus.Communication.Packets.Outgoing.Inventory.Pets;
using Plus.Communication.Packets.Outgoing.Inventory.Purse;
using Plus.Communication.Packets.Outgoing.Notifications;
using Plus.Core;
using Plus.Core.Settings;
using Plus.HabboHotel.Achievements;
using Plus.HabboHotel.Badges;
using Plus.HabboHotel.Catalog.BuildersClub;
using Plus.HabboHotel.Catalog.Utilities;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Groups.Forums;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms.Chat.Filter;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Effects;
using Plus.HabboHotel.Habbicons;
using Plus.Communication.Packets.Outgoing.Habbicons;
using Plus.Communication.Packets.Outgoing.Users;
using Plus.HabboHotel.Subscriptions;
using Plus.Plugins;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Catalog;

public sealed record CatalogPurchaseRequest(int PageId, int OfferId, string ExtraData, int Amount);

[Singleton]
public interface ICatalogPurchaseService
{
    Task Purchase(GameClient session, CatalogPurchaseRequest request);
}

public sealed class CatalogPurchaseService : ICatalogPurchaseService
{
    private readonly ICatalogManager _catalogManager;
    private readonly IPlannedShutdown? _plannedShutdown;
    private readonly IHabbiconService _habbicons;
    private readonly IHabbiconAchievementService? _habbiconAchievements;
    private readonly ISettingsManager _settingsManager;
    private readonly IAchievementManager _achievementManager;
    private readonly IItemDataManager _itemManager;
    private readonly IBadgeManager _badgeManager;
    private readonly IItemFactory _itemFactory;
    private readonly ICatalogBotPurchaseStore _botPurchases;
    private readonly IClubMembershipService _clubMemberships;
    private readonly IClubRewards _clubRewards;
    private readonly IRewardTrackManager _rewardTracks;
    private readonly IAvatarEffectStore _avatarEffects;
    private readonly IGroupManager _groups;
    private readonly IGroupForumStore _forums;
    private readonly ICatalogFurniExtraData _furniExtraData;
    private readonly IWordFilterManager _wordFilter;
    private readonly TimeProvider _clock;
    private readonly ILogger<CatalogPurchaseService> _logger;
    private readonly IBuildersClubService? _buildersClub;
    private readonly IGamePlugins? _plugins;
    // Window id the client's club purchase page requests offers for.
    private const int ClubWindow = 1;

    public CatalogPurchaseService(ICatalogManager catalogManager,
        ISettingsManager settingsManager,
        IAchievementManager achievementManager,
        IItemDataManager itemManager,
        IBadgeManager badgeManager,
        IItemFactory itemFactory,
        ICatalogBotPurchaseStore botPurchases,
        IHabbiconService habbicons,
        IClubMembershipService clubMemberships, IClubRewards clubRewards, IRewardTrackManager rewardTracks, IAvatarEffectStore avatarEffects,
        IGroupManager groups, IGroupForumStore forums, ICatalogFurniExtraData furniExtraData, IWordFilterManager wordFilter,
        TimeProvider clock, ILogger<CatalogPurchaseService> logger, IBuildersClubService? buildersClub = null,
        IPlannedShutdown? plannedShutdown = null, IHabbiconAchievementService? habbiconAchievements = null, IGamePlugins? plugins = null)
    {
        _plugins = plugins;
        _plannedShutdown = plannedShutdown;
        _buildersClub = buildersClub;
        _catalogManager = catalogManager;
        _habbicons = habbicons;
        _habbiconAchievements = habbiconAchievements;
        _settingsManager = settingsManager;
        _achievementManager = achievementManager;
        _itemManager = itemManager;
        _badgeManager = badgeManager;
        _itemFactory = itemFactory;
        _botPurchases = botPurchases;
        _clubMemberships = clubMemberships;
        _clubRewards = clubRewards;
        _rewardTracks = rewardTracks;
        _avatarEffects = avatarEffects;
        _groups = groups;
        _forums = forums;
        _furniExtraData = furniExtraData;
        _wordFilter = wordFilter;
        _clock = clock;
        _logger = logger;
    }
    public async Task Purchase(GameClient session, CatalogPurchaseRequest request)
    {
        if (_settingsManager.TryGetValue("catalog.enabled") != "1") {
            session.SendNotification("The hotel managers have disabled the catalogue");

            return;
        }

        var utcNow = _clock.GetUtcNow();
        var pageId = request.PageId;
        var offerId = request.OfferId;
        var extraData = request.ExtraData;
        var amount = request.Amount;

        if (!_catalogManager.TryGetPage(pageId, out var page)) {
            return;
        }

        // Builders Club pages are placed from, never bought from.
        if (!page.CanOpen(session.GetHabbo()) || page.IsBuildersClub) {
            return;
        }

        if (page.Layout is "club_buy" or "vip_buy" or "loyalty_vip_buy") {
            if (amount != 1 || _plannedShutdown?.IsPending == true) {
                session.Send(new PurchaseErrorComposer(PurchaseError.Unavailable));

                return;
            }

            PurchaseClubOffer(session, pageId, offerId, utcNow);

            return;
        }

        if (!page.Offers.TryGetValue(offerId, out var offer) || !offer.Enabled || !offer.CanPurchase(session.GetHabbo())) {
            return;
        }

        if (_plannedShutdown?.IsPending == true && offer.Products.Any(bought => bought.Type is CatalogProductType.Furni
                or CatalogProductType.BuildersClub or CatalogProductType.BuildersClubAddon)) {
            session.Send(new PurchaseErrorComposer(PurchaseError.Unavailable));

            return;
        }

        var product = offer.Product;

        if (product.Type == CatalogProductType.Habbicon) {
            try {
                if (amount != 1 || offer.IsLimited) {
                    throw new HabbiconRejected(HabbiconActionError.InvalidRequest);
                }

                if (WouldSellHabbicon(session.GetHabbo(), offer, product.HabbiconId) && !MayBuy(session, pageId, offerId, offer.LocalizationKey, 1)) {
                    return;
                }

                var change = _habbicons.BuyCatalog(session.GetHabbo(), product.HabbiconId, offer.CostCredits, offer.CostPoints, offer.PointsType);
                HabbiconMessages.Publish(session, change);
                session.Send(new PurchaseOKComposer());
                _plugins?.PurchaseCompleted(session.GetHabbo(), new(pageId, offerId, offer.LocalizationKey, 1, offer.CostCredits, offer.CostPoints, offer.PointsType));
                _habbiconAchievements?.Reconcile(session, change.Snapshot);
            }
            catch (HabbiconRejected rejected) {
                session.Send(new PurchaseErrorComposer((PurchaseError)rejected.Code));
            }
            catch (MySqlConnector.MySqlException exception) {
                _logger.LogError(exception, "Failed to purchase habbicon {HabbiconId}", product.HabbiconId);
                session.Send(new PurchaseErrorComposer(PurchaseError.DeliveryFailed));
            }

            return;
        }

        // Bought products are delivered into the loaded inventory; without it nothing is charged.
        if (session.GetHabbo().Inventory is not { } inventory) {
            return;
        }

        if (amount < 1 || amount > 100 || !ItemUtility.CanSelectAmount(offer)) {
            amount = 1;
        }

        var amountPurchase = product.Amount > 1 ? product.Amount : amount;
        var totalCreditsCost = amount > 1 ? offer.CostCredits * amount - (int)Math.Floor((double)amount / 6) * offer.CostCredits : offer.CostCredits;
        var totalPointsCost = amount > 1 ? offer.CostPoints * amount - (int)Math.Floor((double)amount / 6) * offer.CostPoints : offer.CostPoints;

        if (session.GetHabbo().Credits < totalCreditsCost || session.GetHabbo().Currencies[offer.PointsType] < totalPointsCost) {
            return;
        }

        var limitedEditionSells = 0u;
        var limitedEditionStack = 0u;

        switch (product.Type) {
            case CatalogProductType.Furni when !offer.IsBundle:
                if (_furniExtraData.Read(session, product, extraData, utcNow) is not { } furniExtraData) {
                    return;
                }

                extraData = furniExtraData;
                break;
            case CatalogProductType.Pet:
                if (!PetUtility.TryReadPurchase(extraData, out var petName, out _, out _) || _wordFilter.IsFiltered(petName)) {
                    return;
                }

                break;
            case CatalogProductType.Badge:
                if (inventory.Badges.HasBadge(product.BadgeCode)) {
                    session.Send(new PurchaseErrorComposer(PurchaseError.Rejected));

                    return;
                }

                extraData = "";
                break;
            default:
                extraData = "";
                break;
        }

        var stopped = false;

        bool ChargePurchase(Func<System.Data.IDbConnection, System.Data.IDbTransaction, bool>? deliver = null)
        {
            var soldOut = false;

            if (!offer.CanPurchase(session.GetHabbo())) {
                return false;
            }

            if (!MayBuy(session, pageId, offerId, offer.LocalizationKey, amount)) {
                stopped = true;

                return false;
            }

            if (!_clubRewards.Charge(session.GetHabbo(), totalCreditsCost, totalPointsCost, offer.PointsType, (connection, transaction) =>
            {
                if (!offer.CanPurchase(session.GetHabbo())) {
                    return false;
                }

                if (offer.IsLimited) {
                    if (CatalogLimitedStock.Reserve(connection, transaction, offer.Id) is not { } serial) {
                        soldOut = true;

                        return false;
                    }

                    limitedEditionSells = (uint)serial;
                    limitedEditionStack = offer.LimitedStack;
                }

                return deliver?.Invoke(connection, transaction) ?? true;
            }, ClubRewards.EligibleCatalogPurchase(offer.LocalizationKey))) {
                if (soldOut) {
                    offer.LimitedSells = offer.LimitedStack;
                    session.SendNotification("This item has sold out! You have not been charged.");
                    session.Send(new CatalogUpdatedComposer());
                    session.Send(new PurchaseOKComposer());
                }

                return false;
            }

            if (offer.IsLimited) {
                offer.LimitedSells = Math.Max(offer.LimitedSells, limitedEditionSells);
            }

            if (totalCreditsCost > 0) {
                session.Send(new CreditBalanceComposer(session.GetHabbo().Credits));
            }

            if (totalPointsCost > 0) {
                session.Send(new HabboActivityPointNotificationComposer(session.GetHabbo().Currencies[offer.PointsType], -totalPointsCost, offer.PointsType));
            }

            return true;
        }

        switch (product.Type) {
            case CatalogProductType.Furni: {
                    List<Item> generatedGenericItems = [];

                    if (!ChargePurchase((connection, transaction) =>
                        {
                            generatedGenericItems = offer.IsBundle
                                ? offer.Products.Where(bundled => bundled.Type == CatalogProductType.Furni)
                                    .SelectMany(bundled => FurniDelivery.Create(_itemFactory, connection, transaction, session.GetHabbo(), bundled.Definition!, "", bundled.Amount, 0, 0)).ToList()
                                : FurniDelivery.Create(_itemFactory, connection, transaction, session.GetHabbo(), product.Definition!, extraData, amountPurchase, limitedEditionSells, limitedEditionStack);

                            return generatedGenericItems.Count > 0;
                        })) {
                        return;
                    }

                    foreach (var purchasedItem in generatedGenericItems) {
                        if (inventory.Furniture.AddItem(purchasedItem.ToInventoryItem())) {
                            session.Send(new FurniListNotificationComposer(purchasedItem.Id, 1));
                        }
                    }

                    if (!offer.IsBundle && product.Definition!.InteractionType == InteractionType.GuildForum) {
                        EnableBoughtForum(extraData);
                    }

                    _rewardTracks.Progress(session, RewardTrackActions.BuyFromCatalogue);
                    break;
                }
            case CatalogProductType.Effect: {
                    var habbo = session.GetHabbo();

                    // Effects are loaded at login; without them the bought effect could not be delivered, so nothing is charged.
                    if (habbo.Effects is not { } effects) {
                        return;
                    }

                    var owned = effects.GetEffectNullable(product.EffectId);
                    AvatarEffect? created = null;

                    if (!ChargePurchase((connection, transaction) =>
                        {
                            if (owned != null) {
                                _avatarEffects.AddQuantity(connection, transaction, owned.Id);
                            }
                            else {
                                created = _avatarEffects.Create(connection, transaction, habbo.Id, product.EffectId, 3600);
                            }

                            return true;
                        })) {
                        return;
                    }

                    if (created != null) {
                        effects.TryAdd(created);
                    }
                    else {
                        owned!.Quantity++;
                    }

                    session.Send(new AvatarEffectAddedComposer(product.EffectId, 3600));
                    break;
                }
            case CatalogProductType.Bot: {
                    if (!_catalogManager.TryGetBot((uint)product.BotPresetId, out var botPreset)) {
                        session.SendNotification("Oops! There was an error whilst purchasing this bot. It seems that there is no bot data for the bot!");

                        return;
                    }

                    Bot? bot = null;

                    if (!ChargePurchase((connection, transaction) =>
                        {
                            bot = _botPurchases.Create(connection, transaction, botPreset, session.GetHabbo().Id);

                            return true;
                        })) {
                        return;
                    }

                    inventory.Bots.AddBot(bot!);
                    session.Send(new BotInventoryComposer(BotInventorySnapshot.Capture(inventory.Bots.Bots.Values)));
                    session.Send(new FurniListNotificationComposer((uint)bot!.Id, 5));
                    break;
                }
            // Builders Club membership days and furni limit, bought from the Memberships pages like Habbo Club. The status goes out at once,
            // which is how the client learns the new expiry and limit.
            case CatalogProductType.BuildersClub:
            case CatalogProductType.BuildersClubAddon: {
                    var habbo = session.GetHabbo();

                    if (_buildersClub is not { } buildersClub || !buildersClub.CanBuy(habbo, product)) {
                        session.Send(new PurchaseErrorComposer(PurchaseError.Unavailable));

                        return;
                    }

                    if (!ChargePurchase((connection, transaction) => buildersClub.Deliver(connection, transaction, habbo, product))) {
                        return;
                    }

                    buildersClub.SendStatus(session);
                    break;
                }
            case CatalogProductType.Badge: {
                    if (!ChargePurchase((connection, transaction) => _badgeManager.StoreBadge(connection, transaction, session.GetHabbo(), product.BadgeCode))) {
                        return;
                    }

                    _badgeManager.PublishBadge(session.GetHabbo(), product.BadgeCode);
                    session.Send(new FurniListNotificationComposer(0, 4));
                    break;
                }
            case CatalogProductType.Pet: {
                    if (!PetUtility.TryReadPurchase(extraData, out var petName, out var race, out var color)) {
                        return;
                    }

                    Plus.HabboHotel.Rooms.AI.Pet? pet = null;

                    if (!ChargePurchase((connection, transaction) => (pet = PetUtility.CreatePet(connection, transaction,
                            utcNow, session.GetHabbo().Username, session.GetHabbo().Id, petName, product.PetType, race, color)) != null)) {
                        if (!stopped) {
                            session.SendNotification("Oops! There was an error whilst purchasing this pet.");
                        }

                        return;
                    }

                    inventory.Pets.AddPet(pet!);
                    pet!.RoomId = 0;
                    pet.PlacedInRoom = false;
                    session.Send(new FurniListNotificationComposer((uint)pet.PetId, 3));
                    session.Send(new PetInventoryComposer(PetAppearanceSnapshots.Inventory(inventory.Pets.Pets.Values.ToList())));

                    if (_itemManager.Items.TryGetValue(320, out var petFood)) {
                        var food = _itemFactory.CreateSingleItemNullable(petFood, session.GetHabbo(), "", "")?.ToInventoryItem();

                        if (food != null) {
                            inventory.Furniture.AddItem(food);
                            session.Send(new FurniListNotificationComposer(food.Id, 1));
                        }
                    }

                    _achievementManager.ProgressAchievement(session, "ACH_PetLover", 1);
                    break;
                }
        }

        foreach (var badgeCode in offer.AttachedBadges) {
            if (_badgeManager.Badges.TryGetValue(badgeCode, out var badge) &&
                (string.IsNullOrEmpty(badge.RequiredRight) || session.GetHabbo().Access.Can(badge.RequiredRight))) {
                await _badgeManager.GiveBadge(session.GetHabbo(), badge.Code);
            }
        }

        session.Send(new PurchaseOKComposer(CatalogPurchaseConfirmation.Capture(offer)));
        session.Send(new FurniListUpdateComposer());
        _plugins?.PurchaseCompleted(session.GetHabbo(), new(pageId, offerId, offer.LocalizationKey, amount, totalCreditsCost, totalPointsCost, offer.PointsType));
    }

    // The plugins are asked after the hotel's own checks and before any currency is taken. A stopped purchase ends the buy dialog like a refused one.
    private bool MayBuy(GameClient session, int pageId, int offerId, string offerName, int amount)
    {
        if (_plugins?.Purchasing(session.GetHabbo(), pageId, offerId, offerName, amount) != false) {
            return true;
        }

        session.Send(new PurchaseErrorComposer(PurchaseError.Rejected));

        return false;
    }

    // Only read when a plugin answers the question. BuyCatalog checks again under the wallet lock.
    private bool WouldSellHabbicon(Habbo habbo, CatalogOffer offer, int habbiconId) =>
        _plugins?.Asks(PluginQuestion.Purchasing) == true && !habbo.WalletClosed
        && offer.CostCredits >= 0 && offer.CostPoints >= 0 && ActivityPointType.IsValid(offer.PointsType)
        && habbo.Credits >= offer.CostCredits && habbo.Currencies[offer.PointsType] >= offer.CostPoints
        && _habbicons.Load(habbo.Id).RequireItem(habbiconId).State == HabbiconState.NotOwned;

    // Buying a group's first forum terminal is what gives the group its forum.
    private void EnableBoughtForum(string extraData)
    {
        if (int.TryParse(extraData, NumberStyles.None, CultureInfo.InvariantCulture, out var groupId) && _groups.TryGetGroup(groupId, out var group)
            && !group.ForumEnabled && _forums.Enable(groupId)) {
            group.ForumEnabled = true;
        }
    }

    private void PurchaseClubOffer(GameClient session, int pageId, int offerId, DateTimeOffset utcNow)
    {
        var habbo = session.GetHabbo();
        DateTimeOffset? expiry = null;

        // A purchase runs only for an offer that the hotel would sell when the plugins are asked, so every purchase was asked about.
        if (_catalogManager.TryGetClubOffer(offerId, out var offer) && ClubMembershipService.WouldSell(habbo, offer, gift: false)) {
            if (!MayBuy(session, pageId, offer.Id, offer.Name, 1)) {
                return;
            }

            expiry = _clubMemberships.Purchase(habbo, offer);
        }

        // A purchase only happened for a found offer, so either check alone means nothing was bought.
        if (expiry == null || offer == null) {
            session.Send(new PurchaseErrorComposer(PurchaseError.Unavailable));

            return;
        }

        if (offer.Credits > 0) {
            session.Send(new CreditBalanceComposer(habbo.Credits));
        }

        if (offer.Points > 0) {
            session.Send(new HabboActivityPointNotificationComposer(habbo.Currencies[offer.PointsType], -offer.Points, offer.PointsType));
        }

        session.Send(new PurchaseOKComposer());
        _plugins?.PurchaseCompleted(habbo, new(pageId, offer.Id, offer.Name, 1, offer.Credits, offer.Points, offer.PointsType));
        var membershipEnd = expiry.Value;
        // The client caches offers; resend them so the next confirmation shows the new end date.
        session.Send(new HabboClubOffersComposer(ClubOfferSnapshotFactory.Capture(_catalogManager.ClubOffers, ClubWindow, membershipEnd, utcNow)));
        session.Send(new ScrSendUserInfoComposer(ClubStatusSnapshot.Capture(habbo.Access, ClubStatusSnapshot.PurchaseResponse)));
        _achievementManager.ProgressAchievement(session, ClubAchievement.Group, offer.Days);
    }
}
