using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Incoming.Groups;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Groups;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Rooms;
using Plus.Core.Settings;
using Xunit;

namespace Plus.Tests;

public sealed class GroupPresentationServiceTests
{
    [Fact]
    public async Task HandlersDecodePrimitiveRequestAndDelegate()
    {
        var presentation = new RecordingPresentationService();

        await new GetGroupMembersEvent(presentation).Parse(
            null!, HabbiconTestSupport.Incoming(7, -3, "Den", 2));
        await new GetBadgeEditorPartsEvent(presentation).Parse(
            null!, HabbiconTestSupport.Incoming());

        Assert.Equal(new GroupMembersRequest(7, -3, "Den", 2), presentation.Request);
        Assert.True(presentation.BadgeEditorShown);
    }

    [Fact]
    public void MissingGroupDoesNotPublish()
    {
        var (client, sent) = Client(1);
        var service = Service(GroupSource(null), new RecordingMemberStore());

        service.ShowMembers(client, new GroupMembersRequest(99, 0, "", 0));

        Assert.Empty(sent);
    }

    [Fact]
    public void MembersShowTheStorePageWithTheJoinDateAndTheInvitationId()
    {
        var group = Group(new GroupMembershipSnapshot([3], [1, 2], []));
        var joined = new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);
        var store = new RecordingMemberStore
        {
            Rows = [new GroupMemberRow(0, 1, "Creator", "hd-1", joined, 0), new GroupMemberRow(5, 4, "Invited", "hd-2", joined, 33)]
        };
        var service = Service(GroupSource(group), store);
        var (owner, ownerSent) = Client(1);

        service.ShowMembers(owner, new GroupMembersRequest(group.Id, 1, "CrE" + new string('x', 40), 4));

        var search = "cre" + new string('x', 27);
        Assert.Equal((group.Id, 1, 4, search, 14L, 14), Assert.Single(store.Calls));
        var members = DecodeMembers(Assert.Single(ownerSent).Payload);
        Assert.Equal(new[] { 0, 5 }, members.Roles);
        Assert.Equal(new[] { "Nov 19, 2026", "Nov 19, 2026" }, members.Dates);
        Assert.Equal(33, members.InvitationId);
        Assert.Equal((1, 4, search), (members.Page, members.RequestType, members.Search));
    }

    [Fact]
    public void OnlyManagersSeeRequestsAndInvitedUsers()
    {
        var group = Group(new GroupMembershipSnapshot([3], [1, 2], []));
        var store = new RecordingMemberStore();
        var service = Service(GroupSource(group), store);

        service.ShowMembers(Client(3).Client, new GroupMembersRequest(group.Id, 0, "", 2));
        service.ShowMembers(Client(2).Client, new GroupMembersRequest(group.Id, 0, "", 2));
        service.ShowMembers(Client(3).Client, new GroupMembersRequest(group.Id, 0, "", 4));

        Assert.Equal(new[] { 0, 2, 0 }, store.Calls.Select(call => call.Type));
    }

    [Fact]
    public void ANegativePageAsksForTheFirstPageAndAHugePageCannotOverflow()
    {
        var group = Group(new GroupMembershipSnapshot([3], [1], []));
        var store = new RecordingMemberStore();
        var service = Service(GroupSource(group), store);
        var (client, sent) = Client(1);

        service.ShowMembers(client, new GroupMembersRequest(group.Id, -1, "", 0));
        service.ShowMembers(client, new GroupMembersRequest(group.Id, int.MaxValue, "", 0));

        Assert.Equal(new[] { 0L, int.MaxValue * 14L }, store.Calls.Select(call => call.Offset));
        Assert.Equal(new[] { -1, int.MaxValue }, sent.Select(packet => DecodeMembers(packet.Payload).Page));
    }

    [Fact]
    public void GroupMembersComposerWritesExactCapturedFieldsAfterSourceMutation()
    {
        var group = Group(new GroupMembershipSnapshot([3], [1], []));
        var presentation = new GroupMembersPresentation(
            group.Id, group.Name, group.RoomId, group.Badge, 1,
            [new GroupMemberPresentation(0, 1, "Creator", "hd-1")],
            true, -2, 1, "Cre");
        var first = Compose(new GroupMembersComposer(presentation));

        group.Id = 99;
        group.Name = "Changed";
        group.RoomId = 100;
        group.Badge = "changed";
        var second = Compose(new GroupMembersComposer(presentation));

        Assert.Equal(first, second);
        Assert.Equal(new object[]
        {
            7, "Group", (uint)42, "b01014", 1, 1,
            0, 1, "Creator", "hd-1", "",
            true, 14, -2, 1, "Cre"
        }, second);
    }

    [Fact]
    public void BadgeEditorSendsEditorIdsAndThenTheBadgeCodeIdsOfEveryPart()
    {
        var bases = new List<GroupBadgeParts> { new(21, "base-a", "base-b", 65) };
        var symbols = new List<GroupBadgeParts> { new(1, "symbol-a", "symbol-b", 21), new(104, "symbol-c", "", 122) };
        var baseColours = new List<GroupColours> { new(3, "AA0000") };
        var symbolColours = new List<GroupColours> { new(4, "00AA00") };
        var backgrounds = new List<GroupColours> { new(5, "0000AA") };
        var groups = GroupSource(null, bases, symbols, baseColours, symbolColours, backgrounds);
        var service = Service(groups, new RecordingMemberStore());
        var (client, sent) = Client(1);

        service.ShowBadgeEditor(client);
        var payload = Assert.Single(sent).Payload.ToArray();
        bases.Clear();
        symbols.Clear();
        baseColours.Clear();
        symbolColours.Clear();
        backgrounds.Clear();

        var presentation = new BadgeEditorPresentation(
            [new BadgePartPresentation(65, 21, "base-a", "base-b")],
            [new BadgePartPresentation(21, 1, "symbol-a", "symbol-b"), new BadgePartPresentation(122, 104, "symbol-c", "")],
            [new BadgeColourPresentation(3, "AA0000")],
            [new BadgeColourPresentation(4, "00AA00")],
            [new BadgeColourPresentation(5, "0000AA")]);
        var expected = Compose(new BadgeEditorPartsComposer(presentation));

        Assert.Equal(new object[]
        {
            1, 65, "base-a", "base-b",
            2, 21, "symbol-a", "symbol-b", 122, "symbol-c", "",
            1, 3, "AA0000",
            1, 4, "00AA00",
            1, 5, "0000AA",
            1, 21,
            2, 1, 104
        }, expected);
        Assert.Equal(HabbiconTestSupport.Incoming(expected).Buffer.ToArray(), payload);
    }

    private static Group Group(GroupMembershipSnapshot membership, int creatorId = 1) => new(
        7, "Group", "Description", "b01014", 42, creatorId,
        DateTimeOffset.UnixEpoch, 0, 1, 2, 0, false, membership);

    private static (GameClient Client, List<(uint Header, byte[] Payload)> Sent) Client(int id) =>
        HabbiconTestSupport.Client(new Habbo { Id = id, Username = $"User{id}" });

    private static GroupPresentationService Service(IGroupManager groups, IGroupMemberStore members) =>
        new(groups, members, Proxy<IGroupListStore>((_, _) => throw new NotSupportedException()), Rooms(), Settings(), NoGroupInfo(), TimeProvider.System);

    private static IGroupManager GroupSource(
        Group? group,
        ICollection<GroupBadgeParts>? bases = null,
        ICollection<GroupBadgeParts>? symbols = null,
        ICollection<GroupColours>? baseColours = null,
        ICollection<GroupColours>? symbolColours = null,
        ICollection<GroupColours>? backgrounds = null) =>
        Proxy<IGroupManager>((method, args) => method switch
        {
            nameof(IGroupManager.TryGetGroup) => ReturnGroup(args, group),
            "get_BadgeBases" => bases ?? [],
            "get_BadgeSymbols" => symbols ?? [],
            "get_BadgeBaseColours" => baseColours ?? [],
            "get_BadgeSymbolColours" => symbolColours ?? [],
            "get_BadgeBackColours" => backgrounds ?? [],
            _ => throw new NotSupportedException(method)
        });

    private static bool ReturnGroup(object?[] args, Group? group)
    {
        args[1] = group;

        return group != null && (int)args[0]! == group.Id;
    }

    private static object[] Compose(IServerPacket composer)
    {
        var packet = new HabbiconTestSupport.RecordingPacket();
        composer.Compose(packet);

        return packet.Writes.ToArray();
    }

    private static MembersPayload DecodeMembers(byte[] payload)
    {
        var reader = new PacketReader(payload);
        reader.ReadInt();
        reader.ReadString();
        reader.ReadInt();
        reader.ReadString();
        var total = reader.ReadInt();
        var count = reader.ReadInt();
        var roles = new List<int>();
        var names = new List<string>();
        var dates = new List<string>();
        var invitationId = 0;

        for (var index = 0; index < count; index++) {
            roles.Add(reader.ReadInt());
            reader.ReadInt();
            names.Add(reader.ReadString());
            reader.ReadString();
            dates.Add(reader.ReadString());

            if (roles[^1] == GroupMembersPresentation.Invited) {
                invitationId = reader.ReadInt();
            }
        }

        reader.ReadBool();
        reader.ReadInt();
        var page = reader.ReadInt();
        var requestType = reader.ReadInt();
        var search = reader.ReadString();

        return new MembersPayload(total, page, requestType, search, roles, names, dates, invitationId);
    }

    private static IRoomDataLoader Rooms() => Proxy<IRoomDataLoader>((_, _) => throw new NotSupportedException());
    private static ISettingsManager Settings() => Proxy<ISettingsManager>((_, _) => throw new NotSupportedException());

    private static T Proxy<T>(Func<string, object?[], object?> call) where T : class
    {
        var proxy = DispatchProxy.Create<T, TestProxy>();
        ((TestProxy)(object)proxy).Call = call;

        return proxy;
    }

    public class TestProxy : DispatchProxy
    {
        public Func<string, object?[], object?> Call { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            Call(targetMethod!.Name, args!);
    }

    private sealed record MembersPayload(
        int Total,
        int Page,
        int RequestType,
        string Search,
        List<int> Roles,
        List<string> Names,
        List<string> Dates,
        int InvitationId);

    private sealed class RecordingMemberStore : IGroupMemberStore
    {
        public List<(int GroupId, int OwnerId, int Type, string Filter, long Offset, int Limit)> Calls { get; } = [];
        public ImmutableArray<GroupMemberRow> Rows { get; init; } = [];

        public (int Total, ImmutableArray<GroupMemberRow> Rows) Page(int groupId, int ownerId, int searchType, string filter, long offset, int limit)
        {
            Calls.Add((groupId, ownerId, searchType, filter, offset, limit));

            return (Rows.Length, Rows);
        }
    }

    private static IGroupInfoSnapshotService NoGroupInfo() =>
        Proxy<IGroupInfoSnapshotService>((method, _) => throw new NotSupportedException(method));

    private sealed class RecordingPresentationService : IGroupPresentationService
    {
        public GroupMembersRequest? Request { get; private set; }
        public bool BadgeEditorShown { get; private set; }
        public void ShowMembers(GameClient session, GroupMembersRequest request) => Request = request;
        public void ShowBadgeEditor(GameClient session) => BadgeEditorShown = true;
        public void ShowCreationWindow(GameClient session) => throw new NotSupportedException();
        public void ShowInfo(GameClient session, int groupId, bool newWindow) => throw new NotSupportedException();
        public void ShowFurnitureSettings(GameClient session, uint itemId, int groupId) => throw new NotSupportedException();
        public void ShowCatalogFurnitureConfiguration(GameClient session) => throw new NotSupportedException();
        public void ShowGroupList(GameClient session, GroupListRequest request) => throw new NotSupportedException();
    }

    private sealed class PacketReader(byte[] payload)
    {
        private int _offset;

        public int ReadInt()
        {
            var value = BinaryPrimitives.ReadInt32BigEndian(payload.AsSpan(_offset, 4));
            _offset += 4;

            return value;
        }

        public bool ReadBool() => payload[_offset++] != 0;

        public string ReadString()
        {
            var length = BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(_offset, 2));
            _offset += 2;
            var value = Encoding.UTF8.GetString(payload, _offset, length);
            _offset += length;

            return value;
        }
    }
}
