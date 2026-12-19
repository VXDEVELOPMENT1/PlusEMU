using Microsoft.Extensions.Logging.Abstractions;
using System.Text;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms.Chat.Commands;
using Plus.HabboHotel.Rooms.Chat.Commands.Administrator;
using Plus.HabboHotel.Rooms.Chat.Commands.Moderator;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public partial class PlacedFurniRoomTests
{
    // The client reads one string for incoming 367, and a message plus a link for incoming 3409.
    private const uint AirBroadcastMessageAlert = 3464;
    private const uint AirModeratorMessage = 3203;

    [Fact]
    public async Task HotelAlertSendsOnlyTheMessageTheAirBroadcastAlertReads()
    {
        var (commands, sent) = HotelAlertCommands();

        Assert.True(await commands.Parse(_client, ":ha hello world"));

        Assert.Equal([(AirBroadcastMessageAlert, new object[] { "hello world\r\n- johndoe" })], sent.Select(Wire));
    }

    [Fact]
    public async Task HotelAlertWithLinkSendsTheAirAlertThatCarriesALink()
    {
        var (commands, sent) = HotelAlertCommands();

        Assert.True(await commands.Parse(_client, ":hal https://example.com hello world"));

        Assert.Equal([(AirModeratorMessage, new object[] { "hello world\r\n- johndoe", "https://example.com" })], sent.Select(Wire));
    }

    [Theory]
    [InlineData(":hal hello everyone")]
    [InlineData(":hal https://example.com")]
    [InlineData(":hal")]
    public async Task HotelAlertWithLinkSendsNothingWithoutALinkAndAMessage(string input)
    {
        var (commands, sent) = HotelAlertCommands();

        Assert.True(await commands.Parse(_client, input));

        Assert.Empty(sent);
        Assert.Equal("Please enter a link and a message: :hal %link% %message%. Use :ha for an alert without a link.", LastWhisper());
    }

    [Fact]
    public async Task CommandListShowsThatHotelAlertWithLinkTakesTheLinkFirst()
    {
        var (commands, _) = HotelAlertCommands();

        Assert.True(await commands.Parse(_client, ":commands"));

        var list = Encoding.UTF8.GetString(_client.Packets.Single(packet => packet.Header == ServerPacketHeader.MOTDNotificationComposer).Body);
        Assert.Contains(":hal %link% %message% - ", list);
    }

    [Fact]
    public async Task RoomAlertShowsTheTypedTextToVisitorsWithoutMarkup()
    {
        EnterAsOwner();
        AddLeaver(out var visitor);
        _client.GetHabbo().Access = UserAccess.Create([], [new(PermissionKeys.CommandRoomalert, false)]);
        var clients = Proxy<IGameClientManager>((method, _) => throw new InvalidOperationException(method));
        var commands = new CommandManager([new RoomAlertCommand()], clients, _database, _interactionClock, NullLogger<CommandManager>.Instance);
        visitor.Packets.Clear();

        Assert.True(await commands.Parse(_client, ":roomalert <a href=\"https://evil.example/hk\">Open</a> <b>now</b>"));

        var alert = Assert.Single(visitor.Packets, packet => packet.Header == ServerPacketHeader.BroadcastMessageAlertComposer);
        var text = Encoding.UTF8.GetString(alert.Body.AsSpan(2));
        Assert.Contains("https://evil.example/hk", text);
        Assert.DoesNotContain('<', text);
        Assert.DoesNotContain('>', text);
    }

    private (CommandManager Commands, List<IServerPacket> Sent) HotelAlertCommands()
    {
        EnterAsOwner();
        _client.GetHabbo().Username = "johndoe";
        _client.GetHabbo().Access = UserAccess.Create([], [new(PermissionKeys.CommandHa, false), new(PermissionKeys.CommandHal, false)]);
        _client.Packets.Clear();
        var sent = new List<IServerPacket>();
        var clients = Proxy<IGameClientManager>((method, args) => method == nameof(IGameClientManager.SendPacket)
            ? RecordAlert(sent, (IServerPacket)args[0]!)
            : throw new InvalidOperationException(method));

        return (new CommandManager([new HotelAlertCommand(clients), new HalCommand(clients)], clients, _database, _interactionClock, NullLogger<CommandManager>.Instance), sent);
    }

    private static object? RecordAlert(List<IServerPacket> sent, IServerPacket packet)
    {
        sent.Add(packet);

        return null;
    }

    private static (uint Header, object[] Writes) Wire(IServerPacket packet)
    {
        var recording = new HabbiconTestSupport.RecordingPacket();
        packet.Compose(recording);

        return (packet.MessageId, recording.Writes.ToArray());
    }
}
