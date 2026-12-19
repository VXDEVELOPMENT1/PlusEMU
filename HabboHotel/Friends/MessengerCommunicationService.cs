using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms.Chat.Filter;
using Plus.HabboHotel.Users.Messenger;
using Plus.Utilities;

namespace Plus.HabboHotel.Friends;

/// <summary>Delivers messenger output without packet or composer types; the communication layer renders it.</summary>
public interface IMessengerCommunicationOutput
{
    void InstantMessageError(GameClient session, MessengerMessageErrors error, int userId);
    void Notice(GameClient session, string text);
}

public interface IMessengerCommunicationService
{
    Task SendMessage(GameClient session, int friendId, string text);
    Task RequestFriend(GameClient session, string username);
}

public sealed class MessengerCommunicationService(
    IWordFilterManager wordFilter,
    IMessengerDataLoader messengerData,
    IQuestManager quests,
    IRewardTrackManager rewards,
    IMessengerCommunicationOutput output,
    IMessengerFriendMutationService friends,
    IGameClientManager clients) : IMessengerCommunicationService
{
    // `messenger_offline_messages.message` holds 255 characters.
    private const int MaxMessageLength = 255;

    public async Task SendMessage(GameClient session, int friendId, string text)
    {
        var habbo = session.GetHabbo();

        if (habbo.Messenger is not { } messenger || messenger.GetFriend(friendId) is not { } friend) {
            output.InstantMessageError(session, MessengerMessageErrors.NotFriends, friendId);

            return;
        }

        var message = Cut(wordFilter.CheckMessage(Cut(StringCharFilter.Escape(text))));

        if (string.IsNullOrWhiteSpace(message)) {
            return;
        }

        if (habbo.TimeMuted > 0) {
            output.Notice(session, "Oops, you're currently muted - you cannot send messages.");

            return;
        }

        var error = messenger.SendMessage(message);

        if (error == MessageError.Flooding) {
            output.Notice(session, "You cannot send a message, you have flooded the console.\n\nYou can send a message in 60 seconds.");
        }

        if (error != null) {
            return;
        }

        await Deliver(session, friend, message);
        rewards.Progress(session, RewardTrackActions.SendMessengerMessage);
    }

    // The word filter can make a text longer, so the text is cut before and after it.
    private static string Cut(string text) => text.Length > MaxMessageLength ? text[..MaxMessageLength] : text;

    private async Task Deliver(GameClient session, MessengerBuddy friend, string message)
    {
        var senderId = session.GetHabbo().Id;
        await messengerData.LogPrivateMessage(senderId, friend.Id, message);

        if (clients.GetClientByUserId(friend.Id)?.GetHabbo() is not { } target) {
            await messengerData.LogPrivateOfflineMessage(senderId, friend.Id, message);

            return;
        }

        if (target.TimeMuted > 0) {
            output.InstantMessageError(session, MessengerMessageErrors.FriendMuted, friend.Id);

            return;
        }

        if (!target.AllowConsoleMessages || target.IgnoresComponent?.IsIgnored(senderId) == true) {
            output.InstantMessageError(session, MessengerMessageErrors.FriendBusy, friend.Id);

            return;
        }

        if (target.Messenger?.GetFriend(senderId) is { } sender) {
            target.Messenger.ReceiveMessage(sender, message);
        }
    }

    public async Task RequestFriend(GameClient session, string username)
    {
        var (userId, blocked) = await messengerData.CanReceiveFriendRequests(username);

        if (userId == 0 || blocked) {
            return;
        }

        // Accepting is decided under the account holds, so only a newly stored outgoing request earns the reward.
        var outcome = await friends.SendRequestAsync(session.GetHabbo(), userId);

        if (outcome.Error != null) {
            return;
        }

        if (!outcome.Accepted) {
            rewards.Progress(session, RewardTrackActions.RequestFriend);
        }

        quests.ProgressUserQuest(session, QuestType.SocialFriend);
    }
}
