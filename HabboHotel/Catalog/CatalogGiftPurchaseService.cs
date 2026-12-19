using Microsoft.Extensions.Logging;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Outgoing.Catalog;
using Plus.Communication.Packets.Outgoing.Inventory.Furni;
using Plus.Communication.Packets.Outgoing.Inventory.Purse;
using Plus.Communication.Packets.Outgoing.Notifications;
using Plus.Core;
using Plus.Core.Settings;
using Plus.HabboHotel.Achievements;
using Plus.HabboHotel.Catalog.Utilities;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Subscriptions;
using Plus.HabboHotel.Users.Inventory.Furniture;
using Plus.Plugins;
using Plus.Utilities;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Catalog;

public sealed record CatalogGiftPurchaseRequest(
    int PageId,
    int OfferId,
    string ExtraData,
    string RecipientName,
    string Message,
    int SpriteId,
    int BoxId,
    int RibbonId,
    bool ShowUsername);

[Singleton]
public interface ICatalogGiftPurchaseService
{
    Task Purchase(GameClient session, CatalogGiftPurchaseRequest request);
}

public sealed class CatalogGiftPurchaseService : ICatalogGiftPurchaseService
{
    // The gift card's message box takes 140 characters.
    private const int MaxMessageLength = 140;

    private readonly ICatalogManager _catalogManager;
    private readonly IPlannedShutdown? _plannedShutdown;
    private readonly ISettingsManager _settingsManager;
    private readonly IItemDataManager _itemManager;
    private readonly IAchievementManager _achievementManager;
    private readonly IGameClientManager _gameClientManager;
    private readonly IQuestManager _questManager;
    private readonly IClubMembershipService _clubMemberships;
    private readonly IClubRewards _clubRewards;
    private readonly ICatalogGiftStore _giftStore;
    private readonly ICatalogFurniExtraData _furniExtraData;
    private readonly TimeProvider _clock;
    private readonly ILogger<CatalogGiftPurchaseService> _logger;
    private readonly IGamePlugins? _plugins;

    public CatalogGiftPurchaseService(ICatalogManager catalogManager,
        ISettingsManager settingsManager,
        IItemDataManager itemManager,
        IAchievementManager achievementManager,
        IGameClientManager gameClientManager,
        IQuestManager questManager,
        IClubMembershipService clubMemberships,
        IClubRewards clubRewards,
        ICatalogGiftStore giftStore,
        ICatalogFurniExtraData furniExtraData,
        TimeProvider clock,
        ILogger<CatalogGiftPurchaseService> logger,
        IPlannedShutdown? plannedShutdown = null, IGamePlugins? plugins = null)
    {
        _plugins = plugins;
        _plannedShutdown = plannedShutdown;
        _catalogManager = catalogManager;
        _settingsManager = settingsManager;
        _itemManager = itemManager;
        _achievementManager = achievementManager;
        _gameClientManager = gameClientManager;
        _questManager = questManager;
        _clubMemberships = clubMemberships;
        _clubRewards = clubRewards;
        _giftStore = giftStore;
        _furniExtraData = furniExtraData;
        _clock = clock;
        _logger = logger;
    }

    // The client keeps its gift dialog busy until it receives a purchase outcome, so every rejection must answer it.
    private Task Reject(GameClient session, string reason, params object?[] args)
    {
        _logger.LogWarning("Gift purchase by user {UserId} rejected: " + reason, [session.GetHabbo().Id, .. args]);
        session.Send(new PurchaseErrorComposer(PurchaseError.Unavailable));

        return Task.CompletedTask;
    }

    public Task Purchase(GameClient session, CatalogGiftPurchaseRequest request)
    {
        var utcNow = _clock.GetUtcNow();
        var pageId = request.PageId;
        var itemId = request.OfferId;
        var data = request.ExtraData;
        var giftUser = StringCharFilter.Escape(request.RecipientName);
        var spriteId = request.SpriteId;
        var boxId = request.BoxId;
        var ribbonId = request.RibbonId;

        if (_plannedShutdown?.IsPending == true) {
            return Reject(session, "a shutdown is pending");
        }

        if (_settingsManager.TryGetValue("room.item.gifts.enabled") != "1") {
            session.SendNotification("The hotel managers have disabled gifting");

            return Reject(session, "gifting is disabled");
        }

        if (!_catalogManager.TryGetPage(pageId, out var page)) {
            return Reject(session, "catalogue page {PageId} not found", pageId);
        }

        if (!page.CanOpen(session.GetHabbo()) || page.IsBuildersClub) {
            return Reject(session, "catalogue page {PageId} is not available to the user", pageId);
        }

        if (page.Layout is "club_buy" or "vip_buy" or "loyalty_vip_buy") {
            var receiver = _gameClientManager.GetClientByUsername(giftUser)?.GetHabbo();

            if (receiver == null || receiver.Id == session.GetHabbo().Id || !receiver.AllowGifts ||
                !_catalogManager.TryGetClubOffer(itemId, out var offer) || !offer.Giftable ||
                !ClubMembershipService.WouldSell(session.GetHabbo(), offer, gift: true) || _plugins?.Purchasing(session.GetHabbo(), pageId, offer.Id, offer.Name, 1) == false ||
                _clubMemberships.Purchase(session.GetHabbo(), offer, receiver.Id) == null) {
                session.Send(new PurchaseErrorComposer(PurchaseError.Unavailable));

                return Task.CompletedTask;
            }

            session.Send(new CreditBalanceComposer(session.GetHabbo().Credits));

            if (offer.Points > 0) {
                session.Send(new HabboActivityPointNotificationComposer(session.GetHabbo().Currencies[offer.PointsType], -offer.Points, offer.PointsType));
            }

            session.Send(new PurchaseOKComposer());
            _plugins?.PurchaseCompleted(session.GetHabbo(), new(pageId, offer.Id, offer.Name, 1, offer.Credits, offer.Points, offer.PointsType));

            return Task.CompletedTask;
        }

        if (!page.Offers.TryGetValue(itemId, out var item) || !item.Enabled) {
            return Reject(session, "offer {OfferId} not found or disabled on page {PageId}", itemId, pageId);
        }

        if (!item.CanPurchase(session.GetHabbo())) {
            return Reject(session, "offer {OfferId} cannot be purchased by the user", itemId);
        }

        // Only a single piece of furniture can be wrapped, so the offer's definition is known from here on.
        if (!ItemUtility.CanGiftItem(item)) {
            return Reject(session, "offer {OfferId} cannot be gifted", itemId);
        }

        var definition = item.Definition!;

        // Group furni stay giftable in the catalogue, but the purchase is always refused.
        if (GuildFurnitureAppearance.IsGuildFurni(definition)) {
            return Reject(session, "group furni offer {OfferId} cannot be gifted", itemId);
        }

        if (!_itemManager.Gifts.TryGetValue(spriteId, out var presentId) || !_itemManager.Items.TryGetValue(presentId, out var presentData) || presentData.InteractionType != InteractionType.Gift) {
            return Reject(session, "gift wrapper sprite {SpriteId} is not a configured gift box", spriteId);
        }

        if (session.GetHabbo().Credits < item.CostCredits) {
            session.Send(new PresentDeliverErrorComposer(true, false));

            return Task.CompletedTask;
        }

        if (session.GetHabbo().Currencies[item.PointsType] < item.CostPoints) {
            session.Send(new PresentDeliverErrorComposer(false, true));

            return Task.CompletedTask;
        }

        var habbo = _gameClientManager.GetClientByUsername(giftUser)?.GetHabbo();

        if (habbo == null) {
            session.Send(new GiftWrappingErrorComposer());

            return Task.CompletedTask;
        }

        if (habbo.Id == session.GetHabbo().Id) {
            return Reject(session, "users cannot gift to themselves");
        }

        if (!habbo.AllowGifts) {
            session.SendNotification("Oops, this user doesn't allow gifts to be sent to them!");

            return Reject(session, "recipient {RecipientId} does not accept gifts", habbo.Id);
        }

        var sender = session.GetHabbo();

        lock (sender.GiftPurchaseSync) {
            if (sender.LastGiftPurchasedAt is { } lastPurchase && utcNow - lastPurchase <= TimeSpan.FromSeconds(15)) {
                session.SendNotification("You're purchasing gifts too fast! Please wait 15 seconds!");
                sender.GiftPurchasingWarnings += 1;

                if (sender.GiftPurchasingWarnings >= 25) {
                    sender.SessionGiftBlocked = true;
                }

                return Reject(session, "throttled, {Warnings} warnings", sender.GiftPurchasingWarnings);
            }

            if (sender.SessionGiftBlocked) {
                return Reject(session, "gifting is blocked for this session");
            }

            var giftMessage = _furniExtraData.ReadText(session, request.Message.Replace(Convert.ToChar(5), ' '), MaxMessageLength, allowBreaks: false);
            var extra_data = GiftWrap.PresentData(giftUser, giftMessage, sender.Id, definition.Id, spriteId, boxId, ribbonId, sender.Username, sender.Look, definition.ItemName);

            if (_furniExtraData.Read(session, item.Product, data, utcNow) is not { } itemExtraData) {
                return Reject(session, "extra data {ExtraData} is not valid for offer {OfferId}", data, itemId);
            }

            // Only this buyer's gift purchases wait on the lock while the plugins answer.
            if (_plugins?.Purchasing(sender, pageId, item.Id, item.LocalizationKey, 1) == false) {
                return Reject(session, "a plugin stopped the purchase");
            }

            Plus.HabboHotel.Users.Inventory.Furniture.InventoryItem? giveItem = null;

            if (!_clubRewards.Charge(session.GetHabbo(), item.CostCredits, item.CostPoints, item.PointsType, (connection, transaction) =>
            {
                if (!item.CanPurchase(session.GetHabbo())) {
                    return false;
                }

                giveItem = _giftStore.Create(connection, transaction, habbo.Id, presentData, definition,
                    extra_data, itemExtraData);

                return true;
            }, ClubRewards.EligibleCatalogPurchase(item.LocalizationKey))) {
                session.Send(new PurchaseErrorComposer(PurchaseError.Unavailable));

                return Task.CompletedTask;
            }

            if (giveItem != null) {
                var receiver = _gameClientManager.GetClientByUserId(habbo.Id);

                if (receiver != null) {
                    // The gift is already stored; an inventory that is not loaded picks it up from the database later.
                    receiver.GetHabbo().Inventory?.Furniture.AddItem(giveItem);
                    receiver.Send(new FurniListNotificationComposer(giveItem.Id, 1));
                    receiver.Send(new PurchaseOKComposer());
                    receiver.Send(new FurniListAddComposer(InventoryItemSnapshot.Capture(giveItem)));
                    receiver.Send(new FurniListUpdateComposer());
                }

                if (habbo.Id != session.GetHabbo().Id) {
                    _achievementManager.ProgressAchievement(session, "ACH_GiftGiver", 1);

                    if (receiver != null) {
                        _achievementManager.ProgressAchievement(receiver, "ACH_GiftReceiver", 1);
                    }

                    _questManager.ProgressUserQuest(session, QuestType.GiftOthers);
                }
            }

            session.Send(new PurchaseOKComposer(CatalogPurchaseConfirmation.Capture(item, new CatalogProduct { Type = CatalogProductType.Furni, Definition = presentData })));

            if (item.CostCredits > 0) {
                session.Send(new CreditBalanceComposer(session.GetHabbo().Credits));
            }

            if (item.CostPoints > 0) {
                session.Send(new HabboActivityPointNotificationComposer(session.GetHabbo().Currencies[item.PointsType], -item.CostPoints, item.PointsType));
            }

            sender.LastGiftPurchasedAt = utcNow;
            _plugins?.PurchaseCompleted(sender, new(pageId, item.Id, item.LocalizationKey, 1, item.CostCredits, item.CostPoints, item.PointsType));

            return Task.CompletedTask;
        }
    }
}
