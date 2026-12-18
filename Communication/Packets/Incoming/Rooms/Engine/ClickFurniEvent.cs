using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Rooms;

namespace Plus.Communication.Packets.Incoming.Rooms.Engine;

public sealed class ClickFurniEvent(IFurnitureUseService furniture) : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        int wireId, category;

        try {
            wireId = packet.ReadInt();
            category = packet.ReadInt();
        }
        catch (ArgumentException) {
            return Task.CompletedTask;
        }

        // The AIR client sends [floor id, 0] or [-wall id, 0].
        var air = category == 0;

        if (wireId == 0 || !air && category is not (10 or 20) || packet.HasDataRemaining()) {
            return Task.CompletedTask;
        }

        var wall = category == 20 || air && wireId < 0;
        furniture.Click(room, session, new(ItemId(wireId, wall), wall));

        return Task.CompletedTask;
    }

    /// <summary>WALL uses a negative magnitude; FLOOR uses the id's uint bits, including temporary ids.</summary>
    internal static uint ItemId(int wireId, bool wall)
    {
        var id = BuildersClubItemIds.FromWire(wall ? (uint)Math.Abs((long)wireId) : unchecked((uint)wireId));

        return TemporaryItemIds.FromWire(id, wall);
    }
}
