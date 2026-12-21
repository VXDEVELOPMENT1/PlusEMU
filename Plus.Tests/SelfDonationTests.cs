using System.Buffers.Binary;
using Plus.Communication.Packets.Incoming.Help;
using Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Catalog;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms.Chat.Commands;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Grants;
using Plus.HabboHotel.Users.Inventory.Furniture;
using Xunit;

namespace Plus.Tests;

public class SelfDonationTests
{
    private const int FloorSprite = 3000, LimitedSprite = 3002, PosterSprite = 4001;
    private readonly List<(int UserId, uint DefinitionId, int Amount, string ExtraData)> _given = [];
    private readonly List<(int UserId, string Data, string? MachineId)> _logged = [];
    private readonly HashSet<uint> _limitedInHotel = [];
    private GrantOutcome _outcome = GrantOutcome.Success(new { });

    [Fact]
    public async Task AllowedUserGetsTheFloorFurniOfTheSpriteId()
    {
        Assert.Equal(SelfDonationResult.Success, await Donate(Allowed(), false, FloorSprite, "", 3));
        Assert.Equal([(7, 120u, 3, "")], _given);
    }

    [Fact]
    public async Task WallFlagPicksTheWallFurniThatSharesTheSpriteId()
    {
        Assert.Equal(SelfDonationResult.Success, await Donate(Allowed(), true, FloorSprite, "", 1));
        Assert.Equal([(7, 121u, 1, "")], _given);
    }

    [Fact]
    public async Task AmountsAboveOneGrantAreGivenInFullGrants()
    {
        Assert.Equal(SelfDonationResult.Success, await Donate(Allowed(), false, FloorSprite, "", SelfDonationService.MaxAmount));
        Assert.Equal(SelfDonationService.MaxAmount, _given.Sum(given => given.Amount));
        Assert.All(_given, given => Assert.InRange(given.Amount, 1, GrantBundle.MaxFurnitureAmount));
    }

    [Fact]
    public async Task UserWithoutThePermissionIsNotAllowed()
    {
        Assert.Equal(SelfDonationResult.NotAllowed, await Donate(Client([]), false, FloorSprite, "", 1));
        Assert.Empty(_given);
        Assert.Empty(_logged);
    }

    [Theory]
    [InlineData(false, FloorSprite, "", 1)]
    [InlineData(false, 9999, "", -5)]
    [InlineData(true, PosterSprite, "<b>", 0)]
    [InlineData(false, LimitedSprite, "", SelfDonationService.MaxAmount + 1)]
    public async Task ThePermissionIsCheckedBeforeAnyOtherWork(bool isWallItem, int spriteId, string posterId, int amount)
    {
        var untouched = CatalogSnapshotTestSupport.Proxy<IUserGrantService>((method, _) => throw new InvalidOperationException(method));
        var service = new SelfDonationService(untouched, CatalogSnapshotTestSupport.Proxy<IItemDataManager>((method, _) => throw new InvalidOperationException(method)),
            CatalogSnapshotTestSupport.Proxy<ICatalogManager>((method, _) => throw new InvalidOperationException(method)),
            CatalogSnapshotTestSupport.Proxy<ICommandManager>((method, _) => throw new InvalidOperationException(method)),
            CatalogSnapshotTestSupport.Proxy<ISelfDonationStore>((method, _) => throw new InvalidOperationException(method)));

        Assert.Equal(SelfDonationResult.NotAllowed, await service.Donate(Client([]), isWallItem, spriteId, posterId, amount));
    }

    [Theory]
    [InlineData(false, FloorSprite, 0)]
    [InlineData(false, FloorSprite, -1)]
    [InlineData(false, FloorSprite, int.MinValue)]
    [InlineData(false, FloorSprite, SelfDonationService.MaxAmount + 1)]
    [InlineData(false, 4000, 1)]
    [InlineData(true, 3001, 1)]
    public async Task BadAmountOrUnknownFurniFails(bool isWallItem, int spriteId, int amount)
    {
        Assert.Equal(SelfDonationResult.Failed, await Donate(Allowed(), isWallItem, spriteId, "", amount));
        Assert.Empty(_given);
        Assert.Empty(_logged);
    }

    [Fact]
    public async Task RefusedGrantFails()
    {
        _outcome = GrantOutcome.Fail(GrantOutcome.FurnitureNotGrantable);
        Assert.Equal(SelfDonationResult.Failed, await Donate(Allowed(), false, FloorSprite, "", 1));
        Assert.Empty(_logged);
    }

    [Fact]
    public async Task APosterIsCreatedWithItsPosterId()
    {
        Assert.Equal(SelfDonationResult.Success, await Donate(Allowed(), true, PosterSprite, "12", 3));
        Assert.Equal([(7, 123u, 3, "12")], _given);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1 2")]
    [InlineData("12<b>")]
    [InlineData("1\t2")]
    [InlineData("12;3")]
    [InlineData("123456789012345678901")]
    public async Task APosterWithoutAPlainShortPosterIdFails(string posterId)
    {
        Assert.Equal(SelfDonationResult.Failed, await Donate(Allowed(), true, PosterSprite, posterId, 1));
        Assert.Empty(_given);
    }

    [Fact]
    public async Task OtherFurniIgnoreThePosterId()
    {
        Assert.Equal(SelfDonationResult.Success, await Donate(Allowed(), true, FloorSprite, "12", 1));
        Assert.Equal([(7, 121u, 1, "")], _given);
    }

    [Fact]
    public async Task LimitedEditionFurniIsRefused()
    {
        Assert.Equal(SelfDonationResult.Failed, await Donate(Allowed(), false, LimitedSprite, "", 1));
        Assert.Empty(_given);
        Assert.Empty(_logged);
    }

    [Fact]
    public async Task FurniWithALimitedItemInTheHotelIsRefused()
    {
        _limitedInHotel.Add(120);

        Assert.Equal(SelfDonationResult.Failed, await Donate(Allowed(), false, FloorSprite, "", 1));
        Assert.Empty(_given);
        Assert.Empty(_logged);
    }

    [Fact]
    public async Task EverySuccessfulDonationWritesOneStaffLogEntry()
    {
        Assert.Equal(SelfDonationResult.Success, await Donate(Allowed(), true, PosterSprite, "12", 3));

        var (userId, data, machineId) = Assert.Single(_logged);
        Assert.Equal(7, userId);
        Assert.Equal("machine-7", machineId);
        Assert.Contains("poster", data);
        Assert.Contains("12", data);
        Assert.Contains("3", data);
    }

    [Fact]
    public async Task HandlerReadsTheAirLayoutAndAnswersWithTheResultCode()
    {
        var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = 7 });
        var packet = HabbiconTestSupport.Incoming(true, 3000, "poster", 4, "");
        (bool, int, string, int)? asked = null;
        var donations = CatalogSnapshotTestSupport.Proxy<ISelfDonationService>((_, args) =>
        {
            asked = ((bool)args[1]!, (int)args[2]!, (string)args[3]!, (int)args[4]!);

            return Task.FromResult(SelfDonationResult.NotAllowed);
        });

        await new SelfDonateItemEvent(donations).Parse(client, packet);

        Assert.Equal((true, 3000, "poster", 4), asked);
        Assert.False(packet.HasDataRemaining());
        var (header, payload) = Assert.Single(sent);
        Assert.Equal(ServerPacketHeader.SelfDonationResultComposer, header);
        Assert.Equal(1, BinaryPrimitives.ReadInt32BigEndian(payload));
    }

    [Fact]
    public async Task SanctionStatusRequestAnswersWithTheSanctionList()
    {
        var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = 7 });

        await new GetSanctionStatusEvent().Parse(client, HabbiconTestSupport.Incoming());

        var (header, payload) = Assert.Single(sent);
        Assert.Equal(ServerPacketHeader.SanctionStatusComposer, header);
        Assert.Equal(0, BinaryPrimitives.ReadInt32BigEndian(payload));
    }

    private Task<SelfDonationResult> Donate(GameClient client, bool isWallItem, int spriteId, string posterId, int amount)
    {
        var limited = new ItemDefinition { Id = 124, SpriteId = LimitedSprite, Type = ItemType.Floor, ItemName = "rare_ltd" };
        var definitions = new Dictionary<uint, ItemDefinition>
        {
            [120] = new() { Id = 120, SpriteId = FloorSprite, Type = ItemType.Floor, ItemName = "chair" },
            [121] = new() { Id = 121, SpriteId = FloorSprite, Type = ItemType.Wall, ItemName = "shelf" },
            [122] = new() { Id = 122, SpriteId = 3001, Type = ItemType.Floor },
            [123] = new() { Id = 123, SpriteId = PosterSprite, Type = ItemType.Wall, ItemName = "poster" },
            [124] = limited
        };
        var pages = new List<CatalogPage>
        {
            new()
            {
                Offers =
                {
                    [1] = new CatalogOffer { Id = 1, Products = [new CatalogProduct { Type = CatalogProductType.Furni, Definition = definitions[120] }] },
                    [2] = new CatalogOffer { Id = 2, Enabled = false, LimitedStack = 10, LimitedSells = 10,
                        Products = [new CatalogProduct { Type = CatalogProductType.Furni, Definition = limited }] }
                }
            }
        };
        var itemData = CatalogSnapshotTestSupport.Proxy<IItemDataManager>((method, _) => method == "get_Items" ? definitions : throw new InvalidOperationException(method));
        var catalog = CatalogSnapshotTestSupport.Proxy<ICatalogManager>((method, _) => method == "get_Pages" ? pages : throw new InvalidOperationException(method));
        var commands = CatalogSnapshotTestSupport.Proxy<ICommandManager>((method, args) =>
        {
            Assert.Equal(nameof(ICommandManager.LogCommand), method);
            _logged.Add(((int)args[0]!, (string)args[1]!, (string?)args[2]));

            return null;
        });
        var grants = CatalogSnapshotTestSupport.Proxy<IUserGrantService>((method, args) =>
        {
            Assert.Equal(nameof(IUserGrantService.GiveFurni), method);
            _given.Add(((int)args[0]!, (uint)args[1]!, (int)args[2]!, (string)args[3]!));

            return Task.FromResult(_outcome);
        });

        var store = CatalogSnapshotTestSupport.Proxy<ISelfDonationStore>((_, args) => _limitedInHotel.Contains((uint)args[0]!));

        return new SelfDonationService(grants, itemData, catalog, commands, store).Donate(client, isWallItem, spriteId, posterId, amount);
    }

    private static GameClient Allowed() => Client([PermissionKeys.CatalogSelfDonation]);

    private static GameClient Client(string[] rights) =>
        HabbiconTestSupport.Client(new Habbo { Id = 7, MachineId = "machine-7", Access = EditorTestSupport.Access(rights) }).Client;
}
