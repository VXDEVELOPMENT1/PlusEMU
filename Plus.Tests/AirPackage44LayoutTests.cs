using System.Data;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Preferences;
using Plus.Communication.Packets.Incoming.Sound;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.Communication.Packets.Outgoing.Sound;
using Plus.Database;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public sealed class AirPackage44LayoutTests
{
    private const string MigrationFile = "Database/Migrations/192_AccountKeyboardLayout.sql";

    private static UserProfileService Profiles(IDatabase database) =>
        new(null!, null!, null!, null!, database, TimeProvider.System, null!, null!, null!, null!);

    private static List<object> Writes(IServerPacket composer)
    {
        var packet = new HabbiconTestSupport.RecordingPacket();
        composer.Compose(packet);

        return packet.Writes;
    }

    [Fact]
    public void WiredEnvironmentEndsWithNoListenedInputsAndNoCustomInputWindow()
    {
        Assert.Equal(new object[] { true, 2, "ACH_A", "ACH_B", 0, false }, Writes(new WiredEnvironmentComposer(true, ["ACH_A", "ACH_B"])));
        Assert.Equal(new object[] { false, 0, 0, false }, Writes(new WiredEnvironmentComposer(false)));
    }

    [Fact]
    public void WiredContextMenusListItemIdTextAndEnabled()
    {
        Assert.Equal(new object[] { 5, true, 1, 42, "Wave", false }, Writes(new WiredClickUserResponseComposer(5, true, [new(42, "Wave", false)])));
        Assert.Equal(new object[] { -9, 0 }, Writes(new WiredClickFurniResponseComposer(-9, [])));
    }

    [Theory]
    [InlineData(KeyboardLayout.Qwerty)]
    [InlineData(KeyboardLayout.Qwertz)]
    public void AccountSettingsEndWithTheKeyboardLayoutAndTheWiredVolume(KeyboardLayout layout)
    {
        var writes = Writes(new SoundSettingsComposer([10, 20, 30, 40], false, false, false, 1, WiredAccountPreferences.Default, ChatDisplayPreferences.Default, layout));

        Assert.Equal(new object[] { (int)layout, 40 }, writes[^2..]);
        Assert.Equal(new object[] { 10, 20, 30 }, writes[..3]);
    }

    [Fact]
    public void KeyboardLayoutHasTheOfficialIdAndAHandler()
    {
        using var manager = new PacketManager([new SetKeyboardLayoutPreferenceEvent(Profiles(new FailingDatabase()))], NullLogger<PacketManager>.Instance);

        Assert.Equal(1564u, ClientPacketHeader.SetKeyboardLayoutPreferenceEvent);
        Assert.True(manager.IsRegistered(1564));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AValidKeyboardLayoutReachesTheDatabaseWrite(int layout)
    {
        var habbo = new Habbo { Id = 7 };
        var (session, sent) = HabbiconTestSupport.Client(habbo);
        var handler = new SetKeyboardLayoutPreferenceEvent(Profiles(new FailingDatabase()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Parse(session, HabbiconTestSupport.Incoming(layout)));

        Assert.Equal(KeyboardLayout.Qwerty, habbo.KeyboardLayout);
        Assert.Empty(sent);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    [InlineData(256)]
    public async Task AnUnknownKeyboardLayoutIsIgnored(int layout)
    {
        var habbo = new Habbo { Id = 7, KeyboardLayout = KeyboardLayout.Azerty };
        var (session, sent) = HabbiconTestSupport.Client(habbo);
        var handler = new SetKeyboardLayoutPreferenceEvent(Profiles(new FailingDatabase()));

        await handler.Parse(session, HabbiconTestSupport.Incoming(layout));
        await handler.Parse(session, HabbiconTestSupport.Incoming());

        Assert.Equal(KeyboardLayout.Azerty, habbo.KeyboardLayout);
        Assert.Empty(sent);
    }

    [Fact]
    public void TheFreshInstallTableHoldsTheKeyboardLayoutAfterTheVolumes()
    {
        var install = File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql")).Replace("\r\n", "\n");

        Assert.Contains("  `volume` varchar(15) NOT NULL DEFAULT '100,100,100',\n  `keyboard_layout` tinyint(4) NOT NULL DEFAULT 0,\n", install);
    }

    [RoomComponentDatabaseFact]
    public async Task KeyboardLayoutAndWiredVolumeAreStoredPerAccountAndSentBack()
    {
        var root = Environment.GetEnvironmentVariable("ROOM_COMPONENT_DATABASE")!;
        var schema = "task_keyboard_layout_" + Guid.NewGuid().ToString("N");
        using var server = new MySqlConnection(root);
        server.Execute($"CREATE DATABASE `{schema}`");

        try {
            var database = new ProbeDatabase(new MySqlConnectionStringBuilder(root) { Database = schema }.ConnectionString);
            using var connection = database.Connection();
            connection.Execute("CREATE TABLE users_settings(user_id INT PRIMARY KEY, volume VARCHAR(15) NOT NULL DEFAULT '100,100,100'); INSERT INTO users_settings(user_id) VALUES(7),(8)");
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(MigrationFile)));
            connection.Execute(File.ReadAllText(HabbiconPacketTests.Repo(MigrationFile)));
            Assert.Equal([0, 0], connection.Query<int>("SELECT keyboard_layout FROM users_settings ORDER BY user_id"));

            var habbo = new Habbo { Id = 7, ClientVolume = [100, 100, 100, 100] };
            var (session, sent) = HabbiconTestSupport.Client(habbo);
            var profiles = Profiles(database);

            await new SetKeyboardLayoutPreferenceEvent(profiles).Parse(session, HabbiconTestSupport.Incoming(2));
            await new SetSoundSettingsEvent(profiles).Parse(session, HabbiconTestSupport.Incoming(10, 20, 30, 40));
            await new SetSoundSettingsEvent(profiles).Parse(session, HabbiconTestSupport.Incoming(50, 60, 70));

            Assert.Equal(KeyboardLayout.Qwertz, habbo.KeyboardLayout);
            Assert.Equal(new[] { 50, 60, 70, 40 }, habbo.ClientVolume);
            Assert.Equal((2, "50,60,70,40"), connection.QuerySingle<(int, string)>("SELECT keyboard_layout, volume FROM users_settings WHERE user_id = 7"));
            Assert.Equal((0, "100,100,100"), connection.QuerySingle<(int, string)>("SELECT keyboard_layout, volume FROM users_settings WHERE user_id = 8"));

            var writes = Writes(SoundSettingsComposer.For(habbo));
            Assert.Equal(new object[] { 2, 40 }, writes[^2..]);
            Assert.Empty(sent);
        }
        finally {
            server.Execute($"DROP DATABASE `{schema}`");
        }
    }

    private sealed class FailingDatabase : IDatabase
    {
        public bool IsConnected() => true;
        public IDbConnection Connection() => throw new InvalidOperationException("Write failed");
    }

    private sealed class ProbeDatabase(string connectionString) : IDatabase
    {
        public bool IsConnected() => true;
        public IDbConnection Connection() => new MySqlConnection(connectionString);
    }
}
