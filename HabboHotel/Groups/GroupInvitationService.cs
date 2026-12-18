using System.Runtime.CompilerServices;
using Plus.Communication.Packets.Outgoing.Groups;
using Plus.HabboHotel.GameClients;
using Plus.Utilities.DependencyInjection;

namespace Plus.HabboHotel.Groups;

public enum GroupInvitationAction
{
    Accept = 0,
    Reject = 1,
    Cancel = 2,
    RejectAll = 3
}

/// <summary>Result codes of the invitation packets, the numbers of Habbo's <c>groups.result.N</c> and <c>groups.invite_friends.result.N</c> texts.</summary>
public enum GroupInvitationResult
{
    Ok = 0,
    Unavailable = 1,
    GroupUnavailable = 2,
    NoPermission = 3,
    MembershipLimit = 5,
    Invalid = 7,
    AlreadyMember = 9,
    RoomUnavailable = 10,
    SettingsRefused = 11,
    AlreadyInvited = 12,
    FriendsOnly = 13,
    TooMany = 14,
    Blocked = 15,
    PrivateGroup = 16
}

[Singleton]
public interface IGroupInvitationService
{
    /// <summary>Invites a user who is not a member and shows it when the user is online. Inviter 0 is Wired.</summary>
    GroupInvitationResult Invite(Group group, int userId, int inviterId, string inviterName, uint roomId);

    void InviteFriend(GameClient session, int groupId, int userId);
    void InviteRoomUser(GameClient session, int userId);
    Task Respond(GameClient session, int invitationId, int answer);
    void RejectAll(GameClient session);
    void Cancel(GameClient session, int groupId, int invitationId);

    /// <summary>Deletes the pending invitation of the user, if there is one.</summary>
    bool Cancel(int groupId, int userId);

    void SendCount(GameClient session);
    void ShowSettings(GameClient session);
    void SaveSettings(GameClient session, int mode);
}

public sealed class GroupInvitationService(IGroupInvitationStore store, IGroupParticipationService participation, IGroupManager groups,
    IGameClientManager clients, TimeProvider time) : IGroupInvitationService
{
    private const int FriendsWithRelationship = 1;
    private const int Nobody = 2;
    private readonly ConditionalWeakTable<GameClient, Queue<DateTimeOffset>> _recent = new();

    public GroupInvitationResult Invite(Group group, int userId, int inviterId, string inviterName, uint roomId)
    {
        int? invitationId;

        lock (group) {
            if (group.IsMember(userId)) {
                return GroupInvitationResult.AlreadyMember;
            }

            invitationId = store.Save(group.Id, userId, inviterId, roomId, time.GetUtcNow());
        }

        if (invitationId is not { } id) {
            return GroupInvitationResult.AlreadyInvited;
        }

        clients.GetClientByUserId(userId)?.Send(GroupInvitationChangedComposer.Added(id, store.Count(userId), roomId, GroupSummary.Capture(group, userId),
            inviterId, inviterName));

        return GroupInvitationResult.Ok;
    }

    public void InviteFriend(GameClient session, int groupId, int userId)
    {
        var result = Check(session, groupId, userId, out var group);

        if (result == GroupInvitationResult.Ok) {
            var invitee = store.Invitee(userId, session.GetHabbo().Id);
            result = !invitee.Exists ? GroupInvitationResult.Unavailable
                : !invitee.Friend ? GroupInvitationResult.FriendsOnly
                : invitee.Blocked ? GroupInvitationResult.Blocked
                : invitee.Mode == Nobody || invitee.Mode == FriendsWithRelationship && !invitee.HasRelationship ? GroupInvitationResult.SettingsRefused
                : invitee.Memberships >= GroupParticipationService.MaxGroupsPerUser ? GroupInvitationResult.MembershipLimit
                : Send(session, group!, userId, 0);
        }

        session.Send(new GroupInvitationSentComposer(groupId, userId, result));
    }

    // The room's own group, and the room exception: the invitee's setting does not apply.
    public void InviteRoomUser(GameClient session, int userId)
    {
        var room = session.GetHabbo().CurrentRoom;
        var groupId = room?.Group?.Id ?? 0;
        Group? group = null;
        var result = groupId == 0 ? GroupInvitationResult.RoomUnavailable : Check(session, groupId, userId, out group);

        if (result == GroupInvitationResult.Ok) {
            var invitee = store.Invitee(userId, session.GetHabbo().Id);
            result = room!.GetRoomUserManager().GetRoomUserByHabbo(userId) == null || !invitee.Exists ? GroupInvitationResult.Unavailable
                : invitee.Blocked ? GroupInvitationResult.Blocked
                : invitee.Memberships >= GroupParticipationService.MaxGroupsPerUser ? GroupInvitationResult.MembershipLimit
                : Send(session, group!, userId, room.Id);
        }

        session.Send(new GroupInvitationSentComposer(groupId, userId, result));
    }

    public async Task Respond(GameClient session, int invitationId, int answer)
    {
        if (answer is not (0 or 1)) {
            return;
        }

        var userId = session.GetHabbo().Id;
        var invitation = store.Find(invitationId);

        var action = answer == 0 ? GroupInvitationAction.Accept : GroupInvitationAction.Reject;

        if (invitation == null || invitation.UserId != userId) {
            session.Send(new GroupInvitationActionResultComposer(invitationId, 0, action, GroupInvitationResult.Unavailable, false, store.Count(userId), null));

            return;
        }

        if (!groups.TryGetGroup(invitation.GroupId, out var group)) {
            store.Delete(invitationId);
            session.Send(new GroupInvitationActionResultComposer(invitationId, invitation.GroupId, action, GroupInvitationResult.GroupUnavailable, false, store.Count(userId), null));

            return;
        }

        if (action == GroupInvitationAction.Reject) {
            store.Delete(invitationId);
            session.Send(new GroupInvitationActionResultComposer(invitationId, group.Id, action, GroupInvitationResult.Ok, false, store.Count(userId), null));

            return;
        }

        var result = await participation.AcceptInvitation(session, group.Id) switch
        {
            GroupJoinOutcome.Inserted => GroupInvitationResult.Ok,
            GroupJoinOutcome.AlreadyPresent => GroupInvitationResult.AlreadyMember,
            GroupJoinOutcome.LimitReached => GroupInvitationResult.MembershipLimit,
            _ => GroupInvitationResult.Unavailable
        };
        session.Send(new GroupInvitationActionResultComposer(invitationId, group.Id, action, result, result == GroupInvitationResult.MembershipLimit,
            store.Count(userId), result == GroupInvitationResult.Ok ? GroupSummary.Capture(group, userId) : null));
    }

    public void RejectAll(GameClient session)
    {
        store.DeleteAll(session.GetHabbo().Id);
        session.Send(new GroupInvitationActionResultComposer(0, 0, GroupInvitationAction.RejectAll, GroupInvitationResult.Ok, false, 0, null));
    }

    public void Cancel(GameClient session, int groupId, int invitationId)
    {
        var actorId = session.GetHabbo().Id;
        var invitation = store.Find(invitationId);
        var result = invitation == null || invitation.GroupId != groupId ? GroupInvitationResult.Unavailable
            : !groups.TryGetGroup(groupId, out var group) || !group.IsAdmin(actorId) && group.CreatorId != actorId ? GroupInvitationResult.NoPermission
            : store.Delete(invitationId) ? GroupInvitationResult.Ok : GroupInvitationResult.Unavailable;

        if (result == GroupInvitationResult.Ok) {
            SendRemoved(invitation!);
        }

        session.Send(new GroupInvitationActionResultComposer(invitationId, groupId, GroupInvitationAction.Cancel, result, false, null, null));
    }

    public bool Cancel(int groupId, int userId)
    {
        if (store.Find(groupId, userId) is not { } invitation || !store.Delete(invitation.Id)) {
            return false;
        }

        SendRemoved(invitation);

        return true;
    }

    public void SendCount(GameClient session) => session.Send(new GroupInvitationCountComposer(store.Count(session.GetHabbo().Id)));

    public void ShowSettings(GameClient session) => session.Send(new GroupInvitationSettingsComposer(0, store.Mode(session.GetHabbo().Id)));

    public void SaveSettings(GameClient session, int mode)
    {
        var userId = session.GetHabbo().Id;

        session.Send(mode is >= 0 and <= Nobody && store.SaveMode(userId, mode)
            ? new GroupInvitationSettingsComposer(0, mode)
            : new GroupInvitationSettingsComposer((int)GroupInvitationResult.Invalid, store.Mode(userId)));
    }

    private GroupInvitationResult Check(GameClient session, int groupId, int userId, out Group? group)
    {
        var actorId = session.GetHabbo().Id;

        if (!groups.TryGetGroup(groupId, out group)) {
            return GroupInvitationResult.GroupUnavailable;
        }

        if (group.CreatorId != actorId && !group.IsAdmin(actorId)) {
            return GroupInvitationResult.NoPermission;
        }

        if (group.Type == GroupType.Private && group.CreatorId != actorId) {
            return GroupInvitationResult.PrivateGroup;
        }

        return userId == actorId || group.IsMember(userId) ? GroupInvitationResult.AlreadyMember : GroupInvitationResult.Ok;
    }

    private GroupInvitationResult Send(GameClient session, Group group, int userId, uint roomId) =>
        AllowInvite(session) ? Invite(group, userId, session.GetHabbo().Id, session.GetHabbo().Username, roomId) : GroupInvitationResult.TooMany;

    private void SendRemoved(GroupInvitation invitation) =>
        clients.GetClientByUserId(invitation.UserId)?.Send(GroupInvitationChangedComposer.Removed(invitation.Id, invitation.GroupId, store.Count(invitation.UserId)));

    // At most 5 manual invitations per inviter in 30 seconds.
    private bool AllowInvite(GameClient session)
    {
        var sent = _recent.GetOrCreateValue(session);
        var now = time.GetUtcNow();

        lock (sent) {
            while (sent.TryPeek(out var oldest) && oldest <= now.AddSeconds(-30)) {
                sent.Dequeue();
            }

            if (sent.Count >= 5) {
                return false;
            }

            sent.Enqueue(now);

            return true;
        }
    }
}
