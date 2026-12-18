using Plus.Communication.Packets.Incoming.Rooms.Engine;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Rooms;

namespace Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;

/// <summary>A click on a wired menu item: bool user menu, int target (room index, or furni id with wall items negative), int item id.</summary>
internal sealed class WiredContextMenuClickEvent : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        bool userMenu;
        int target, itemId;

        try {
            (userMenu, target, itemId) = (packet.ReadBool(), packet.ReadInt(), packet.ReadInt());
        }
        catch (ArgumentException) {
            return Task.CompletedTask;
        }

        if (room.GetRoomUserManager() is not { } users || users.GetRoomUserByHabbo(session.GetHabbo().Id) is not { IsBot: false } clicker) {
            return Task.CompletedTask;
        }

        WiredRuntimeEvent? click = userMenu
            ? users.GetRoomUserByVirtualId(target) is { } unit ? new(WiredEventKind.ContextMenu) { Actor = clicker, TargetUser = unit } : null
            : target != 0 && room.GetRoomItemHandler().GetItem(ClickFurniEvent.ItemId(target, target < 0)) is { } furni && furni.IsWallItem == target < 0
                ? new(WiredEventKind.ContextMenu) { Actor = clicker, EventItem = furni } : null;

        if (click != null) {
            room.GetWired().ClickContextMenu(click, BuildersClubItemIds.FromWire(unchecked((uint)itemId)));
        }

        return Task.CompletedTask;
    }
}
