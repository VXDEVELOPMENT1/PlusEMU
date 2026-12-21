using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Habbicons;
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
    void ConsoleMessage(GameClient session, int chatId, ConsoleMessage message, int confirmationId);
    void ConsoleHistory(GameClient session, int chatId, IReadOnlyList<ConsoleMessage> messages);
    void Habbicons(GameClient session, HabbiconSnapshot habbicons);
}

public interface IMessengerCommunicationService
{
    Task SendMessage(GameClient session, int friendId, string text, int confirmationId);
    Task SendHabbicon(GameClient session, int friendId, int habbiconId, int confirmationId);
    Task SendHistory(GameClient session, int friendId, string beforeMessageId);
    Task RequestFriend(GameClient session, string username);
}

public sealed class MessengerCommunicationService(
    IWordFilterManager wordFilter,
    IMessengerDataLoader messengerData,
    IConsoleMessageStore consoleMessages,
    IHabbiconService habbicons,
    IQuestManager quests,
    IRewardTrackManager rewards,
    IMessengerCommunicationOutput output,
    IMessengerFriendMutationService friends,
    IGameClientManager clients) : IMessengerCommunicationService
{
    // `messenger_offline_messages.message` holds 255 characters.
    private const int MaxMessageLength = 255;
    private const int HistoryPageSize = 50;

    public async Task SendMessage(GameClient session, int friendId, string text, int confirmationId)
    {
        if (FriendOf(session, friendId) is not { } friend) {
            return;
        }

        var message = Cut(wordFilter.CheckMessage(Cut(StringCharFilter.Escape(text))));

        if (string.IsNullOrWhiteSpace(message) || !MaySend(session, message)) {
            return;
        }

        if (await Deliver(session, friend, new ConsoleContent(message), confirmationId)) {
            rewards.Progress(session, RewardTrackActions.SendMessengerMessage);
        }
    }

    public async Task SendHabbicon(GameClient session, int friendId, int habbiconId, int confirmationId)
    {
        if (FriendOf(session, friendId) is not { } friend) {
            return;
        }

        var sender = session.GetHabbo();

        if (!habbicons.Load(sender.Id).Items.TryGetValue(habbiconId, out var item) || !item.Owned) {
            return;
        }

        var content = new ConsoleContent(":" + item.Name + ":", item.Id);

        if (!MaySend(session, content.Text) || !await Deliver(session, friend, content, confirmationId)) {
            return;
        }

        if (habbicons.Use(sender.Id, item.Id)) {
            output.Habbicons(session, habbicons.Load(sender.Id));
        }
    }

    public async Task SendHistory(GameClient session, int friendId, string beforeMessageId)
    {
        var habbo = session.GetHabbo();
        var beforeId = 0;
        var valid = habbo.Messenger?.GetFriend(friendId) != null &&
            (beforeMessageId.Length == 0 || int.TryParse(beforeMessageId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out beforeId) && beforeId > 0);

        output.ConsoleHistory(session, friendId, valid ? await consoleMessages.History(habbo.Id, friendId, beforeId, HistoryPageSize) : []);
    }

    private MessengerBuddy? FriendOf(GameClient session, int friendId)
    {
        if (session.GetHabbo().Messenger?.GetFriend(friendId) is { } friend) {
            return friend;
        }

        output.InstantMessageError(session, MessengerMessageErrors.NotFriends, friendId);

        return null;
    }

    private bool MaySend(GameClient session, string message)
    {
        var habbo = session.GetHabbo();

        if (habbo.TimeMuted > 0) {
            output.Notice(session, "Oops, you're currently muted - you cannot send messages.");

            return false;
        }

        var error = habbo.Messenger!.SendMessage(message);

        if (error == MessageError.Flooding) {
            output.Notice(session, "You cannot send a message, you have flooded the console.\n\nYou can send a message in 60 seconds.");
        }

        return error == null;
    }

    // The sender gets the logged message back with its confirmation id; an offline friend gets it at the next login.
    private async Task<bool> Deliver(GameClient session, MessengerBuddy friend, ConsoleContent content, int confirmationId)
    {
        var sender = session.GetHabbo();
        var target = clients.GetClientByUserId(friend.Id);

        if (target?.GetHabbo() is { } habbo) {
            if (habbo.TimeMuted > 0) {
                output.InstantMessageError(session, MessengerMessageErrors.FriendMuted, friend.Id);

                return false;
            }

            if (!habbo.AllowConsoleMessages || habbo.IgnoresComponent?.IsIgnored(sender.Id) == true) {
                output.InstantMessageError(session, MessengerMessageErrors.FriendBusy, friend.Id);

                return false;
            }
        }

        var id = await consoleMessages.Record(sender.Id, friend.Id, content, target == null);
        var message = new ConsoleMessage(id, sender.Id, sender.Username, sender.Look, content, 0);
        output.ConsoleMessage(session, friend.Id, message, confirmationId);

        if (target?.GetHabbo().Messenger?.GetFriend(sender.Id) != null) {
            output.ConsoleMessage(target, sender.Id, message, 0);
        }

        return true;
    }

    // The word filter can make a text longer, so the text is cut before and after it.
    private static string Cut(string text) => text.Length > MaxMessageLength ? text[..MaxMessageLength] : text;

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
