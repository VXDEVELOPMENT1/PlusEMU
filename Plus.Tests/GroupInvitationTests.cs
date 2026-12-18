using System.Buffers.Binary;
using System.Text;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Groups;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Authentication;
using Xunit;

namespace Plus.Tests;

/// <summary>Group invitations: invite, accept, reject, cancel and the invitation settings, through the raw packets.</summary>
public class GroupInvitationTests
{
    private const int GroupId = 9;
    private const int OwnerId = 7;

    [Fact]
    public void FriendInviteStoresTheInvitationAndShowsItToTheOnlineFriend()
    {
        var hotel = new Hotel(GroupType.Locked);
        var (owner, ownerSent) = hotel.Online(OwnerId);
        var (_, friendSent) = hotel.Online(8);

        hotel.InviteFriend(owner, 8);

        var stored = Assert.Single(hotel.Store.Rows.Values);
        Assert.Equal((GroupId, 8, OwnerId, 0u), (stored.GroupId, stored.UserId, stored.InviterId, stored.RoomId));
        var (header, payload) = Assert.Single(friendSent);
        Assert.Equal(ServerPacketHeader.GroupInvitationChangedComposer, header);
        var added = new PayloadReader(payload);
        Assert.Equal((0, stored.Id, GroupId, 1, 0), (added.Int(), added.Int(), added.Int(), added.Int(), added.Int()));
        Assert.Equal((GroupId, "Crew", "desc", "b01014s02024"), (added.Int(), added.String(), added.String(), added.String()));
        Assert.Equal((0, 0, 42), (added.Int(), added.Int(), added.Int()));
        Assert.Equal((OwnerId, "user7"), (added.Int(), added.String()));
        Assert.True(added.AtEnd);
        Assert.Equal((GroupId, 8, 0), Sent(Assert.Single(ownerSent)));
    }

    [Fact]
    public void FriendInviteChecksTheInviterAndTheFriend()
    {
        var hotel = new Hotel(GroupType.Private);
        var (owner, ownerSent) = hotel.Online(OwnerId);
        var (stranger, strangerSent) = hotel.Online(5);

        hotel.InviteFriend(stranger, 8);
        hotel.Store.Target = hotel.Store.Target with { Friend = false };
        hotel.InviteFriend(owner, 8);
        hotel.Store.Target = new(true, true, false, false, 2, 0);
        hotel.InviteFriend(owner, 8);
        hotel.Store.Target = new(true, true, false, false, 1, 0);
        hotel.InviteFriend(owner, 8);
        hotel.Store.Target = new(true, true, false, true, 0, 0);
        hotel.InviteFriend(owner, 8);
        hotel.InviteFriend(owner, OwnerId);

        Assert.Equal((GroupId, 8, 3), Sent(Assert.Single(strangerSent)));
        Assert.Equal(new[] { 13, 11, 11, 15, 9 }, ownerSent.Select(packet => Sent(packet).Result));
        Assert.Empty(hotel.Store.Rows);
    }

    [Fact]
    public void ASecondInviteToTheSameUserIsAlreadyInvited()
    {
        var hotel = new Hotel(GroupType.Open);
        var (owner, ownerSent) = hotel.Online(OwnerId);
        var (_, friendSent) = hotel.Online(8);

        hotel.InviteFriend(owner, 8);
        hotel.InviteFriend(owner, 8);

        Assert.Equal(new[] { 0, 12 }, ownerSent.Select(packet => Sent(packet).Result));
        Assert.Single(friendSent);
        Assert.Single(hotel.Store.Rows);
    }

    [Fact]
    public void TheSixthManualInviteIn30SecondsIsRefused()
    {
        var hotel = new Hotel(GroupType.Open);
        var (owner, ownerSent) = hotel.Online(OwnerId);

        for (var userId = 20; userId < 26; userId++) {
            hotel.InviteFriend(owner, userId);
        }

        Assert.Equal(new[] { 0, 0, 0, 0, 0, 14 }, ownerSent.Select(packet => Sent(packet).Result));
        Assert.Equal(5, hotel.Store.Rows.Count);
    }

    [Fact]
    public void WiredInviteHasNoInviterAndIsNotRateLimited()
    {
        var hotel = new Hotel(GroupType.Open);

        for (var userId = 20; userId < 27; userId++) {
            Assert.Equal(GroupInvitationResult.Ok, hotel.Invitations.Invite(hotel.Group, userId, 0, "", 42));
        }

        Assert.All(hotel.Store.Rows.Values, invitation => Assert.Equal(0, invitation.InviterId));
        Assert.True(hotel.Invitations.Cancel(GroupId, 20));
        Assert.False(hotel.Invitations.Cancel(GroupId, 20));
    }

    [Theory]
    [InlineData(GroupType.Open)]
    [InlineData(GroupType.Private)]
    public async Task AcceptMakesTheUserAMemberAndAnswersWithTheGroup(GroupType type)
    {
        var hotel = new Hotel(type);
        var id = hotel.Invite(8);
        var (client, sent) = hotel.Online(8);

        await hotel.Respond(client, id, 0);

        Assert.True(hotel.Group.IsMember(8));
        Assert.Empty(hotel.Store.Rows);
        var (header, payload) = sent[^1];
        Assert.Equal(ServerPacketHeader.GroupInvitationActionResultComposer, header);
        var result = new PayloadReader(payload);
        Assert.Equal((id, GroupId, 0, 0), (result.Int(), result.Int(), result.Int(), result.Int()));
        Assert.Equal((false, true, 0, true), (result.Bool(), result.Bool(), result.Int(), result.Bool()));
        Assert.Equal((GroupId, "Crew"), (result.Int(), result.String()));
        result.String();
        result.String();
        Assert.Equal((1, 1, 42), (result.Int(), result.Int(), result.Int()));
        Assert.True(result.AtEnd);
    }

    [Fact]
    public async Task AcceptAtTheMembershipLimitKeepsTheInvitation()
    {
        var hotel = new Hotel(GroupType.Open) { AcceptOutcome = GroupJoinOutcome.LimitReached };
        var id = hotel.Invite(8);
        var (client, sent) = hotel.Online(8);

        await hotel.Respond(client, id, 0);

        Assert.False(hotel.Group.IsMember(8));
        Assert.Single(hotel.Store.Rows);
        var result = new PayloadReader(Assert.Single(sent).Payload);
        Assert.Equal((id, GroupId, 0, 5, true), (result.Int(), result.Int(), result.Int(), result.Int(), result.Bool()));
    }

    [Fact]
    public async Task RejectDeletesTheInvitation()
    {
        var hotel = new Hotel(GroupType.Open);
        var id = hotel.Invite(8);
        var (client, sent) = hotel.Online(8);

        await hotel.Respond(client, id, 1);

        Assert.Empty(hotel.Store.Rows);
        Assert.False(hotel.Group.IsMember(8));
        var result = new PayloadReader(Assert.Single(sent).Payload);
        Assert.Equal((id, GroupId, 1, 0, false, true, 0, false), (result.Int(), result.Int(), result.Int(), result.Int(), result.Bool(), result.Bool(), result.Int(), result.Bool()));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    public async Task AnUnknownAnswerChangesNothing(int answer)
    {
        var hotel = new Hotel(GroupType.Open);
        var id = hotel.Invite(8);
        var (client, sent) = hotel.Online(8);

        await hotel.Respond(client, id, answer);

        Assert.Single(hotel.Store.Rows);
        Assert.Empty(sent);
    }

    [Fact]
    public async Task AnotherUsersInvitationIsUnavailable()
    {
        var hotel = new Hotel(GroupType.Open);
        var id = hotel.Invite(8);
        var (client, sent) = hotel.Online(6);

        await hotel.Respond(client, id, 0);

        Assert.False(hotel.Group.IsMember(6));
        Assert.Single(hotel.Store.Rows);
        var result = new PayloadReader(Assert.Single(sent).Payload);
        Assert.Equal((id, 0, 0, 1), (result.Int(), result.Int(), result.Int(), result.Int()));
    }

    [Fact]
    public async Task RejectAllDeletesEveryInvitationOfTheUser()
    {
        var hotel = new Hotel(GroupType.Open);
        hotel.Invite(8);
        hotel.Invite(6);
        var (client, sent) = hotel.Online(8);

        await new RejectAllGroupInvitationsEvent(hotel.Invitations).Parse(client, HabbiconTestSupport.Incoming());

        Assert.Equal(6, Assert.Single(hotel.Store.Rows.Values).UserId);
        var result = new PayloadReader(Assert.Single(sent).Payload);
        Assert.Equal((0, 0, 3, 0), (result.Int(), result.Int(), result.Int(), result.Int()));
    }

    [Fact]
    public async Task OwnerCancelRemovesTheInvitationForTheInvitee()
    {
        var hotel = new Hotel(GroupType.Open);
        var id = hotel.Invite(8);
        var (owner, ownerSent) = hotel.Online(OwnerId);
        var (stranger, strangerSent) = hotel.Online(5);
        var (_, inviteeSent) = hotel.Online(8);

        await new CancelGroupInvitationEvent(hotel.Invitations).Parse(stranger, HabbiconTestSupport.Incoming(GroupId, id));
        Assert.Single(hotel.Store.Rows);
        await new CancelGroupInvitationEvent(hotel.Invitations).Parse(owner, HabbiconTestSupport.Incoming(GroupId, id));

        Assert.Empty(hotel.Store.Rows);
        Assert.Equal((id, GroupId, 2, 3), Result(Assert.Single(strangerSent)));
        Assert.Equal((id, GroupId, 2, 0), Result(Assert.Single(ownerSent)));
        var (header, payload) = Assert.Single(inviteeSent);
        Assert.Equal(ServerPacketHeader.GroupInvitationChangedComposer, header);
        var removed = new PayloadReader(payload);
        Assert.Equal((1, id, GroupId, 0), (removed.Int(), removed.Int(), removed.Int(), removed.Int()));
        Assert.True(removed.AtEnd);
    }

    [Fact]
    public async Task SettingsSaveAValidModeAndRefuseOthers()
    {
        var hotel = new Hotel(GroupType.Open);
        var (client, sent) = hotel.Online(8);

        await new SetGroupInvitationSettingsEvent(hotel.Invitations).Parse(client, HabbiconTestSupport.Incoming(2));
        await new SetGroupInvitationSettingsEvent(hotel.Invitations).Parse(client, HabbiconTestSupport.Incoming(3));
        await new GetGroupInvitationSettingsEvent(hotel.Invitations).Parse(client, HabbiconTestSupport.Incoming());

        Assert.All(sent, packet => Assert.Equal(ServerPacketHeader.GroupInvitationSettingsComposer, packet.Header));
        Assert.Equal(new[] { (0, 2), (7, 2), (0, 2) }, sent.Select(packet =>
        {
            var reader = new PayloadReader(packet.Payload);

            return (reader.Int(), reader.Int());
        }));
    }

    private static (int GroupId, int UserId, int Result) Sent((uint Header, byte[] Payload) packet)
    {
        Assert.Equal(ServerPacketHeader.GroupInvitationSentComposer, packet.Header);
        var reader = new PayloadReader(packet.Payload);

        return (reader.Int(), reader.Int(), reader.Int());
    }

    private static (int Id, int GroupId, int Action, int Result) Result((uint Header, byte[] Payload) packet)
    {
        Assert.Equal(ServerPacketHeader.GroupInvitationActionResultComposer, packet.Header);
        var reader = new PayloadReader(packet.Payload);

        return (reader.Int(), reader.Int(), reader.Int(), reader.Int());
    }

    private sealed class Hotel
    {
        private readonly List<GameClient> _clients = [];

        public Hotel(GroupType type)
        {
            Group = new Group(GroupId, "Crew", "desc", "b01014s02024", 42, OwnerId, DateTimeOffset.FromUnixTimeSeconds(1_700_000_000), (int)type, 3, 4, 0,
                false, GroupMembershipSnapshot.Empty);
            Store = new FakeInvitationStore(this);
            var manager = CatalogSnapshotTestSupport.Proxy<IGroupManager>((method, args) => method switch
            {
                "TryGetGroup" => Lookup(args),
                "GetGroupsForUser" => new List<Group>(),
                "GetColourCode" => "",
                _ => throw new NotSupportedException(method),
            });
            var snapshots = CatalogSnapshotTestSupport.Proxy<IGroupInfoSnapshotService>((_, args) =>
            {
                var group = (Group)args[0]!;

                return new GroupInfoSnapshot(group.Id, group.Type, group.Name, group.Description, group.Badge, group.RoomId, "HQ",
                    group.MemberCount, "1-1-2023", "Owner", false, false, false, false, group.RequestCount, false, group.ForumEnabled);
            });
            var clients = CatalogSnapshotTestSupport.Proxy<IGameClientManager>((method, args) => method switch
            {
                "get_GetClients" => _clients,
                "GetClientByUserId" => _clients.FirstOrDefault(client => client.GetHabbo().Id == (int)args[0]!),
                _ => throw new NotSupportedException(method),
            });
            var participation = new GroupParticipationService(manager, snapshots, clients, new JoinStore(), new AccountSessionGate(), Store);
            Invitations = new GroupInvitationService(Store, participation, manager, clients, TimeProvider.System);
        }

        public Group Group { get; }
        public FakeInvitationStore Store { get; }
        public GroupInvitationService Invitations { get; }
        public GroupJoinOutcome AcceptOutcome { get; init; } = GroupJoinOutcome.Inserted;

        public (GameClient Client, List<(uint Header, byte[] Payload)> Sent) Online(int userId)
        {
            var (client, sent) = HabbiconTestSupport.Client(new Habbo { Id = userId, Username = "user" + userId, Look = "hr-1" });
            _clients.Add(client);

            return (client, sent);
        }

        public int Invite(int userId)
        {
            Assert.Equal(GroupInvitationResult.Ok, Invitations.Invite(Group, userId, OwnerId, "user7", 42));

            return Store.Find(GroupId, userId)!.Id;
        }

        public void InviteFriend(GameClient client, int userId) =>
            new InviteUserToGroupEvent(Invitations).Parse(client, HabbiconTestSupport.Incoming(GroupId, userId));

        public Task Respond(GameClient client, int invitationId, int answer) =>
            new RespondToGroupInvitationEvent(Invitations).Parse(client, HabbiconTestSupport.Incoming(invitationId, answer));

        private bool Lookup(object?[] args)
        {
            var found = (int)args[0]! == Group.Id;
            args[1] = found ? Group : null;

            return found;
        }
    }

    private sealed class FakeInvitationStore(Hotel hotel) : IGroupInvitationStore
    {
        private int _nextId = 100;
        private readonly Dictionary<int, int> _modes = [];

        public Dictionary<int, GroupInvitation> Rows { get; } = [];
        public GroupInvitee Target { get; set; } = new(true, true, false, false, 0, 0);

        public int? Save(int groupId, int userId, int inviterId, uint roomId, DateTimeOffset createdAt)
        {
            if (Find(groupId, userId) != null) {
                return null;
            }

            var id = _nextId++;
            Rows[id] = new(id, groupId, userId, inviterId, roomId, createdAt);

            return id;
        }

        public GroupInvitation? Find(int invitationId) => Rows.GetValueOrDefault(invitationId);

        public GroupInvitation? Find(int groupId, int userId) =>
            Rows.Values.FirstOrDefault(invitation => invitation.GroupId == groupId && invitation.UserId == userId);

        public IReadOnlyList<GroupInvitation> ForGroup(int groupId) => throw new NotSupportedException();

        public bool Delete(int invitationId) => Rows.Remove(invitationId);

        public void DeleteAll(int userId)
        {
            foreach (var invitation in Rows.Values.Where(invitation => invitation.UserId == userId).ToArray()) {
                Rows.Remove(invitation.Id);
            }
        }

        public int Count(int userId) => Rows.Values.Count(invitation => invitation.UserId == userId);

        public GroupInvitee Invitee(int userId, int inviterId) => Target;

        public int Mode(int userId) => _modes.GetValueOrDefault(userId);

        public bool SaveMode(int userId, int mode)
        {
            _modes[userId] = mode;

            return true;
        }

        public GroupJoinOutcome Accept(int userId, int groupId, int membershipLimit)
        {
            if (Find(groupId, userId) is not { } invitation) {
                return GroupJoinOutcome.Refused;
            }

            if (hotel.AcceptOutcome == GroupJoinOutcome.Inserted) {
                Rows.Remove(invitation.Id);
            }

            return hotel.AcceptOutcome;
        }
    }

    private sealed class JoinStore : IGroupParticipationStore
    {
        public GroupJoinOutcome Join(int userId, int groupId, bool request, int membershipLimit) => GroupJoinOutcome.Inserted;

        public bool SaveFavourite(int userId, int groupId) => true;
    }

    private sealed class PayloadReader(byte[] payload)
    {
        private int _at;

        public bool AtEnd => _at == payload.Length;

        public int Int()
        {
            var value = BinaryPrimitives.ReadInt32BigEndian(payload.AsSpan(_at, 4));
            _at += 4;

            return value;
        }

        public bool Bool() => payload[_at++] != 0;

        public string String()
        {
            var length = BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(_at, 2));
            var value = Encoding.UTF8.GetString(payload, _at + 2, length);
            _at += 2 + length;

            return value;
        }
    }
}
