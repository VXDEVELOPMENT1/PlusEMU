using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Habbicons;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Catalog;
using Plus.Communication.Packets.Outgoing.FriendList;
using Plus.Communication.Packets.Outgoing.Habbicons;
using Plus.HabboHotel.Catalog;
using Plus.HabboHotel.Catalog.Utilities;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Habbicons;
using Xunit;
using static Plus.Tests.HabbiconTestSupport;

namespace Plus.Tests;

public class HabbiconPacketTests
{
    [Fact]
    public void ShopAndUserPayloadsMatchVoltFieldOrderAndExcludeUnownedItems()
    {
        var snapshot = Snapshot();
        var shop = new RecordingPacket();
        new HabbiconShopDataComposer(snapshot).Compose(shop);
        Assert.Equal(new object[] { 1, 6, "toast", false, 71, 1, 40, 0, 0, 2,
            61, "toast_toast", 6, 3, 5, 2, 5, 62, "toast_happy", 6, 0, 5, 0, 0 }, shop.Writes);
        var user = new RecordingPacket();
        new UserHabbiconsComposer(snapshot).Compose(user);
        Assert.Equal(new object[] { 2, 61, 3, 71, 1, 2, 61, 28 }, user.Writes);
        var info = new RecordingPacket();
        new HabbiconInfoComposer(snapshot.RequireItem(61)).Compose(info);
        Assert.Equal(new object[] { 61, "toast_toast", 6, 3, 5, 2, 5 }, info.Writes);
    }

    [Fact]
    public void HabbiconComposersCopyNestedCollectionsDictionaryAndRecentIds()
    {
        var item = new HabbiconItem(61, "toast", 6, HabbiconState.Owned, 3, 5, 2);
        var members = new List<HabbiconItem> { item };
        var collections = new List<HabbiconCollection> { new(6, "collection", false, 71, 0, 1, 2, 5, members) };
        var items = new Dictionary<int, HabbiconItem> { [61] = item };
        var recent = new List<int> { 61 };
        var snapshot = new HabbiconSnapshot(collections, items, recent, []);
        var shop = new HabbiconShopDataComposer(snapshot);
        var user = new UserHabbiconsComposer(snapshot);
        var shopBefore = new RecordingPacket();
        shop.Compose(shopBefore);
        var userBefore = new RecordingPacket();
        user.Compose(userBefore);
        members.Clear();
        collections.Clear();
        items.Clear();
        recent.Clear();

        for (var i = 0; i < 2; i++) {
            var shopAfter = new RecordingPacket();
            shop.Compose(shopAfter);
            var userAfter = new RecordingPacket();
            user.Compose(userAfter);
            Assert.Equal(shopBefore.Writes, shopAfter.Writes);
            Assert.Equal(userBefore.Writes, userAfter.Writes);
        }
    }

    [Fact]
    public async Task InfoHandlerDelegatesAndMissingInfoDoesNotPublish()
    {
        var (client, sent) = Client(new Habbo { Id = 1 });
        var presentation = new RecordingPresentation();
        var packet = Incoming(61);
        await new GetHabbiconInfoEvent(presentation).Parse(client, packet);
        Assert.Equal(61, presentation.Info);
        Assert.False(packet.HasDataRemaining());
        Assert.Empty(sent);
        new HabbiconPresentationService(new Service(), NullLogger<HabbiconPresentationService>.Instance).ShowInfo(client, 999);
        Assert.Empty(sent);
    }

    private sealed class RecordingPresentation : IHabbiconPresentationService
    {
        public int? Info;
        public List<(int Category, IReadOnlyList<int>? Ids)> Resets { get; } = [];
        public void ResetUnseenItems(Plus.HabboHotel.GameClients.GameClient session, int category, IReadOnlyList<int> ids) => Resets.Add((category, ids));
        public void ResetUnseenCategory(Plus.HabboHotel.GameClients.GameClient session, int category) => Resets.Add((category, null));
        public void ShowInfo(Plus.HabboHotel.GameClients.GameClient session, int id) => Info = id;
        public void ShowShop(Plus.HabboHotel.GameClients.GameClient session) => throw new InvalidOperationException();
        public void Change(Plus.HabboHotel.GameClients.GameClient session, HabbiconAction action, int id) => throw new InvalidOperationException();
    }

    [Fact]
    public void StatusRoomAndUnseenPayloadsMatchClientParsers()
    {
        var status = new RecordingPacket();
        new UserHabbiconStatusChangedComposer(71, 1).Compose(status);
        Assert.Equal(new object[] { 71, 1 }, status.Writes);
        var room = new RecordingPacket();
        new RoomUseHabbiconComposer(8, 61).Compose(room);
        Assert.Equal(new object[] { 8, 61 }, room.Writes);
        var unseen = new RecordingPacket();
        new HabbiconUnseenComposer(new[] { 61, 71 }).Compose(unseen);
        Assert.Equal(new object[] { 1, 8, 2, 61, 71 }, unseen.Writes);
    }

    [Fact]
    public void CurrentHeadersAreMappedInEveryRevisionWithoutCollisions()
    {
        var expectedIncoming = new Dictionary<string, uint>
        {
            [nameof(TriggerHabbiconEvent)] = ClientPacketHeader.TriggerHabbiconEvent,
            [nameof(GetHabbiconShopDataEvent)] = ClientPacketHeader.GetHabbiconShopDataEvent,
            [nameof(GetHabbiconInfoEvent)] = ClientPacketHeader.GetHabbiconInfoEvent,
            [nameof(BuyHabbiconEvent)] = ClientPacketHeader.BuyHabbiconEvent,
            [nameof(BuyHabbiconCollectionEvent)] = ClientPacketHeader.BuyHabbiconCollectionEvent,
            [nameof(ClaimHabbiconEvent)] = ClientPacketHeader.ClaimHabbiconEvent,
            [nameof(FavoriteHabbiconEvent)] = ClientPacketHeader.FavoriteHabbiconEvent,
            [nameof(UnfavoriteHabbiconEvent)] = ClientPacketHeader.UnfavoriteHabbiconEvent,
            [nameof(UnseenResetCategoryEvent)] = ClientPacketHeader.UnseenResetCategoryEvent,
            [nameof(UnseenResetItemsEvent)] = ClientPacketHeader.UnseenResetItemsEvent,
            ["SendHabbiconEvent"] = ClientPacketHeader.SendHabbiconEvent
        };
        var expectedOutgoing = new Dictionary<string, uint>
        {
            [nameof(RoomUseHabbiconComposer)] = ServerPacketHeader.RoomUseHabbiconComposer,
            [nameof(UserHabbiconsComposer)] = ServerPacketHeader.UserHabbiconsComposer,
            [nameof(UserHabbiconStatusChangedComposer)] = ServerPacketHeader.UserHabbiconStatusChangedComposer,
            [nameof(HabbiconShopDataComposer)] = ServerPacketHeader.HabbiconShopDataComposer,
            [nameof(HabbiconInfoComposer)] = ServerPacketHeader.HabbiconInfoComposer
        };

        foreach (var (type, expected) in new[] { (typeof(ClientPacketHeader), expectedIncoming), (typeof(ServerPacketHeader), expectedOutgoing) }) {
            foreach (var name in expected.Keys) {
                Assert.NotNull(type.GetField(name));
            }

            var ids = type.GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (uint)f.GetRawConstantValue()!).Where(id => id > 0).ToArray();
            Assert.Equal(ids.Length, ids.Distinct().Count());
        }

        {
            using var json = HabbiconPacketTests.CurrentRevisionTable();
            var revision = new Plus.Communication.Revisions.RevisionsCache().InternalRevision;

            foreach (var (key, expected) in new[] { ("IncomingHeaders", expectedIncoming), ("OutgoingHeaders", expectedOutgoing) }) {
                foreach (var (name, id) in expected) {
                    var wire = json.RootElement.GetProperty(key).GetProperty(name).GetUInt32();

                    var type = key == "IncomingHeaders" ? typeof(ClientPacketHeader) : typeof(ServerPacketHeader);
                    var constant = (uint)type.GetField(name)!.GetRawConstantValue()!;
                    Assert.Equal(id, wire);

                    if (key == "IncomingHeaders") {
                        Assert.Equal(constant, revision.IncomingIdToInternalIdMapping[wire]);
                    }
                    else {
                        Assert.Equal(wire, revision.InternalIdToOutgoingIdMapping[constant]);
                    }
                }
            }
        }
    }

    [Fact]
    public async Task ShopRequestSendsOwnedShopAndCategoryEightUnseenData()
    {
        var service = new Service();
        var (client, sent) = Client(new Habbo { Id = 1 });
        await new GetHabbiconShopDataEvent(new HabbiconPresentationService(service, NullLogger<HabbiconPresentationService>.Instance)).Parse(client, Incoming());
        Assert.Equal(new uint[] { ServerPacketHeader.UserHabbiconsComposer, ServerPacketHeader.FurniListNotificationComposer,
            ServerPacketHeader.HabbiconShopDataComposer }, sent.Select(p => p.Header));
    }

    [Theory]
    [InlineData(HabboHotel.Habbicons.HabbiconAction.Buy)]
    [InlineData(HabboHotel.Habbicons.HabbiconAction.BuyCollection)]
    [InlineData(HabboHotel.Habbicons.HabbiconAction.Claim)]
    [InlineData(HabboHotel.Habbicons.HabbiconAction.Favorite)]
    [InlineData(HabboHotel.Habbicons.HabbiconAction.Unfavorite)]
    public async Task ActionHandlersPublishStatusAndOnlyPurchasesWaitForPurchaseReplies(HabboHotel.Habbicons.HabbiconAction action)
    {
        var service = new Service();
        var (client, sent) = Client(new Habbo { Id = 1 });
        var typeName = action == HabboHotel.Habbicons.HabbiconAction.BuyCollection ? "BuyHabbiconCollection" : action + "Habbicon";
        var type = typeof(HabbiconRequest).Assembly.GetType("Plus.Communication.Packets.Incoming.Habbicons." + typeName + "Event")!;
        var handler = (HabbiconRequest)Activator.CreateInstance(type, new HabbiconPresentationService(service, NullLogger<HabbiconPresentationService>.Instance))!;
        await handler.Parse(client, Incoming(61));
        Assert.Equal((action, 61), Assert.Single(service.Actions));
        Assert.Equal(ServerPacketHeader.UserHabbiconStatusChangedComposer, sent[0].Header);
        bool purchase = action is HabboHotel.Habbicons.HabbiconAction.Buy or HabboHotel.Habbicons.HabbiconAction.BuyCollection or HabboHotel.Habbicons.HabbiconAction.Claim;
        Assert.Equal(purchase, sent.Any(p => p.Header == ServerPacketHeader.PurchaseOKComposer));
        sent.Clear();
        service.Rejection = 3;
        await handler.Parse(client, Incoming(61));

        if (purchase) {
            Assert.Equal(ServerPacketHeader.PurchaseErrorComposer, Assert.Single(sent).Header);
            Assert.Equal(3, new Communication.Flash.FlashIncomingPacket { Buffer = sent[0].Payload }.ReadInt());
        }
        else {
            Assert.Empty(sent);
        }
    }

    [Theory]
    [InlineData(HabboHotel.Habbicons.HabbiconAction.Buy)]
    [InlineData(HabboHotel.Habbicons.HabbiconAction.BuyCollection)]
    public async Task APurchaseTheUserCannotPayInCreditsAnswersNotEnoughBalance(HabboHotel.Habbicons.HabbiconAction action)
    {
        var service = new Service { Rejection = (int)Communication.Packets.HabbiconActionError.InsufficientCredits };
        var (client, sent) = Client(new Habbo { Id = 1 });
        var typeName = action == HabboHotel.Habbicons.HabbiconAction.BuyCollection ? "BuyHabbiconCollection" : "BuyHabbicon";
        var type = typeof(HabbiconRequest).Assembly.GetType("Plus.Communication.Packets.Incoming.Habbicons." + typeName + "Event")!;
        var handler = (HabbiconRequest)Activator.CreateInstance(type, new HabbiconPresentationService(service, NullLogger<HabbiconPresentationService>.Instance))!;

        await handler.Parse(client, Incoming(61));

        var reply = Assert.Single(sent);
        var body = new Communication.Flash.FlashIncomingPacket { Buffer = reply.Payload };
        Assert.Equal(ServerPacketHeader.PresentDeliverErrorComposer, reply.Header);
        Assert.Equal((true, false, 0), (body.ReadBool(), body.ReadBool(), body.ReadInt()));
        Assert.Equal(6, reply.Payload.Length);
    }

    [Fact]
    public async Task UnseenResetsIgnoreOtherCategoriesEmptyOversizedAndTruncatedLists()
    {
        var service = new Service();
        var (client, _) = Client(new Habbo { Id = 1 });
        var presentation = new HabbiconPresentationService(service, NullLogger<HabbiconPresentationService>.Instance);
        var items = new UnseenResetItemsEvent(presentation);
        await items.Parse(client, Incoming(4, 1, 61));
        await items.Parse(client, Incoming(8, 0));
        await items.Parse(client, Incoming(8, 1001));
        await items.Parse(client, Incoming(8, 2, 61));
        Assert.Empty(service.Clears);
        await items.Parse(client, Incoming(8, 3, 61, 61, 71));
        Assert.Equal(new[] { 61, 71 }, Assert.Single(service.Clears));
        await new UnseenResetCategoryEvent(presentation).Parse(client, Incoming(4));
        Assert.Single(service.Clears);
        await new UnseenResetCategoryEvent(presentation).Parse(client, Incoming(8));
        Assert.Empty(service.Clears[1]);
    }

    [Fact]
    public async Task UnseenHandlersFullyDecodeAndDelegateCategoryPolicy()
    {
        var (client, sent) = Client(new Habbo { Id = 1 });
        var presentation = new RecordingPresentation();
        var packet = Incoming(4, 3, 61, 61, 71);
        await new UnseenResetItemsEvent(presentation).Parse(client, packet);
        Assert.False(packet.HasDataRemaining());
        Assert.Equal(4, presentation.Resets[0].Category);
        Assert.Equal(new[] { 61, 61, 71 }, presentation.Resets[0].Ids);
        var category = Incoming(4);
        await new UnseenResetCategoryEvent(presentation).Parse(client, category);
        Assert.False(category.HasDataRemaining());
        Assert.Equal((4, (IReadOnlyList<int>?)null), presentation.Resets[1]);
        Assert.Empty(sent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HabiconOfferHasOneProductWithoutFurnitureDefinitionOrGiftAndBulkOptions(bool haveOffer)
    {
        var item = new CatalogOffer
        {
            Id = 12,
            LocalizationKey = "toast_toast",
            CostCredits = 5,
            BulkPurchase = false,
            Enabled = haveOffer,
            Products = [new CatalogProduct { Type = CatalogProductType.Habbicon, HabbiconId = 61 }]
        };
        var packet = new RecordingPacket();
        new CatalogOfferComposer(CatalogSnapshotTestSupport.Snapshots().CaptureOffer(item)).Compose(packet);
        Assert.Equal(new object[] { 12, "toast_toast", false, 5, 0, 0, 0, false, 1,
            "habbicon", 61, "61", 1, false, 0, false, false, "" }, packet.Writes);
        Assert.False(ItemUtility.CanGiftItem(item));
        Assert.False(ItemUtility.CanSelectAmount(item));
    }

    // The revision table the emulator writes at startup, built from the compiled header constants.
    internal static JsonDocument CurrentRevisionTable() => JsonSerializer.SerializeToDocument(new Plus.Communication.Revisions.RevisionsCache().InternalRevision);

    internal static string Repo(string path) => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", path));
}
