using Plus.Communication.Packets.Outgoing.Moderation;
using Plus.Communication.Packets.Outgoing.Rooms.Chat;
using Plus.Core.Settings;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Modern.Actions;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Moderation;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Quests;
using Plus.HabboHotel.Rooms.Chat.Commands;
using Plus.HabboHotel.Rooms.Chat.Filter;
using Plus.HabboHotel.Rooms.Chat.Logs;
using Plus.HabboHotel.Rooms.Chat.Styles;
using Plus.HabboHotel.Users;
using Plus.Plugins;
using Plus.Utilities;

namespace Plus.HabboHotel.Rooms.Chat;

public interface IRoomChatService
{
    Task Chat(GameClient session, string message, int colour, int trackingId = RoomChatPacket.NoTrackingId);
    Task Shout(GameClient session, string message, int colour);
    Task Whisper(GameClient session, string parameters, int colour);
}

public sealed class RoomChatService(
    IChatStyleManager chatStyleManager,
    IChatlogManager chatlogManager,
    IWordFilterManager wordFilterManager,
    ICommandManager commandManager,
    IModerationManager moderationManager,
    ISettingsManager settingsManager,
    IQuestManager questManager,
    IRewardTrackManager rewardTrackManager,
    IGameClientManager clientManager,
    TimeProvider clock,
    IGamePlugins? plugins = null) : IRoomChatService
{
    /// <summary>Characters of a room chat message the hotel keeps.</summary>
    public const int MaxMessageLength = 200;

    // `users.username` holds 125 characters, so a longer whisper target matches nobody.
    private const int MaxUsernameLength = 125;

    public Task Chat(GameClient session, string message, int colour, int trackingId = RoomChatPacket.NoTrackingId) =>
        PublicChat(session, message, colour, false, trackingId);

    public Task Shout(GameClient session, string message, int colour) => PublicChat(session, message, colour, true, RoomChatPacket.NoTrackingId);

    private async Task PublicChat(GameClient session, string message, int colour, bool shout, int trackingId)
    {
        var habbo = session.GetHabbo();

        if (!habbo.InRoom) {
            return;
        }

        var room = habbo.CurrentRoom;

        if (room == null) {
            return;
        }

        var user = room.GetRoomUserManager().GetRoomUserByHabbo(habbo.Id);

        if (user == null) {
            return;
        }

        var now = clock.GetUtcNow();
        message = Clean(message);

        if (habbo.CustomBubbleId != 0) {
            colour = habbo.CustomBubbleId;
        }

        if (!chatStyleManager.TryGetStyle(colour, out var style) || !style.CanUse(habbo)) {
            colour = 0;
        }

        if (WiredGameState.TeamChatStyle(room, user) is { } teamStyle) {
            colour = teamStyle;
        }

        if (shout) {
            user.LastBubble = colour;
        }
        else {
            user.UnIdle(atRoomTick: true);
        }

        if (habbo.FloodUntil is { } floodUntil && now < floodUntil) {
            return;
        }

        if (habbo.TimeMuted > 0) {
            session.Send(new MutedComposer(habbo.TimeMuted));

            return;
        }

        if (!habbo.Access.Can(PermissionKeys.RoomIgnoreMute) && room.CheckMute(session, now)) {
            session.SendWhisper("Oops, you're currently muted.");

            return;
        }

        if (!shout) {
            user.LastBubble = colour;
        }

        if (!habbo.Access.Can(PermissionKeys.ModerationTool) && user.IncrementAndCheckFlood(now, out var muteTime)) {
            if (muteTime > 0) {
                session.Send(new FloodControlComposer(muteTime));
            }

            return;
        }

        chatlogManager.StoreChatlog(new(habbo.Id, room.Id, message, now, habbo, room));

        if (message.StartsWith(":", StringComparison.CurrentCulture) && await commandManager.Parse(session, message)) {
            return;
        }

        if (wordFilterManager.CheckBannedWords(message)) {
            habbo.BannedPhraseCount++;

            if (habbo.BannedPhraseCount >= Convert.ToInt32(settingsManager.TryGetValue("room.chat.filter.banned_phrases.chances"))) {
                await moderationManager.BanUser("System", ModerationBanType.Username, habbo.Username,
                    $"Spamming banned phrases ({message})", now.AddSeconds(78892200));
                session.Disconnect();

                return;
            }

            session.Send(shout
                ? new ShoutComposer(user.VirtualId, message, 0, colour, user.VirtualId)
                : new ChatComposer(user.VirtualId, message, 0, colour, user.VirtualId));

            return;
        }

        // Plugins see what the player typed. The word filter still checks what they make of it.
        if (!AskPlugins(habbo, room, shout ? PluginChatKind.Shout : PluginChatKind.Talk, ref message)) {
            return;
        }

        if (!habbo.Access.Can(PermissionKeys.ChatFilterBypass)) {
            // The filter trims the end of the line, but the Says trigger still reads the trailing spaces.
            var end = message.TrimEnd(' ').Length;
            message = wordFilterManager.CheckMessage(message[..end]) + message[end..];
        }

        questManager.ProgressUserQuest(session, QuestType.SocialChat);

        if (shout) {
            user.UnIdle();
        }

        user.OnChat(user.LastBubble, message, shout, trackingId);

        if (room.GetRoomUserManager().GetRoomUsers().Count > 1) {
            rewardTrackManager.Progress(session, RewardTrackActions.ChatWithSomeone);
        }
    }

    public async Task Whisper(GameClient session, string parameters, int colour)
    {
        var habbo = session.GetHabbo();

        if (!habbo.InRoom) {
            return;
        }

        var room = habbo.CurrentRoom;

        if (room == null) {
            return;
        }

        var now = clock.GetUtcNow();

        if (!habbo.Access.Can(PermissionKeys.ModerationTool) && room.CheckMute(session, now)) {
            session.SendWhisper("Oops, you're currently muted.");

            return;
        }

        if (habbo.FloodUntil is { } floodUntil && now < floodUntil) {
            return;
        }

        var separator = parameters.IndexOf(' ');

        if (separator <= 0) {
            return;
        }

        var toUser = StringCharFilter.Escape(parameters[..separator]);

        if (toUser.Length is 0 or > MaxUsernameLength) {
            return;
        }

        var message = Clean(parameters[(separator + 1)..]);
        var user = room.GetRoomUserManager().GetRoomUserByHabbo(habbo.Id);

        if (user == null) {
            return;
        }

        if (room.GetWired().ChatBlockedByCamera(user)) {
            return;
        }

        if (habbo.TimeMuted > 0) {
            session.Send(new MutedComposer(habbo.TimeMuted));

            return;
        }

        var typed = message;

        if (!habbo.Access.Can(PermissionKeys.ChatFilterBypass)) {
            message = wordFilterManager.CheckMessage(message);
        }

        if (habbo.CustomBubbleId != 0) {
            colour = habbo.CustomBubbleId;
        }

        if (!chatStyleManager.TryGetStyle(colour, out var style) || !style.CanUse(habbo)) {
            colour = 0;
        }

        if (WiredGameState.TeamChatStyle(room, user) is { } teamStyle) {
            colour = teamStyle;
        }

        user.LastBubble = colour;

        if (!habbo.Access.Can(PermissionKeys.ModerationTool) && user.IncrementAndCheckFlood(now, out var muteTime)) {
            if (muteTime > 0) {
                session.Send(new FloodControlComposer(muteTime));
            }

            return;
        }

        chatlogManager.StoreChatlog(new(habbo.Id, room.Id, $"<Whisper to {toUser}>: {message}", now, habbo, room));

        if (wordFilterManager.CheckBannedWords(message)) {
            habbo.BannedPhraseCount++;

            if (habbo.BannedPhraseCount >= Convert.ToInt32(settingsManager.TryGetValue("room.chat.filter.banned_phrases.chances"))) {
                await moderationManager.BanUser("System", ModerationBanType.Username, habbo.Username,
                    $"Spamming banned phrases ({message})", now.AddSeconds(78892200));
                session.Disconnect();

                return;
            }

            session.Send(new WhisperComposer(user.VirtualId, message, 0, user.LastBubble, user.VirtualId));

            return;
        }

        // The chat log and the banned phrase count above are about the player's own text. Plugins come after them.
        var asked = typed;

        if (!AskPlugins(habbo, room, PluginChatKind.Whisper, ref asked)) {
            return;
        }

        if (asked != typed) {
            message = habbo.Access.Can(PermissionKeys.ChatFilterBypass) ? asked : wordFilterManager.CheckMessage(asked);
        }

        // Wired never reads the words of a whisper, for privacy. It only learns that the user whispered.
        if (room.GetWired().TriggerEvent(WiredBoxType.TriggerUserSays, habbo, "", user.LastBubble, WiredChatType.Whisper)) {
            room.GetWired().AfterFlash(() => session.Send(new WiredChatComposer(user.VirtualId, user.VirtualId, message, user.LastBubble, -1, true)));
            room.GetWired().FinishSpeech();

            return;
        }

        var recipient = room.GetRoomUserManager().GetRoomUserByHabbo(toUser);

        if (recipient == null) {
            if (room.GetRoomUserManager().GetBotByName(toUser) == null) {
                session.Send(new WhisperComposer(user.VirtualId, message, 0, user.LastBubble, user.VirtualId));
            }

            return;
        }

        if (recipient.IsBot) {
            return;
        }

        var recipientClient = clientManager.GetClientByUserId(recipient.HabboId);
        var recipientHabbo = recipientClient?.GetHabbo();

        if (recipientClient == null || recipientHabbo == null || recipientHabbo.CurrentRoom != room) {
            return;
        }

        if (!recipientHabbo.ReceiveWhispers && !habbo.Access.Can(PermissionKeys.RoomWhisperOverride)) {
            session.SendWhisper("Oops, this user has their whispers disabled!");

            return;
        }

        questManager.ProgressUserQuest(session, QuestType.SocialChat);
        user.UnIdle();
        session.Send(new WhisperComposer(user.VirtualId, message, 0, user.LastBubble, user.VirtualId));

        if (recipient.UserId != user.UserId
            && recipientHabbo.IgnoresComponent?.IsIgnored(habbo.Id) != true) {
            recipientClient.Send(new WhisperComposer(user.VirtualId, message, 0, user.LastBubble, recipient.VirtualId));
        }

        plugins?.PlayerChatted(habbo, room, message, PluginChatKind.Whisper);

        foreach (var notifiable in room.GetRoomUserManager().GetRoomUsersWithPermission(PermissionKeys.StaffReceiveAlerts)) {
            if (notifiable == null || notifiable.HabboId == recipient.HabboId || notifiable.HabboId == user.HabboId) {
                continue;
            }

            var notifiableClient = clientManager.GetClientByUserId(notifiable.HabboId);
            var notifiableHabbo = notifiableClient?.GetHabbo();

            if (notifiableClient != null && notifiableHabbo != null && notifiableHabbo.CurrentRoom == room
                && !notifiableHabbo.IgnorePublicWhispers) {
                notifiableClient.Send(new WhisperComposer(user.VirtualId, $"[Whisper to {toUser}] {message}", 0,
                    user.LastBubble, notifiable.VirtualId));
            }
        }

        if (room.GetRoomUserManager().GetRoomUsers().Count > 1) {
            rewardTrackManager.Progress(session, RewardTrackActions.ChatWithSomeone);
        }
    }

    /// <summary>
    /// Returns false when a plugin stopped the line. A text that a plugin changed is cleaned like the text of a player.
    /// A banned phrase in it stops the line and is not counted against the player.
    /// </summary>
    private bool AskPlugins(Habbo habbo, Room room, PluginChatKind kind, ref string message)
    {
        if (plugins == null) {
            return true;
        }

        var typed = message;

        if (!plugins.PlayerChatting(habbo, room, kind, ref message)) {
            return false;
        }

        if (message == typed) {
            return true;
        }

        message = Clean(message);

        return message.Length > 0 && !wordFilterManager.CheckBannedWords(message);
    }

    // Longer talk is echoed with its first 200 characters.
    internal static string Clean(string message)
    {
        message = StringCharFilter.Escape(message);

        return message.Length > MaxMessageLength ? message[..MaxMessageLength] : message;
    }
}
