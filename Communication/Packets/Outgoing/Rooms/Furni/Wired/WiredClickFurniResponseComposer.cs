using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items.Wired.Modern.Addons;

namespace Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;

/// <summary>The wired menu of a clicked furni: its id (a wall item's is negative), then the items.</summary>
public sealed class WiredClickFurniResponseComposer(int furniId, IReadOnlyList<WiredContextMenuEntry> items) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredClickFurniResponseComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(furniId);
        WriteItems(packet, items);
    }

    internal static void WriteItems(IOutgoingPacket packet, IReadOnlyList<WiredContextMenuEntry> items)
    {
        packet.WriteInteger(items.Count);

        foreach (var item in items) {
            packet.WriteInteger(item.ItemId);
            packet.WriteString(item.Text);
            packet.WriteBoolean(item.Enabled);
        }
    }
}
