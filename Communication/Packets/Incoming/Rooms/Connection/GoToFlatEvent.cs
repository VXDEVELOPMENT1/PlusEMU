using Plus.Communication.Packets.Outgoing.Rooms.Session;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Incoming.Rooms.Connection;

internal class GoToFlatEvent : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet)
    {
        var habbo = session.GetHabbo();

        if (!habbo.InRoom) {
            var roomId = packet.ReadUInt();

            // The connection opened when the user rang the doorbell.
            if (roomId != 0 && habbo.AdmittedRoomId == roomId) {
                habbo.PrepareRoom(roomId, "", openConnection: false);
            }

            return Task.CompletedTask;
        }

        if (!session.GetHabbo().EnterRoom(session.GetHabbo().CurrentRoom)) {
            session.Send(new CloseConnectionComposer());
        }

        return Task.CompletedTask;
    }
}
