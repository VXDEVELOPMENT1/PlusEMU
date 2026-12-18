using Plus.Communication.Packets.Outgoing.Groups;
using Plus.Communication.Packets.Outgoing.Rooms.Permissions;
using Plus.HabboHotel.Cache;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Groups;

public sealed record GroupMemberUpdateSnapshot(int GroupId, int Role, int UserId, string Username, string Look, string MemberSince = "");

[Singleton]
public interface IGroupMemberIdentityLookup
{
    GroupMemberIdentity? Find(int userId);
}

public sealed record GroupMemberIdentity(int Id, string Username, string Look);

public sealed class GroupMemberIdentityLookup(IGameClientManager clients, ICacheManager cache) : IGroupMemberIdentityLookup
{
    public GroupMemberIdentity? Find(int userId)
    {
        var online = clients.GetClientByUserId(userId)?.GetHabbo();

        if (online != null) {
            return new(online.Id, online.Username, online.Look);
        }

        var cached = cache.GenerateUser(userId);

        return cached == null ? null : new(cached.Id, cached.Username, cached.Look);
    }
}

[Singleton]
public interface IGroupMembershipMutationService
{
    Task Accept(GameClient session, int groupId, int userId);
    Task Decline(GameClient session, int groupId, int userId);
    Task GiveAdmin(GameClient session, int groupId, int userId);
    Task TakeAdmin(GameClient session, int groupId, int userId);
}

public sealed class GroupMembershipMutationService(
    IGroupManager groups,
    IRoomManager rooms,
    IGroupMemberIdentityLookup identities,
    IGroupMembershipMutationStore store,
    IGroupMembershipEvents? membership = null,
    IGroupInvitationService? invitations = null) : IGroupMembershipMutationService
{
    public Task Accept(GameClient session, int groupId, int userId)
    {
        if (!groups.TryGetGroup(groupId, out var group)) {
            return Task.CompletedTask;
        }

        lock (group) {
            if (!groups.TryGetGroup(group.Id, out var current) || !ReferenceEquals(current, group)) {
                return Task.CompletedTask;
            }

            var actor = session.GetHabbo();

            if (actor.Id != group.CreatorId && !group.IsAdmin(actor.Id) && !actor.Access.Can(PermissionKeys.GroupAcceptAny)) {
                return Task.CompletedTask;
            }

            if (!group.HasRequest(userId)) {
                SendNoRequest(session, group, userId);

                return Task.CompletedTask;
            }

            var identity = identities.Find(userId);

            if (!store.Accept(group.Id, userId)) {
                return Task.CompletedTask;
            }

            group.HandleRequest(userId, true);
            PublishController(group, userId);
            SendMemberUpdate(session, group, userId, 2, identity);
            membership?.Changed(group.Id, userId, true);
            invitations?.Cancel(group.Id, userId);

            return Task.CompletedTask;
        }
    }

    public Task GiveAdmin(GameClient session, int groupId, int userId) =>
        SetAdmin(session, groupId, userId, true);

    public Task Decline(GameClient session, int groupId, int userId)
    {
        if (!groups.TryGetGroup(groupId, out var group)) {
            return Task.CompletedTask;
        }

        lock (group) {
            if (!groups.TryGetGroup(group.Id, out var current) || !ReferenceEquals(current, group)) {
                return Task.CompletedTask;
            }

            var actor = session.GetHabbo();

            if (actor.Id != group.CreatorId && !group.IsAdmin(actor.Id)) {
                return Task.CompletedTask;
            }

            if (!group.HasRequest(userId)) {
                SendNoRequest(session, group, userId);

                return Task.CompletedTask;
            }

            if (!store.Decline(group.Id, userId)) {
                return Task.CompletedTask;
            }

            group.HandleRequest(userId, false);
            session.Send(new UnknownGroupComposer(group.Id, userId));

            return Task.CompletedTask;
        }
    }

    public Task TakeAdmin(GameClient session, int groupId, int userId) =>
        SetAdmin(session, groupId, userId, false);

    private Task SetAdmin(GameClient session, int groupId, int userId, bool isAdmin)
    {
        if (!groups.TryGetGroup(groupId, out var group)) {
            return Task.CompletedTask;
        }

        lock (group) {
            if (!groups.TryGetGroup(group.Id, out var current) || !ReferenceEquals(current, group)) {
                return Task.CompletedTask;
            }

            var actor = session.GetHabbo();

            if (actor.Id != group.CreatorId || userId == group.CreatorId) {
                return Task.CompletedTask;
            }

            if (!group.IsMember(userId)) {
                session.Send(new GuildMemberMgmtFailedComposer(group.Id, GuildMemberMgmtFailedComposer.NotMember));

                return Task.CompletedTask;
            }

            var identity = identities.Find(userId);

            if (!store.SetAdmin(group.Id, userId, isAdmin)) {
                return Task.CompletedTask;
            }

            if (isAdmin) {
                group.MakeAdmin(userId);
            }
            else {
                group.TakeAdmin(userId);
            }

            PublishController(group, userId);
            SendMemberUpdate(session, group, userId, isAdmin ? 1 : 2, identity);

            return Task.CompletedTask;
        }
    }

    private static void SendNoRequest(GameClient session, Group group, int userId) =>
        session.Send(new GuildMemberMgmtFailedComposer(group.Id, group.IsMember(userId)
            ? GuildMemberMgmtFailedComposer.AlreadyAccepted
            : GuildMemberMgmtFailedComposer.AlreadyRejected));

    private void PublishController(Group group, int userId)
    {
        if (!rooms.TryGetRoom(group.RoomId, out var room)) {
            return;
        }

        var user = room.GetRoomUserManager().GetRoomUserByHabbo(userId);

        if (user == null) {
            return;
        }

        if (user.GetClient() is { } client) {
            room.GetRoomUserManager().RefreshControllerRights(client);
        }
    }

    private void SendMemberUpdate(
        GameClient session,
        Group group,
        int userId,
        int role,
        GroupMemberIdentity? identity)
    {
        if (identity == null) {
            session.Send(new UnknownGroupComposer(group.Id, userId));

            return;
        }

        session.Send(new GroupMemberUpdatedComposer(new(
            group.Id, role, identity.Id, identity.Username, identity.Look, GroupMemberPresentation.Since(store.JoinedAt(group.Id, userId)))));
    }
}
