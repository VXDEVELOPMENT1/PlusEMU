using Plus.Communication.Packets.Outgoing.FriendList;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Authentication;
using Plus.HabboHotel.Users.Messenger;
using Plus.HabboHotel.GameClients;

namespace Plus.HabboHotel.Friends;

internal class MessengerEventSynchronizer : IAuthenticationTask
{
    private readonly IGameClientManager _gameClientManager;

    public MessengerEventSynchronizer(IGameClientManager gameClientManager)
    {
        _gameClientManager = gameClientManager;
    }

    public Task UserLoggedIn(Habbo habbo)
    {
        // Without a loaded messenger there are no friends to wire up or tell about the login.
        if (habbo.Messenger is not { } messenger) {
            return Task.CompletedTask;
        }

        messenger.FriendRequestUpdated += (_, args) => OnFriendRequestUpdated(habbo, args);
        messenger.FriendStatusUpdated += (_, args) => OnFriendStatusUpdated(habbo, args);
        messenger.FriendUpdated += (_, args) => OnFriendUpdated(habbo, args);
        messenger.FriendsUpdated += (_, args) => OnFriendsUpdated(habbo, args);
        messenger.RoomInviteReceived += (_, args) => OnRoomInviteReceived(habbo, args);
        messenger.StatusUpdated += (_, _) => OnStatusUpdated(habbo);
        NotifyOnlineStatus(habbo);

        return Task.CompletedTask;
    }

    private void OnStatusUpdated(Habbo habbo)
    {
        if (habbo.Messenger is not { } messenger) {
            return;
        }

        foreach (var friend in messenger.Friends.Values) {
            if (friend.Habbo?.Messenger is not { } friendMessenger || friendMessenger.GetFriend(habbo.Id) is not { } me) {
                continue;
            }

            friendMessenger.UpdateFriend(me);
        }
    }

    public void UserLoggedOut(Habbo habbo) => NotifyOfflineStatus(habbo);


    private void OnRoomInviteReceived(Habbo habbo, MessengerMessageEventArgs args) => habbo.Client?.Send(new RoomInviteComposer(args.Friend.Id, args.Message));

    private void OnFriendsUpdated(Habbo habbo, MessengerBuddiesModifiedEventArgs args)
    {
        habbo.Client?.Send(new FriendListUpdateComposer(args.Changes.Select(change => MessengerBuddyModification.Capture(change.Key, change.Value)).ToList()));
    }

    private void OnFriendUpdated(Habbo habbo, MessengerBuddyModifiedEventArgs args)
    {
        habbo.Client?.Send(new FriendListUpdateComposer([MessengerBuddyModification.Capture(args.Buddy, args.BuddyModificationType)]));
    }

    private void OnFriendStatusUpdated(Habbo habbo, FriendStatusUpdatedEventArgs args) => habbo.Client?.Send(new FriendNotificationComposer(args.Friend.Id, args.EventType, args.Value));

    // Friend requests and removals are persisted by IMessengerFriendMutationService before memory changes; these handlers only present.
    private void OnFriendRequestUpdated(Habbo habbo, FriendRequestModifiedEventArgs args)
    {
        if (args.FriendRequestModificationType == FriendRequestModificationType.Received) {
            habbo.Client?.Send(new NewBuddyRequestComposer(args.Request.FromId, args.Request.Username, args.Request.Figure));
        }
        else if (args.FriendRequestModificationType == FriendRequestModificationType.Sent) {
            var target = _gameClientManager.GetClientByUserId(args.Request.ToId);

            if (target != null) {
                args.Request.FromId = habbo.Id;
                args.Request.Username = habbo.Username;
                args.Request.Figure = habbo.Look;
                target.GetHabbo().Messenger?.AddFriendRequest(args.Request);
            }
        }
    }

    private void NotifyOnlineStatus(Habbo habbo)
    {
        if (habbo.Messenger is not { } messenger) {
            return;
        }

        foreach (var friend in messenger.Friends) {
            var friendHabbo = _gameClientManager.GetClientByUserId(friend.Key);

            if (friendHabbo == null) {
                continue;
            }

            friend.Value.Habbo = friendHabbo.GetHabbo();

            if (friendHabbo.GetHabbo().Messenger is not { } friendMessenger || friendMessenger.GetFriend(habbo.Id) is not { } me) {
                continue;
            }

            me.Habbo = habbo;
            friendMessenger.UpdateFriend(me);
        }
    }

    private void NotifyOfflineStatus(Habbo habbo)
    {
        if (habbo.Messenger is not { } messenger) {
            return;
        }

        foreach (var friend in messenger.Friends) {
            var friendHabbo = _gameClientManager.GetClientByUserId(friend.Key);

            if (friendHabbo == null) {
                continue;
            }

            friend.Value.Habbo = null;

            if (friendHabbo.GetHabbo().Messenger is not { } friendMessenger || friendMessenger.GetFriend(habbo.Id) is not { } me) {
                continue;
            }

            me.Habbo = null;
            friendMessenger.UpdateFriend(me);
        }
    }
}
