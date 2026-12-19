using Plus.Communication.Packets.Incoming.Rooms.Engine;
using Plus.Communication.Packets.Outgoing;
using Plus.Core.Settings;
using Plus.HabboHotel.Achievements;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Users.Inventory.Furniture;
using Xunit;

namespace Plus.Tests;

public partial class PlacedFurniRoomTests
{
    [Fact]
    public async Task WallMoveAndStickyPlacementHandlersFullyDecodeBeforeDelegating()
    {
        var calls = new List<string>();
        var service = Proxy<IRoomItemPlacementService>((method, args) =>
        {
            Assert.Same(_room, args[0]);
            Assert.Same(_client, args[1]);
            Assert.Equal(30u, args[2]);
            Assert.Equal(":w=1,1 l=0,0 l", args[3]);
            calls.Add(method);

            return null;
        });
        var move = ClientPacket(30, ":w=1,1 l=0,0 l");
        await new MoveWallItemEvent(service).Parse(_room, _client, move);
        var sticky = ClientPacket(30, ":w=1,1 l=0,0 l");
        await new Plus.Communication.Packets.Incoming.Rooms.Furni.Stickys.AddStickyNoteEvent(service)
            .Parse(_room, _client, sticky);
        Assert.False(move.HasDataRemaining());
        Assert.False(sticky.HasDataRemaining());
        Assert.Equal(new[] { "MoveWall", "PlaceSticky" }, calls);
        Assert.Empty(_client.Sent);
    }

    [Fact]
    public void WallMoveUpdatesTheCapturedPositionAndMalformedInputKeepsIt()
    {
        Viewer();
        var item = Furni(30, InteractionType.None, WiredBoxType.None, ItemType.Wall);
        item.WallCoordinates = ":w=1,1 l=0,0 l";
        Assert.True(_room.GetRoomItemHandler().SetWallItem(_client, item));
        _client.Sent.Clear();
        var service = PlacementService(() => throw new InvalidOperationException("Wall move must not progress placement rewards"));
        service.MoveWall(_room, _client, 30, ":w=2,2 l=1,1 r");
        Assert.Equal(":w=2,2 l=1,1 r", item.WallCoordinates);
        Assert.Equal(new[] { ServerPacketHeader.ItemUpdateComposer, ServerPacketHeader.FurnitureMetadataComposer }, _client.Sent);
        _client.Sent.Clear();
        service.MoveWall(_room, _client, 30, "malformed");
        service.MoveWall(_room, _client, 30, ":w=1,1 l=0,0 x");
        Assert.Equal(":w=2,2 l=1,1 r", item.WallCoordinates);
        Assert.Empty(_client.Sent);
    }

    [Theory]
    [InlineData("malformed")]
    [InlineData(":w=1,1 l=0,0 x")]
    public void InvalidStickyLocationKeepsInventoryAndDoesNotPublish(string location)
    {
        var item = new InventoryItem { Id = 30, Definition = Furni(30, InteractionType.Postit, WiredBoxType.None, ItemType.Wall).Definition };
        Inventory(item);
        PlacementService(() => throw new InvalidOperationException("Sticky placement must not progress ordinary placement rewards"))
            .PlaceSticky(_room, _client, 30, location);
        Assert.Same(item, Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
        Assert.True(item.TryReserve());
        Assert.Empty(_room.GetRoomItemHandler().GetWallAndFloor);
        Assert.Empty(_client.Sent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StickyWallPersistencePrecedesConsumptionAndFailureKeepsInventory(bool fail)
    {
        var inventory = new InventoryItem { Id = 30, Definition = Furni(30, InteractionType.Postit, WiredBoxType.None, ItemType.Wall).Definition };
        Inventory(inventory);
        var writes = 0;
        var store = Proxy<IRoomItemStore>((method, args) =>
        {
            Assert.Equal("PlaceWall", method);
            Assert.Equal(30u, args[0]);
            Assert.Same(inventory, Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
            Assert.Empty(_client.Sent);
            writes++;

            if (fail) {
                throw new InvalidOperationException("wall persistence failed");
            }

            return null;
        });
        typeof(Room).GetField("_roomItemHandling", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(_room, new RoomItemHandling(_room, store, TestRoomItemMetadataStore.Instance, TestGameClientManager.Empty, TestLanguageManager.RoomItems, TestItemRuntime.Interactors, TestItemRuntime.Travel, TestItemRuntime.Rewards));
        PlacementService(() => throw new InvalidOperationException("Sticky placement must not reward ordinary placement"))
            .PlaceSticky(_room, _client, 30, ":w=1,1 l=0,0 l");
        Assert.Equal(1, writes);
        Assert.True(inventory.TryReserve());
        inventory.ReleaseReservation();

        if (fail) {
            Assert.Same(inventory, Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
            Assert.Null(_room.GetRoomItemHandler().GetItem(30));
            Assert.Empty(_client.Sent);
        }
        else {
            Assert.Null(Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
            Assert.NotNull(_room.GetRoomItemHandler().GetItem(30));
            Assert.Equal(ServerPacketHeader.FurniListRemoveComposer, Assert.Single(_client.Sent));
        }
    }

    [Fact]
    public async Task PlacementHandlerReadsOnlyThePlacementStringAndDelegates()
    {
        var service = Proxy<IRoomItemPlacementService>((method, args) =>
        {
            Assert.Equal("Place", method);
            Assert.Same(_room, args[0]);
            Assert.Same(_client, args[1]);
            Assert.Equal("30 1 2 0", args[2]);

            return null;
        });
        var packet = ClientPacket("30 1 2 0");
        await new PlaceObjectEvent(service).Parse(_room, _client, packet);
        Assert.False(packet.HasDataRemaining());
        Assert.Empty(_client.Sent);
    }

    [Theory]
    [InlineData("not-an-id")]
    [InlineData("30")]
    [InlineData("30 x 1 0")]
    public void InvalidFloorPlacementDoesNotConsumeInventoryOrPublishProgress(string placement)
    {
        var inventory = new InventoryItem { Id = 30, Definition = Furni(30, InteractionType.None, WiredBoxType.None).Definition };
        Inventory(inventory);
        PlacementService(() => throw new InvalidOperationException("Invalid input must not progress rewards"))
            .Place(_room, _client, placement);
        Assert.Same(inventory, Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
        Assert.Empty(_room.GetRoomItemHandler().GetWallAndFloor);
        Assert.Empty(_client.Sent);
    }

    [Fact]
    public void PlacementWithoutRoomRightsSendsTheExistingErrorAndKeepsInventory()
    {
        var inventory = new InventoryItem { Id = 30, Definition = Furni(30, InteractionType.None, WiredBoxType.None).Definition };
        Inventory(inventory);
        _room.OwnerName = "another-owner";
        _room.OwnerId = 99;
        _room.UsersWithRights = [];
        PlacementService(() => throw new InvalidOperationException("Denied placement must not progress rewards"))
            .Place(_room, _client, "30 1 1 0");
        Assert.Same(inventory, Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
        Assert.Empty(_room.GetRoomItemHandler().GetWallAndFloor);
        Assert.Equal(ServerPacketHeader.RoomNotificationComposer, Assert.Single(_client.Sent));
    }

    [Theory]
    [InlineData(ItemType.Floor, "30 1 1 0")]
    [InlineData(ItemType.Wall, "30 :w=1,1 l=0,0 l")]
    public void SuccessfulPlacementRemovesInventoryBeforeAchievementsAndRewards(ItemType type, string placement)
    {
        Inventory(new InventoryItem { Id = 30, Definition = Furni(30, InteractionType.None, WiredBoxType.None, type).Definition });
        var progress = new List<string>();
        var achievements = Proxy<IAchievementManager>((method, args) =>
        {
            Assert.Equal("ProgressAchievement", method);
            Assert.Equal("ACH_RoomDecoFurniCount", args[1]);
            Assert.Null(Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
            Assert.Contains(ServerPacketHeader.FurniListRemoveComposer, _client.Sent);
            progress.Add("achievement");

            return null;
        });
        new RoomItemPlacementService(Proxy<ISettingsManager>((_, _) => "500"), achievements,
            Proxy<IRewardTrackManager>((method, args) =>
            {
                Assert.Equal("Progress", method);
                Assert.Equal(RewardTrackActions.PlaceItem, args[1]);
                progress.Add("reward");

                return null;
            }), Proxy<IQuestManager>((_, _) => null), TestLogging.For<RoomItemPlacementService>()).Place(_room, _client, placement);
        Assert.Equal(new[] { "achievement", "reward" }, progress);
        Assert.NotNull(_room.GetRoomItemHandler().GetItem(30));
        Assert.Null(Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
    }

    [Theory]
    [InlineData(ItemType.Floor, "30 1 1 0")]
    [InlineData(ItemType.Wall, "30 :w=1,1 l=0,0 l")]
    public void ConsumedItemReservationPreventsConcurrentPlacementUntilReleased(ItemType type, string placement)
    {
        var item = new InventoryItem { Id = 30, Definition = Furni(30, InteractionType.None, WiredBoxType.None, type).Definition };
        Inventory(item);
        var rewards = 0;
        var service = PlacementService(() => rewards++);
        Assert.True(item.TryReserve());

        try {
            service.Place(_room, _client, placement);
            Assert.Same(item, Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
            Assert.Empty(_room.GetRoomItemHandler().GetWallAndFloor);
            Assert.Empty(_client.Sent);
            Assert.Equal(0, rewards);
        }
        finally {
            item.ReleaseReservation();
        }

        service.Place(_room, _client, placement);
        Assert.Null(Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
        Assert.NotNull(_room.GetRoomItemHandler().GetItem(30));
        Assert.Equal(1, rewards);
    }

    [Fact]
    public void FailedPlacementReleasesItsReservationWithoutConsumingTheItem()
    {
        var item = new InventoryItem { Id = 30, Definition = Furni(30, InteractionType.None, WiredBoxType.None).Definition };
        Inventory(item);
        PlacementService(() => throw new InvalidOperationException()).Place(_room, _client, "30 x 1 0");
        Assert.Same(item, Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
        Assert.Empty(_room.GetRoomItemHandler().GetWallAndFloor);
        Assert.True(item.TryReserve());
        item.ReleaseReservation();
    }

    [Fact]
    public void ReservedStickyCannotBePlaced()
    {
        var item = new InventoryItem { Id = 30, Definition = Furni(30, InteractionType.Postit, WiredBoxType.None, ItemType.Wall).Definition };
        Inventory(item);
        Assert.True(item.TryReserve());

        try {
            PlacementService(() => throw new InvalidOperationException()).PlaceSticky(_room, _client, 30, ":w=1,1 l=0,0 l");
            Assert.Same(item, Assert.IsType<Plus.HabboHotel.Users.Inventory.InventoryComponent>(_client.GetHabbo().Inventory).Furniture.GetItem(30));
            Assert.Empty(_room.GetRoomItemHandler().GetWallAndFloor);
            Assert.Empty(_client.Sent);
        }
        finally {
            item.ReleaseReservation();
        }
    }

    [Fact]
    public async Task MoveHandlerConsumesAllFourPrimitivesBeforeDelegation()
    {
        var calls = 0;
        var placement = Proxy<IRoomItemPlacementService>((method, args) =>
        {
            Assert.Equal("Move", method);
            Assert.Same(_room, args[0]);
            Assert.Same(_client, args[1]);
            Assert.Equal(new object[] { 30u, 2, 3, 4 }, args.Skip(2));
            calls++;

            return null;
        });
        var packet = ClientPacket(30, 2, 3, 4);
        await new MoveObjectEvent(placement).Parse(_room, _client, packet);
        Assert.False(packet.HasDataRemaining());
        Assert.Equal(1, calls);
        Assert.Empty(_client.Sent);
    }

    [Fact]
    public void MoveRetainsQuestBeforePlacementAndRewardAfterPlacementOrder()
    {
        var item = Add(30, 1, 1);
        var calls = new List<string>();
        var quests = Proxy<IQuestManager>((_, args) =>
        {
            var kind = (QuestType)args[1]!;

            if (kind == QuestType.FurniMove || kind == QuestType.FurniRotate) {
                Assert.Equal((1, 1, 0), (item.GetX, item.GetY, item.Rotation));
            }

            calls.Add(kind.ToString());

            return null;
        });
        var rewards = Proxy<IRewardTrackManager>((_, args) =>
        {
            Assert.Equal((2, 2, 2), (item.GetX, item.GetY, item.Rotation));
            calls.Add((string)args[1]!);

            return null;
        });
        new RoomItemPlacementService(Proxy<ISettingsManager>((_, _) => "500"),
            Proxy<IAchievementManager>((_, _) => null), rewards, quests,
            TestLogging.For<RoomItemPlacementService>()).Move(_room, _client, item.Id, 2, 2, 2);
        Assert.Equal(new[] { "FurniMove", "FurniRotate", RewardTrackActions.MoveItem, RewardTrackActions.RotateItem }, calls);
    }

    // A refused move or rotation resends the item and shows the mover the placement error.
    [Fact]
    public void ARefusedMoveShowsThePlacementError()
    {
        var item = Add(30, 1, 1);
        _client.Sent.Clear();

        PlacementService(() => { }).Move(_room, _client, item.Id, 99, 99, 0);

        Assert.Equal((1, 1), (item.GetX, item.GetY));
        Assert.Contains(ServerPacketHeader.RoomNotificationComposer, _client.Sent);
    }

    private static RoomItemPlacementService PlacementService(Action reward) => new(
        Proxy<ISettingsManager>((_, _) => "500"), Proxy<IAchievementManager>((_, _) => null),
        Proxy<IRewardTrackManager>((_, _) => { reward(); return null; }), Proxy<IQuestManager>((_, _) => null), TestLogging.For<RoomItemPlacementService>());
}
