using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Rooms;

namespace Plus.Communication.Packets.Incoming.Rooms.Engine;

/// <summary>Sent on every click on a room unit. It does nothing: LookTo or WiredClickUser turns the clicker.</summary>
public sealed class ClickCharacterEvent : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet) => Task.CompletedTask;
}
