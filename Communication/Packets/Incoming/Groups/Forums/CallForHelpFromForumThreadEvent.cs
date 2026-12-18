using Plus.Communication.Packets.Incoming.Moderation;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups.Forums;

namespace Plus.Communication.Packets.Incoming.Groups.Forums;

internal sealed class CallForHelpFromForumThreadEvent(IGroupForumService service) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        var groupId = packet.ReadInt();
        var threadId = packet.ReadInt();
        var topic = packet.ReadInt();
        service.Report(session, groupId, threadId, 0, topic,
            SubmitNewTicketEvent.Cut(packet.ReadString(), SubmitNewTicketEvent.MaxMessageLength));

        return Task.CompletedTask;
    }
}
