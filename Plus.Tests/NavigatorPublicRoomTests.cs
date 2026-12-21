using System.Collections.Concurrent;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;
using Plus.Communication.Attributes;
using Plus.Communication.Flash;
using Plus.Communication.Packets.Incoming.Navigator;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Navigator;
using Plus.Core.Settings;
using Plus.Database;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Navigator;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Chat.Commands;
using Plus.HabboHotel.Rooms.Chat.Commands.Moderator;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public sealed class NavigatorPublicRoomTests
{
    [FoundationSchemaDatabaseFact]
    public void PublicRoomsAreAddedAndRemovedInTheDatabaseAndTheNavigator()
    {
        var serverConnection = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "navigator_public_tests_" + Guid.NewGuid().ToString("N");
        using var server = new MySqlConnection(serverConnection);
        server.Execute($"CREATE DATABASE `{schema}`");

        try {
            var database = new RawDatabase(new MySqlConnectionStringBuilder(serverConnection) { Database = schema }.ConnectionString);
            using var connection = database.Connection();
            connection.Execute("""
                CREATE TABLE navigator_categories (id INT PRIMARY KEY, category VARCHAR(35) NOT NULL, category_identifier VARCHAR(35) NOT NULL,
                    public_name VARCHAR(50) NOT NULL, view_mode VARCHAR(20) NOT NULL, required_permission VARCHAR(100) NULL, category_type VARCHAR(30) NOT NULL,
                    search_allowance VARCHAR(30) NOT NULL, enabled TINYINT(1) NOT NULL DEFAULT 1, order_id INT NOT NULL DEFAULT 0);
                CREATE TABLE navigator_publics (room_id INT PRIMARY KEY, caption VARCHAR(64) NOT NULL, description VARCHAR(150) NOT NULL,
                    image_url TEXT NOT NULL, order_num INT NOT NULL DEFAULT 1, enabled TINYINT(1) NOT NULL DEFAULT 1);
                INSERT INTO navigator_publics VALUES (3,'Welcome','Say hi','welcome.png',4,1),(9,'Old','','',1,0);
                """);
            var rooms = new Rooms(new RoomData { Id = 5, Name = "Cafe", Description = "Coffee" }, new RoomData { Id = 9, Name = "Lounge", Description = "" });
            var navigator = new NavigatorManager(database, NullLogger<NavigatorManager>.Instance, rooms, Unused<ISettingsManager>());
            navigator.Init();

            Assert.Equal(PublicRoomChange.Added, navigator.SetPublic(5, true));
            Assert.Equal(PublicRoomChange.AlreadyPublic, navigator.SetPublic(5, true));
            Assert.Equal(new[] { 3, 5 }, navigator.FeaturedRooms.Select(room => room.RoomId));
            Assert.True(navigator.TryGetFeaturedRoom(5, out var cafe));
            Assert.Equal(("Cafe", "Coffee", ""), (cafe.Caption, cafe.Description, cafe.Image));

            Assert.Equal(PublicRoomChange.Added, navigator.SetPublic(9, true));
            Assert.Equal(new[] { 3, 5, 9 }, navigator.FeaturedRooms.Select(room => room.RoomId));
            Assert.Equal(PublicRoomChange.NoSuchRoom, navigator.SetPublic(404, true));
            Assert.Equal(PublicRoomChange.NoSuchRoom, navigator.SetPublic(404, false));

            var reloaded = new NavigatorManager(database, NullLogger<NavigatorManager>.Instance, rooms, Unused<ISettingsManager>());
            reloaded.Init();
            Assert.Equal(new[] { 3, 5, 9 }, reloaded.FeaturedRooms.Select(room => room.RoomId));

            Assert.Equal(PublicRoomChange.Removed, navigator.SetPublic(5, false));
            Assert.Equal(PublicRoomChange.NotPublic, navigator.SetPublic(5, false));
            Assert.False(navigator.TryGetFeaturedRoom(5, out _));
            Assert.Equal(new[] { 3, 9 }, navigator.FeaturedRooms.Select(room => room.RoomId));
            Assert.Equal(new[] { 3, 9 }, connection.Query<int>("SELECT room_id FROM navigator_publics ORDER BY room_id"));
        }
        finally {
            server.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task TheStaffPickButtonTogglesTheRoomInThePublicTab(bool isPublic, bool expected)
    {
        var navigator = new FakeNavigator(isPublic ? [42] : []);
        var (client, _) = HabbiconTestSupport.Client(new Habbo { Id = 7 });

        await new ToggleStaffPickEvent(navigator).Parse(client, HabbiconTestSupport.Incoming(42));

        Assert.Equal([(42u, expected)], navigator.Changes);
        Assert.Equal([PermissionKeys.NavigatorStaffPick], typeof(ToggleStaffPickEvent).GetCustomAttribute<RequiresPermissionAttribute>()!.Permissions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RoomInfoMarksAPublicRoomAsStaffPicked(bool isPublic)
    {
        var rooms = new Rooms(new RoomData { Id = 42, Name = "Cafe", OwnerName = "owner" });
        var service = new GuestRoomInfoService(rooms, new FakeNavigator(isPublic ? [42] : []), TimeProvider.System);

        var snapshot = service.Capture(42, new Habbo { Username = "visitor" }, false, true)!;
        var packet = new HabbiconTestSupport.RecordingPacket();
        new GetGuestRoomResultComposer(snapshot).Compose(packet);

        Assert.Equal(isPublic, snapshot.StaffPick);
        var flags = packet.Writes.IndexOf(56);
        Assert.Equal(new object[] { true, isPublic }, packet.Writes.Skip(flags + 1).Take(2));
    }

    [Theory]
    [InlineData("makepublic", PublicRoomChange.Added, "Room 7 is now in the Public tab.")]
    [InlineData("makepublic", PublicRoomChange.AlreadyPublic, "Room 7 is already in the Public tab.")]
    [InlineData("removepublic", PublicRoomChange.Removed, "Room 7 is no longer in the Public tab.")]
    [InlineData("removepublic", PublicRoomChange.NotPublic, "Room 7 is not in the Public tab.")]
    [InlineData("makepublic", PublicRoomChange.NoSuchRoom, "Room 7 does not exist.")]
    public void CommandsUseTheCurrentRoomByDefault(string key, PublicRoomChange result, string reply)
    {
        var navigator = new FakeNavigator([]) { Result = result };
        var (room, staff) = InRoom();

        Command(key, navigator).Execute(staff.Client, room, []);

        Assert.Equal([(7u, key == "makepublic")], navigator.Changes);
        Assert.Equal(reply, Whisper(staff.Sent));
    }

    [Fact]
    public void CommandsTakeAnotherRoomIdAndRejectABadOne()
    {
        var navigator = new FakeNavigator([]);
        var (room, staff) = InRoom();

        Command("makepublic", navigator).Execute(staff.Client, room, ["12"]);
        Command("removepublic", navigator).Execute(staff.Client, room, ["13"]);
        Assert.Equal([(12u, true), (13u, false)], navigator.Changes);

        staff.Sent.Clear();
        Command("makepublic", navigator).Execute(staff.Client, room, ["abc"]);
        Assert.Equal("Please enter a valid room id.", Whisper(staff.Sent));
        Assert.Equal(2, navigator.Changes.Count);
    }

    [Theory]
    [InlineData("makepublic")]
    [InlineData("removepublic")]
    public void EachCommandHasItsOwnRegisteredPermission(string key)
    {
        var command = Command(key, new FakeNavigator([]));

        Assert.Equal(key, command.Key);
        Assert.Equal("command." + key, ((ICommandBase)command).Permission);
        Assert.Contains(PermissionKeys.All, permission => permission.Key == "command." + key);
    }

    [FoundationSchemaDatabaseFact]
    public void TheMigrationGrantsTheCommandsToEveryRoleThatCanPickRooms()
    {
        var serverConnection = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "navigator_public_grant_tests_" + Guid.NewGuid().ToString("N");
        using var server = new MySqlConnection(serverConnection);
        server.Execute($"CREATE DATABASE `{schema}`");

        try {
            using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(serverConnection) { Database = schema, AllowUserVariables = true }.ConnectionString);
            connection.Execute("""
                CREATE TABLE role_permissions (role_id INT NOT NULL, permission_key VARCHAR(191) NOT NULL, PRIMARY KEY (role_id, permission_key));
                INSERT INTO role_permissions VALUES (1,'command.bh'),(7,'navigator.staff_pick'),(9,'navigator.staff_pick'),(9,'command.makepublic');
                """);
            var migration = File.ReadAllText(HabbiconPacketTests.Repo("Database/Migrations/185_PublicRoomCommands.sql"));

            connection.Execute(migration);
            connection.Execute(migration);

            Assert.Equal(["7 command.makepublic", "7 command.removepublic", "9 command.makepublic", "9 command.removepublic"],
                connection.Query<string>("SELECT CONCAT(role_id, ' ', permission_key) FROM role_permissions WHERE permission_key LIKE 'command.%public' ORDER BY 1"));
        }
        finally {
            server.Execute($"DROP DATABASE IF EXISTS `{schema}`");
        }
    }

    private static IChatCommand Command(string key, INavigatorManager navigator) =>
        key == "makepublic" ? new MakePublicCommand(navigator) : new RemovePublicCommand(navigator);

    private static (Room, (GameClient Client, List<(uint Header, byte[] Payload)> Sent)) InRoom()
    {
        var room = (Room)RuntimeHelpers.GetUninitializedObject(typeof(Room));
        room.Id = 7;
        var manager = new RoomUserManager(room, TestRoomUserStore.Instance, TimeProvider.System, new TestRewardProgress(), TestChatEmotions.Unused,
            TestBotAiFactory.Inert, TestGameClientManager.Empty, TestItemRuntime.Travel, TestItemRuntime.Settings);
        typeof(Room).GetField("_roomUserManager", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(room, manager);
        var users = (ConcurrentDictionary<int, RoomUser>)typeof(RoomUserManager).GetField("_users", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(manager)!;
        var habbo = new Habbo { Id = 10, Username = "Sam", CurrentRoom = room };
        var (client, sent) = HabbiconTestSupport.Client(habbo);
        habbo.Client = client;
        var user = new RoomUser(10, 7, 1, room, client, TestChatEmotions.Unused, TestRewardProgress.Unused) { UserId = 10 };
        users[user.VirtualId] = user;

        return (room, (client, sent));
    }

    private static string Whisper(List<(uint Header, byte[] Payload)> sent)
    {
        var packet = new FlashIncomingPacket { Buffer = Assert.Single(sent, packet => packet.Header == ServerPacketHeader.WhisperComposer).Payload };
        packet.ReadInt();

        return packet.ReadString();
    }

    private static T Unused<T>() where T : class => CatalogSnapshotTestSupport.Proxy<T>((method, _) => throw new InvalidOperationException(method));

    private sealed class FakeNavigator(uint[] publics) : INavigatorManager
    {
        public PublicRoomChange Result { get; init; } = PublicRoomChange.Added;
        public List<(uint RoomId, bool IsPublic)> Changes { get; } = [];

        public PublicRoomChange SetPublic(uint roomId, bool isPublic)
        {
            Changes.Add((roomId, isPublic));

            return Result;
        }

        public bool TryGetFeaturedRoom(uint roomId, [NotNullWhen(true)] out FeaturedRoom? publicRoom)
        {
            publicRoom = publics.Contains(roomId) ? new((int)roomId, "", "", "") : null;

            return publicRoom != null;
        }

        public void Init() => throw new InvalidOperationException();
        public List<SearchResultList> GetCategoriessForSearch(string category) => throw new InvalidOperationException();
        public IReadOnlyCollection<SearchResultList> GetResultByIdentifier(string category) => throw new InvalidOperationException();
        public IReadOnlyCollection<SearchResultList> FlatCategories => throw new InvalidOperationException();
        public IReadOnlyCollection<SearchResultList> EventCategories => throw new InvalidOperationException();
        public IReadOnlyCollection<TopLevelItem> TopLevelItems => throw new InvalidOperationException();
        public IReadOnlyCollection<SearchResultList> SearchResultLists => throw new InvalidOperationException();
        public bool TryGetTopLevelItem(int id, [NotNullWhen(true)] out TopLevelItem? topLevelItem) => throw new InvalidOperationException();
        public bool TryGetSearchResultList(int id, [NotNullWhen(true)] out SearchResultList? searchResultList) => throw new InvalidOperationException();
        public IReadOnlyCollection<FeaturedRoom> FeaturedRooms => throw new InvalidOperationException();
        public Task SaveHomeRoom(GameClient session, uint roomId) => throw new InvalidOperationException();
    }

    private sealed class Rooms(params RoomData[] rooms) : IRoomDataLoader
    {
        public List<RoomData> GetRoomsDataByOwnerSortByName(int ownerId) => throw new InvalidOperationException();

        public bool TryGetData(uint roomId, [NotNullWhen(true)] out RoomData? data)
        {
            data = rooms.FirstOrDefault(room => room.Id == roomId);

            return data != null;
        }
    }

    private sealed class RawDatabase(string connectionString) : IDatabase
    {
        public IDbConnection Connection() => new MySqlConnection(connectionString);
        public bool IsConnected() => true;
    }
}
