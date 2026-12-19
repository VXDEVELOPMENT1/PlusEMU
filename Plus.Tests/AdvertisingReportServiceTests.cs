using System.Data;
using System.Reflection;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Plus.Communication.Packets.Incoming.Help;
using Plus.Communication.Packets.Outgoing;
using Plus.Database;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Moderation;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

public sealed class AdvertisingReportServiceTests
{
    private static readonly DateTimeOffset Now = new(2042, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void CooldownOpensAtTheExactCapturedDeadline(int secondsFromNow, bool allowed)
    {
        var reporter = new Habbo { Id = 1, AdvertisingReportAvailableAt = Now.AddSeconds(secondsFromNow) };
        var target = new Habbo { Id = 2, HasSpoken = true };
        var (client, sent) = HabbiconTestSupport.Client(reporter);
        var (targetClient, _) = HabbiconTestSupport.Client(target);
        var reports = 0;
        var manager = Manager((method, _) => method switch
        {
            "GetClientByUserId" => targetClient,
            "DoAdvertisingReport" => RecordReport(),
            _ => throw new NotSupportedException(method)
        });
        var clock = new FixedClock();

        new AdvertisingReportService(manager, clock).Submit(client, target.Id);

        Assert.Equal(allowed ? 1 : 0, reports);
        Assert.Equal(allowed, target.AdvertisingReported);
        Assert.Equal(allowed ? Now.AddMinutes(5) : Now.AddSeconds(secondsFromNow), reporter.AdvertisingReportAvailableAt);
        Assert.Equal(1, clock.Reads);
        Assert.Single(sent);
        object? RecordReport()
        {
            reports++;

            return null;
        }
    }

    [Fact]
    public void UnlimitedReportsUseTheSameCapturedInstantAndAllowAlreadyReportedTargets()
    {
        var reporter = new Habbo
        {
            Id = 1,
            Access = UserAccess.Create([], [new(PermissionKeys.ChatReportUnlimited, false)])
        };
        var target = new Habbo { Id = 2, HasSpoken = true, AdvertisingReported = true };
        var (client, _) = HabbiconTestSupport.Client(reporter);
        var (targetClient, _) = HabbiconTestSupport.Client(target);
        var reports = 0;
        var manager = Manager((method, _) => method switch
        {
            "GetClientByUserId" => targetClient,
            "DoAdvertisingReport" => RecordReport(),
            _ => throw new NotSupportedException(method)
        });
        var clock = new FixedClock();
        var service = new AdvertisingReportService(manager, clock);

        service.Submit(client, target.Id);
        service.Submit(client, target.Id);

        Assert.Equal(2, reports);
        Assert.Equal(Now, reporter.AdvertisingReportAvailableAt);
        Assert.Equal(2, clock.Reads);
        object? RecordReport()
        {
            reports++;

            return null;
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SelfOrBlockedReportsCannotResolveTheTarget(bool self, bool blocked)
    {
        var reporter = new Habbo { Id = 1, AdvertisingReportedBlocked = blocked };
        var (client, sent) = HabbiconTestSupport.Client(reporter);
        var manager = Manager((method, _) => throw new InvalidOperationException(method));
        var clock = new FixedClock();

        new AdvertisingReportService(manager, clock).Submit(client, self ? 1 : 2);

        Assert.Equal(0, clock.Reads);
        Assert.Null(reporter.AdvertisingReportAvailableAt);
        Assert.Equal(blocked ? 1 : 0, sent.Count);
    }

    [Fact]
    public async Task HandlerDecodesAndDelegatesTheTargetId()
    {
        var service = new RecordingService();
        await new SubmitBullyReportEvent(service).Parse(null!, HabbiconTestSupport.Incoming(42));
        Assert.Equal(42, service.TargetId);
    }

    [Fact]
    public void ReportShowsTheChatLinesToModeratorsWithoutMarkup()
    {
        var lines = new DataTable();
        lines.Columns.Add("message", typeof(string));
        lines.Rows.Add("Open in housekeeping</a>");
        lines.Rows.Add("<a href=\"https://evil.example/hk\">");
        var clients = new GameClientManager(new ChatLogDatabase(lines), NullLogger<GameClientManager>.Instance);
        var (moderator, sent) = HabbiconTestSupport.Client(new Habbo
        {
            Id = 3,
            Username = "moderator",
            Access = UserAccess.Create([], [new(PermissionKeys.ModerationTool, false)])
        });
        clients.RegisterClient(moderator, 3, "moderator");
        var (reporter, _) = HabbiconTestSupport.Client(new Habbo { Id = 1, Username = "reporter" });
        var (target, _) = HabbiconTestSupport.Client(new Habbo { Id = 2, Username = "target" });

        clients.DoAdvertisingReport(reporter, target);

        var (header, payload) = Assert.Single(sent);
        Assert.Equal(ServerPacketHeader.MOTDNotificationComposer, header);
        var text = Encoding.UTF8.GetString(payload.AsSpan(6));
        Assert.Contains("Open in housekeeping", text);
        Assert.Contains("https://evil.example/hk", text);
        Assert.DoesNotContain('<', text);
        Assert.DoesNotContain('>', text);
    }

    private static IGameClientManager Manager(Func<string, object?[], object?> invoke)
    {
        var manager = DispatchProxy.Create<IGameClientManager, ManagerProxy>();
        ((ManagerProxy)(object)manager).Call = invoke;

        return manager;
    }

    public class ManagerProxy : DispatchProxy
    {
        public Func<string, object?[], object?> Call { get; set; } = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => Call(method!.Name, args!);
    }

    private sealed class FixedClock : TimeProvider
    {
        public int Reads { get; private set; }
        public override DateTimeOffset GetUtcNow()
        {
            Reads++;

            return Now;
        }
    }

    private sealed class ChatLogDatabase(DataTable lines) : IDatabase
    {
        public bool IsConnected() => true;
        public IDbConnection Connection() => new PlacedFurniRoomTests.NoOpConnection(read: _ => lines);
    }

    private sealed class RecordingService : IAdvertisingReportService
    {
        public int TargetId { get; private set; }
        public void Submit(GameClient reporter, int targetId) => TargetId = targetId;
    }
}
