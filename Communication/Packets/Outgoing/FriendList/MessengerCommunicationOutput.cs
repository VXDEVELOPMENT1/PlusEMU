using Plus.Communication.Packets.Outgoing.Habbicons;
using Plus.HabboHotel.Friends;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Habbicons;
using Plus.HabboHotel.Users.Messenger;

namespace Plus.Communication.Packets.Outgoing.FriendList;

public sealed class MessengerCommunicationOutput : IMessengerCommunicationOutput
{
    public void InstantMessageError(GameClient session, MessengerMessageErrors error, int userId) =>
        session.Send(new InstantMessageErrorComposer(error, userId));

    public void Notice(GameClient session, string text) => session.SendNotification(text);

    public void ConsoleMessage(GameClient session, int chatId, ConsoleMessage message, int confirmationId) =>
        session.Send(new NewConsoleMessageComposer(chatId, message, confirmationId));

    public void ConsoleHistory(GameClient session, int chatId, IReadOnlyList<ConsoleMessage> messages) =>
        session.Send(new ConsoleMessageHistoryComposer(chatId, messages));

    public void Habbicons(GameClient session, HabbiconSnapshot habbicons) => session.Send(new UserHabbiconsComposer(habbicons));
}
