using System.Data;
using System.Reflection;
using Plus.Communication.Packets.Incoming.Catalog;
using Plus.Communication.Packets.Outgoing;
using Plus.Core;
using Plus.Core.Settings;
using Plus.HabboHotel.Achievements;
using Plus.HabboHotel.Catalog;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms.Chat.Filter;
using Plus.HabboHotel.Subscriptions;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Inventory;
using Plus.HabboHotel.Users.Inventory.Badges;
using Plus.HabboHotel.Users.Inventory.Bots;
using Plus.HabboHotel.Users.Inventory.Furniture;
using Plus.HabboHotel.Users.Inventory.Pets;
using Plus.Plugin.Protocol;
using Plus.Plugins;
using Plus.Tests.Plugins;
using Xunit;

namespace Plus.Tests;

public sealed class CatalogGiftPurchaseServiceTests
{
    [Fact]
    public async Task HandlerDecodesCompletePrimitiveRequest()
    {
        var service = new RecordingService();
        var (client, _) = HabbiconTestSupport.Client(Habbo(1, "sender"));

        await new PurchaseFromCatalogAsGiftEvent(service).Parse(client,
            HabbiconTestSupport.Incoming(1, 2, "data", "recipient", "message", 3, 4, 5, true));

        Assert.Equal(new CatalogGiftPurchaseRequest(1, 2, "data", "recipient", "message", 3, 4, 5, true), service.Request);
    }

    [Fact]
    public async Task DisabledCatalogDoesNotResolveRecipientOrCharge()
    {
        var context = CreateContext(enabled: false);

        await context.Service.Purchase(context.SenderClient, Request());

        Assert.Equal(0, context.Rewards.Charges);
        Assert.Equal(0, context.Clients.Lookups);
    }

    [Fact]
    public async Task SelfAndUnknownRecipientsAreDeniedWithoutCharge()
    {
        var self = CreateContext(recipientIsSender: true);
        await self.Service.Purchase(self.SenderClient, Request(recipient: "sender"));
        Assert.Equal(0, self.Rewards.Charges);
        Assert.Contains(self.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseErrorComposer);

        var missing = CreateContext(missingRecipient: true);
        await missing.Service.Purchase(missing.SenderClient, Request());
        Assert.Equal(0, missing.Rewards.Charges);
        Assert.Contains(missing.SenderPackets, packet => packet.Header == ServerPacketHeader.GiftWrappingErrorComposer);

        var privateRecipient = CreateContext(recipientAllowsGifts: false);
        await privateRecipient.Service.Purchase(privateRecipient.SenderClient, Request());
        Assert.Equal(0, privateRecipient.Rewards.Charges);
        Assert.Empty(Assert.IsType<InventoryComponent>(privateRecipient.Recipient.Inventory).Furniture.AllItems);
    }

    [Fact]
    public async Task InsufficientBalanceAndExactThrottleBoundaryDoNotPersist()
    {
        var poor = CreateContext();
        poor.Sender.Credits = 9;
        await poor.Service.Purchase(poor.SenderClient, Request());
        Assert.Equal(0, poor.Store.Creates);
        Assert.Contains(poor.SenderPackets, packet => packet.Header == ServerPacketHeader.PresentDeliverErrorComposer);

        var throttled = CreateContext();
        throttled.Sender.LastGiftPurchasedAt = throttled.Clock.Now.AddSeconds(-15);
        await throttled.Service.Purchase(throttled.SenderClient, Request());
        Assert.Equal(0, throttled.Store.Creates);
        Assert.Equal(1, throttled.Sender.GiftPurchasingWarnings);
        Assert.Contains(throttled.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseErrorComposer);
    }

    [Fact]
    public async Task FurnitureOfferWithAnAttachedBadgeCannotLoseTheBadgeThroughGifting()
    {
        var context = CreateContext(attachedBadge: "ACH_Bonus");
        await context.Service.Purchase(context.SenderClient, Request());
        Assert.Equal(0, context.Rewards.Charges);
        Assert.Equal(0, context.Store.Creates);
        Assert.Equal(0, context.Clients.Lookups);
        Assert.Equal(100, context.Sender.Credits);
        Assert.Empty(Assert.IsType<InventoryComponent>(context.Recipient.Inventory).Furniture.AllItems);
        Assert.Contains(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseErrorComposer);
        Assert.Empty(context.RecipientPackets);
    }

    [Fact]
    public async Task OrdinaryGiftPersistsBeforePublishingRecipientInventory()
    {
        var context = CreateContext();

        await context.Service.Purchase(context.SenderClient, Request());

        Assert.Equal(1, context.Store.Creates);
        Assert.Equal(90, context.Sender.Credits);
        Assert.Equal(context.Clock.Now, context.Sender.LastGiftPurchasedAt);
        Assert.NotNull(Assert.IsType<InventoryComponent>(context.Recipient.Inventory).Furniture.GetItem(700));
        Assert.Contains(context.RecipientPackets, packet => packet.Header == ServerPacketHeader.FurniListAddComposer);
        Assert.Contains(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseOKComposer);
    }

    [Fact]
    public async Task StoreFailureLeavesWalletInventoryThrottleAndPacketsUnchanged()
    {
        var context = CreateContext(storeFails: true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.Purchase(context.SenderClient, Request()));

        Assert.Equal(100, context.Sender.Credits);
        Assert.Null(context.Sender.LastGiftPurchasedAt);
        Assert.Empty(Assert.IsType<InventoryComponent>(context.Recipient.Inventory).Furniture.AllItems);
        Assert.Empty(context.RecipientPackets);
        Assert.Empty(context.SenderPackets);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingShutdownRefusesFurniAndClubGiftsWithoutChargingOrDelivering(bool club)
    {
        var context = CreateContext(club: club, plannedShutdown: TestPlannedShutdown.Pending);

        await new PurchaseFromCatalogAsGiftEvent(context.Service).Parse(context.SenderClient,
            HabbiconTestSupport.Incoming(1, 2, "", "recipient", "hello", 3, 4, 5, true));

        var refusal = Assert.Single(context.SenderPackets);
        Assert.Equal(ServerPacketHeader.PurchaseErrorComposer, refusal.Header);
        Assert.Equal(0, new Plus.Communication.Flash.FlashIncomingPacket { Buffer = refusal.Payload }.ReadInt());
        Assert.Equal(0, context.Rewards.Charges);
        Assert.Equal(0, context.Memberships.Purchases);
        Assert.Equal(0, context.Store.Creates);
        Assert.Equal(100, context.Sender.Credits);
        Assert.Empty(Assert.IsType<InventoryComponent>(context.Recipient.Inventory).Furniture.AllItems);
        Assert.Empty(context.RecipientPackets);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WithoutAPendingShutdownFurniAndClubGiftsAreBought(bool club)
    {
        var context = CreateContext(club: club, plannedShutdown: TestPlannedShutdown.None);

        await new PurchaseFromCatalogAsGiftEvent(context.Service).Parse(context.SenderClient,
            HabbiconTestSupport.Incoming(1, 2, "", "recipient", "hello", 3, 4, 5, true));

        Assert.Equal(90, context.Sender.Credits);
        Assert.Contains(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseOKComposer);
        Assert.DoesNotContain(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseErrorComposer);
    }

    [Theory]
    [InlineData(InteractionType.GuildItem, "631490")]
    [InlineData(InteractionType.GuildItem, "")]
    [InlineData(InteractionType.GuildGate, "631490")]
    [InlineData(InteractionType.GuildForum, "631490")]
    public async Task GroupFurniCannotBeGifted(InteractionType groupFurni, string groupId)
    {
        var context = CreateContext(contentType: groupFurni);

        await context.Service.Purchase(context.SenderClient, Request(extraData: groupId));

        var refusal = Assert.Single(context.SenderPackets);
        Assert.Equal(ServerPacketHeader.PurchaseErrorComposer, refusal.Header);
        Assert.Equal(0, new Plus.Communication.Flash.FlashIncomingPacket { Buffer = refusal.Payload }.ReadInt());
        Assert.Equal(0, context.Rewards.Charges);
        Assert.Equal(0, context.Store.Creates);
        Assert.Equal(0, context.Clients.Lookups);
        Assert.Equal(100, context.Sender.Credits);
        Assert.Empty(context.RecipientPackets);
    }

    [Theory]
    [InlineData(InteractionType.VendingMachine, "client data")]
    [InlineData(InteractionType.MusicDisc, "7")]
    [InlineData(InteractionType.MonsterplantSeed, "12")]
    [InlineData(InteractionType.Lovelock, "1;sender;recipient")]
    public async Task GiftedFurniStartsWithTheDataOfANormalPurchase(InteractionType interaction, string clientData)
    {
        var context = CreateContext(contentType: interaction);

        await context.Service.Purchase(context.SenderClient, Request(extraData: clientData));

        Assert.Equal(1, context.Store.Creates);
        Assert.Equal("", context.Store.ContentExtraData);
    }

    [Theory]
    [InlineData("0,133,255", "0,133,255")]
    [InlineData("1,2,3", "255,255,255")]
    [InlineData("", "255,255,255")]
    public async Task GiftedRecolorableKeepsOnlyAColourFromTheClassPalette(string clientData, string stored)
    {
        var context = CreateContext(contentType: InteractionType.Recolorable, itemName: "bc_block_0_recolorable");

        await context.Service.Purchase(context.SenderClient, Request(extraData: clientData));

        Assert.Equal(stored, context.Store.ContentExtraData);
    }

    [Theory]
    [InlineData("well done", "well done")]
    [InlineData("line one\nline two", "line one\nline two")]
    [InlineData("a\u0001b\u007Fc", "abc")]
    [InlineData("you badword", "you bobba")]
    public async Task TrophyTextIsEscapedAndFiltered(string text, string stored)
    {
        var context = CreateContext(contentType: InteractionType.Trophy);

        await context.Service.Purchase(context.SenderClient, Request(extraData: text));

        Assert.Equal($"sender\t3-2-2040\t{stored}", context.Store.ContentExtraData);
    }

    [Fact]
    public async Task TrophyTextIsCutAtTheInscriptionLimit()
    {
        var context = CreateContext(contentType: InteractionType.Trophy);

        await context.Service.Purchase(context.SenderClient, Request(extraData: new string('T', 600)));

        Assert.Equal($"sender\t3-2-2040\t{new string('T', 300)}", context.Store.ContentExtraData);
    }

    [Fact]
    public async Task BuyerWhoMayBypassTheFilterKeepsAnUnfilteredTrophyText()
    {
        var context = CreateContext(contentType: InteractionType.Trophy);
        context.Sender.Access = UserAccess.Create([], [new(PermissionKeys.ChatFilterBypass, false)]);

        await context.Service.Purchase(context.SenderClient, Request(extraData: "you badword"));

        Assert.Equal("sender\t3-2-2040\tyou badword", context.Store.ContentExtraData);
    }

    [Fact]
    public async Task GiftedBadgeDisplayNeedsABadgeTheBuyerOwns()
    {
        var context = CreateContext(contentType: InteractionType.BadgeDisplay);

        await context.Service.Purchase(context.SenderClient, Request(extraData: "ADM"));

        Assert.Equal(0, context.Rewards.Charges);
        Assert.Equal(0, context.Store.Creates);
        Assert.Equal(100, context.Sender.Credits);
        Assert.Contains(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseErrorComposer);
        Assert.Empty(context.RecipientPackets);
    }

    [Theory]
    [InlineData("hello", "hello")]
    [InlineData("you badword", "you bobba")]
    [InlineData("line one\nline two", "line one line two")]
    [InlineData("a\u0005b\u0001c", "a bc")]
    public async Task GiftMessageIsEscapedAndFiltered(string message, string stored)
    {
        var context = CreateContext();

        await context.Service.Purchase(context.SenderClient, Request(message: message));

        Assert.Equal(GiftWrap.PresentData("recipient", stored, 1, 50, 3, 4, 5, "sender", "", "chair"), context.Store.PresentExtraData);
    }

    [Fact]
    public async Task AGiftStoresTheSenderNameFigureAndProductCode()
    {
        var context = CreateContext(itemName: "rare_dragonlamp");
        context.Sender.Look = "hd-180-1.ch-210-66";

        await context.Service.Purchase(context.SenderClient, Request(message: "hi"));

        Assert.Equal("recipient\u0005hi\u00051\u000550\u00053\u00054\u00055\u0005sender\u0005hd-180-1.ch-210-66\u0005rare_dragonlamp", context.Store.PresentExtraData);
    }

    [Fact]
    public async Task GiftMessageIsCutAtTheGiftCardLimit()
    {
        var context = CreateContext();

        await context.Service.Purchase(context.SenderClient, Request(message: new string('M', 600)));

        Assert.Equal(GiftWrap.PresentData("recipient", new string('M', 140), 1, 50, 3, 4, 5, "sender", "", "chair"), context.Store.PresentExtraData);
    }

    [Fact]
    public async Task BuyerWhoMayBypassTheFilterKeepsAnUnfilteredGiftMessage()
    {
        var context = CreateContext();
        context.Sender.Access = UserAccess.Create([], [new(PermissionKeys.ChatFilterBypass, false)]);

        await context.Service.Purchase(context.SenderClient, Request(message: "you badword"));

        Assert.Equal(GiftWrap.PresentData("recipient", "you badword", 1, 50, 3, 4, 5, "sender", "", "chair"), context.Store.PresentExtraData);
    }

    [Theory]
    [InlineData(false, "purchase 1 page 1 offer 2 chair x1 credits 10 points 0 type 0")]
    [InlineData(true, "purchase 1 page 1 offer 2 HC_31 x1 credits 10 points 0 type 0")]
    public async Task AGiftIsToldToThePluginsAsThePurchaseOfTheBuyer(bool club, string purchase)
    {
        var events = new RecordingPluginEvents();
        var plugins = new GamePlugins();
        plugins.Attach(events);
        var context = CreateContext(club: club, plugins: plugins);
        plugins.PlayerLoggedIn(context.Sender);
        plugins.PlayerLoggedIn(context.Recipient);
        events.Forget();

        await context.Service.Purchase(context.SenderClient, Request());

        Assert.Equal([purchase], events.Seen);
    }

    [Fact]
    public async Task AGiftThatIsNotBoughtIsNotToldToThePlugins()
    {
        var events = new RecordingPluginEvents();
        var plugins = new GamePlugins();
        plugins.Attach(events);
        var context = CreateContext(recipientAllowsGifts: false, plugins: plugins);
        plugins.PlayerLoggedIn(context.Sender);
        events.Forget();

        await context.Service.Purchase(context.SenderClient, Request());

        Assert.Empty(events.Seen);
    }

    [Theory]
    [InlineData(false, "purchasing 1 page 1 offer 2 chair x1")]
    [InlineData(true, "purchasing 1 page 1 offer 2 HC_31 x1")]
    public async Task APluginIsAskedBeforeAGiftAndAStoppedGiftIsNotBought(bool club, string question)
    {
        var events = new RecordingPluginEvents { Asked = type => type == PluginHookType.Purchasing, Answer = _ => new(true, "No gifts today.") };
        var plugins = new GamePlugins();
        plugins.Attach(events);
        var context = CreateContext(club: club, plugins: plugins);
        context.Sender.Client = context.SenderClient;
        plugins.PlayerLoggedIn(context.Sender);
        events.Forget();

        await context.Service.Purchase(context.SenderClient, Request());

        Assert.Equal([question], events.Seen);
        Assert.Equal(100, context.Sender.Credits);
        Assert.Equal((0, 0, 0), (context.Rewards.Charges, context.Store.Creates, context.Memberships.Purchases));
        Assert.Contains(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseErrorComposer);
        Assert.Contains(context.SenderPackets, packet => packet.Header == ServerPacketHeader.BroadcastMessageAlertComposer);
        Assert.DoesNotContain(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseOKComposer);
        Assert.Null(context.Sender.LastGiftPurchasedAt);
    }

    [Fact]
    public async Task AClubGiftThatTheBuyerCannotPayIsNotAskedAbout()
    {
        var events = new RecordingPluginEvents { Asked = type => type == PluginHookType.Purchasing, Answer = _ => new(true, "No gifts today.") };
        var plugins = new GamePlugins();
        plugins.Attach(events);
        var context = CreateContext(club: true, plugins: plugins);
        context.Memberships.Refuses = true;
        context.Sender.Credits = 5;
        plugins.PlayerLoggedIn(context.Sender);
        events.Forget();

        await context.Service.Purchase(context.SenderClient, Request());

        Assert.Empty(events.Seen);
        Assert.Contains(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseErrorComposer);
    }

    [Fact]
    public async Task AClubGiftThatTheBuyerCannotPayIsNotBoughtWithoutTheQuestion()
    {
        var events = new RecordingPluginEvents { Asked = type => type == PluginHookType.Purchasing, Answer = _ => new(true, "No gifts today.") };
        var plugins = new GamePlugins();
        plugins.Attach(events);
        var context = CreateContext(club: true, plugins: plugins);
        context.Sender.Credits = 5;
        plugins.PlayerLoggedIn(context.Sender);
        events.Forget();

        await context.Service.Purchase(context.SenderClient, Request());

        Assert.Empty(events.Seen);
        Assert.Equal(0, context.Memberships.Purchases);
        Assert.Contains(context.SenderPackets, packet => packet.Header == ServerPacketHeader.PurchaseErrorComposer);
    }

    private static CatalogGiftPurchaseRequest Request(string recipient = "recipient", string extraData = "", string message = "hello") =>
        new(1, 2, extraData, recipient, message, 3, 4, 5, true);

    private static Context CreateContext(bool enabled = true, bool missingRecipient = false,
        bool recipientIsSender = false, bool recipientAllowsGifts = true, bool storeFails = false, string attachedBadge = "",
        bool club = false, IPlannedShutdown? plannedShutdown = null, InteractionType contentType = InteractionType.None,
        string itemName = "chair", IGamePlugins? plugins = null)
    {
        var content = new ItemDefinition
        {
            Id = 50,
            ItemName = itemName,
            ProductType = "s",
            Type = ItemType.Floor,
            InteractionType = contentType,
            AllowGift = true
        };
        var present = new ItemDefinition
        {
            Id = 60,
            ItemName = "gift_box",
            ProductType = "s",
            Type = ItemType.Floor,
            InteractionType = InteractionType.Gift
        };
        var offer = new CatalogOffer
        {
            Id = 2,
            CostCredits = 10,
            LocalizationKey = "chair",
            Products = string.IsNullOrEmpty(attachedBadge)
                ? [new CatalogProduct { Type = CatalogProductType.Furni, Definition = content }]
                : [new CatalogProduct { Type = CatalogProductType.Badge, BadgeCode = attachedBadge }, new CatalogProduct { Type = CatalogProductType.Furni, Definition = content }]
        };
        var page = new CatalogPage { Id = 1, Enabled = true, Layout = club ? "club_buy" : "default_3x3" };
        page.Offers.Add(2, offer);
        var catalog = Proxy<ICatalogManager, CatalogProxy>();
        ((CatalogProxy)(object)catalog).Page = page;
        ((CatalogProxy)(object)catalog).ClubOffer = new ClubOffer { Id = 2, Name = "HC_31", Days = 31, Credits = 10, Giftable = true };
        var items = Proxy<IItemDataManager, ItemDataProxy>();
        var itemProxy = (ItemDataProxy)(object)items;
        itemProxy.Gifts = new Dictionary<int, uint> { [3] = present.Id };
        itemProxy.Items = new Dictionary<uint, ItemDefinition> { [present.Id] = present };

        var sender = Habbo(1, "sender");
        var recipient = recipientIsSender ? sender : Habbo(2, "recipient");
        recipient.AllowGifts = recipientAllowsGifts;
        var (senderClient, senderPackets) = HabbiconTestSupport.Client(sender);
        var recipientClient = recipientIsSender ? senderClient : HabbiconTestSupport.Client(recipient).Client;
        var recipientPackets = recipientIsSender ? senderPackets : Capture(recipientClient);
        var clients = new ClientLookup(senderClient, recipientClient, missingRecipient);
        var rewards = new Rewards();
        var store = new GiftStore(storeFails, present);
        var memberships = new Memberships();
        var clock = new FixedClock(new DateTimeOffset(2040, 2, 3, 4, 5, 6, TimeSpan.Zero));
        var service = new CatalogGiftPurchaseService(
            catalog,
            new Settings(enabled),
            items,
            Proxy<IAchievementManager, EmptyProxy>(),
            clients,
            Proxy<IQuestManager, EmptyProxy>(),
            memberships,
            rewards,
            store,
            new CatalogFurniExtraData(Proxy<IGroupManager, EmptyProxy>(), WordFilter(),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<CatalogFurniExtraData>.Instance),
            clock,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CatalogGiftPurchaseService>.Instance,
            plannedShutdown, plugins);

        return new(service, senderClient, sender, recipient, senderPackets, recipientPackets, clients, rewards, store, clock, memberships);
    }

    private static IWordFilterManager WordFilter() => CatalogSnapshotTestSupport.Proxy<IWordFilterManager>((method, args) =>
        method == nameof(IWordFilterManager.CheckMessage) ? ((string)args[0]!).Replace("badword", "bobba") : throw new InvalidOperationException(method));

    private static List<(uint Header, byte[] Payload)> Capture(GameClient client)
    {
        var packets = new List<(uint, byte[])>();
        ((Plus.Communication.Flash.FlashGameClient)client).SendCallback = args =>
        {
            var bytes = args.MemoryBuffer.ToArray();
            packets.Add((System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(4, 2)), bytes[6..]));

            return true;
        };

        return packets;
    }

    private static Habbo Habbo(int id, string name) => new()
    {
        Id = id,
        Username = name,
        Credits = 100,
        Duckets = 100,
        Diamonds = 100,
        AllowGifts = true,
        Inventory = new InventoryComponent
        {
            Badges = new BadgesInventoryComponent(new()),
            Furniture = new FurnitureInventoryComponent(Array.Empty<InventoryItem>(), Array.Empty<InventoryItem>()),
            Pets = new PetsInventoryComponent(new()),
            Bots = new BotInventoryComponent(new())
        }
    };

    private sealed record Context(
        CatalogGiftPurchaseService Service,
        GameClient SenderClient,
        Habbo Sender,
        Habbo Recipient,
        List<(uint Header, byte[] Payload)> SenderPackets,
        List<(uint Header, byte[] Payload)> RecipientPackets,
        ClientLookup Clients,
        Rewards Rewards,
        GiftStore Store,
        FixedClock Clock,
        Memberships Memberships);

    private sealed class RecordingService : ICatalogGiftPurchaseService
    {
        public CatalogGiftPurchaseRequest? Request { get; private set; }
        public Task Purchase(GameClient session, CatalogGiftPurchaseRequest request)
        {
            Request = request;

            return Task.CompletedTask;
        }
    }

    private sealed class Settings(bool enabled) : ISettingsManager
    {
        public string TryGetValue(string value) => enabled ? "1" : "0";
        public string? GetOptionalValue(string key) => TryGetValue(key);
        public Task Reload() => Task.CompletedTask;
    }

    private sealed class ClientLookup(GameClient sender, GameClient recipient, bool missing) : IGameClientManager
    {
        public int Lookups { get; private set; }
        public GameClient? GetClientByUsername(string username)
        {
            Lookups++;

            if (missing) {
                return null;
            }

            return username.Equals(sender.GetHabbo().Username, StringComparison.OrdinalIgnoreCase) ? sender : recipient;
        }
        public GameClient? GetClientByUserId(int userId) => userId == recipient.GetHabbo().Id ? recipient : null;
        public int Count => 2;
        public ICollection<GameClient> GetClients => new[] { sender, recipient };
        public void OnCycle() { }
        public bool TryGetClient(Guid clientId, out GameClient? client)
        {
            client = null;

            return false;
        }
        public bool TryChangeClientUsername(GameClient client, string oldUsername, string newUsername, Func<bool> persist) => false;
        public Task<string> GetNameById(int id) => Task.FromResult(string.Empty);
        public IEnumerable<GameClient> GetClientsById(Dictionary<int, Plus.HabboHotel.Users.Messenger.MessengerBuddy>.KeyCollection users) => Array.Empty<GameClient>();
        public void StaffAlert(Plus.Communication.Packets.IServerPacket message, int exclude = 0) { }
        public void ModAlert(string message) { }
        public void DoAdvertisingReport(GameClient reporter, GameClient target) { }
        public void SendPacket(Plus.Communication.Packets.IServerPacket packet, Plus.HabboHotel.Permissions.PermissionDefinition? permission = null) { }
        public void LogClonesOut(int userId) { }
        public void RegisterClient(GameClient client, int userId, string username) { }
        public void UnregisterClient(GameClient? client, int userId, string username) { }
        public void CloseAll() { }
    }

    private sealed class Rewards : IClubRewards
    {
        public int Charges { get; private set; }
        public bool Charge(Habbo habbo, int credits, int points = 0, int pointsType = 0,
            Func<IDbConnection, IDbTransaction, bool>? deliver = null, bool kickbackEligible = true)
        {
            Charges++;
            var oldCredits = habbo.Credits;

            try {
                if (deliver?.Invoke(null!, null!) == false) {
                    return false;
                }

                habbo.Credits -= credits;
                habbo.Currencies[pointsType] -= points;

                return true;
            }
            catch {
                habbo.Credits = oldCredits;
                throw;
            }
        }
        public ClubGiftInfo Gifts(Habbo habbo) => throw new NotSupportedException();
        public ClubGiftClaim? Claim(Habbo habbo, string productCode) => throw new NotSupportedException();
        public ClubKickback Kickback(Habbo habbo) => throw new NotSupportedException();
        public void RunPaydays() => throw new NotSupportedException();
    }

    private sealed class Memberships : IClubMembershipService
    {
        public int Purchases { get; private set; }

        /// <summary>True for a hotel that refuses the purchase, as the real service does when the buyer cannot pay.</summary>
        public bool Refuses { get; set; }
        public DateTimeOffset? GetExpiry(int userId) => null;
        public DateTimeOffset? Purchase(Habbo habbo, ClubOffer offer, int? recipientId = null)
        {
            if (Refuses) {
                return null;
            }

            Purchases++;
            habbo.Credits -= offer.Credits;

            return new DateTimeOffset(2040, 3, 5, 4, 5, 6, TimeSpan.Zero);
        }
    }

    private sealed class GiftStore(bool fails, ItemDefinition present) : ICatalogGiftStore
    {
        public int Creates { get; private set; }
        public string? PresentExtraData { get; private set; }
        public string? ContentExtraData { get; private set; }
        public InventoryItem Create(IDbConnection connection, IDbTransaction transaction, int recipientId,
            ItemDefinition presentDefinition, ItemDefinition contentDefinition, string presentExtraData, string contentExtraData)
        {
            Creates++;
            PresentExtraData = presentExtraData;
            ContentExtraData = contentExtraData;

            if (fails) {
                throw new InvalidOperationException("store failed");
            }

            return new InventoryItem { Id = 700, OwnerId = (uint)recipientId, Definition = present };
        }
    }

    private static TInterface Proxy<TInterface, TProxy>() where TInterface : class where TProxy : DispatchProxy =>
        DispatchProxy.Create<TInterface, TProxy>();

    public class CatalogProxy : DispatchProxy
    {
        public CatalogPage Page { get; set; } = null!;
        public ClubOffer ClubOffer { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(ICatalogManager.TryGetPage)) {
                args![1] = Page;

                return (int)args[0]! == Page.Id;
            }

            if (targetMethod?.Name == nameof(ICatalogManager.TryGetClubOffer)) {
                args![1] = ClubOffer;

                return (int)args[0]! == ClubOffer.Id;
            }

            return Default(targetMethod?.ReturnType);
        }
    }

    public class ItemDataProxy : DispatchProxy
    {
        public Dictionary<int, uint> Gifts { get; set; } = new();
        public Dictionary<uint, ItemDefinition> Items { get; set; } = new();
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_Gifts" => Gifts,
            "get_Items" => Items,
            _ => Default(targetMethod?.ReturnType)
        };
    }

    public class EmptyProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Default(targetMethod?.ReturnType);
    }

    private static object? Default(Type? type)
    {
        if (type == null || type == typeof(void)) {
            return null;
        }

        if (type == typeof(Task)) {
            return Task.CompletedTask;
        }

        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
