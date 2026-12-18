using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.PathFinding;

namespace Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;

/// <summary>A click on a room unit while the room needs the click response: fires Click User and answers with the wired menu.</summary>
public sealed class WiredClickUserEvent : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        int virtualId;
        var openMenu = true;
        var turn = true;

        try {
            virtualId = packet.ReadInt();
        }
        catch (ArgumentException) {
            return Task.CompletedTask;
        }

        if (packet.HasDataRemaining()) {
            return Task.CompletedTask;
        }

        var actor = room.GetRoomUserManager().GetRoomUserByHabbo(session.GetHabbo().Id);
        var target = room.GetRoomUserManager().GetRoomUserByVirtualId(virtualId);

        if (actor == null || actor.IsBot || target == null || !target.IsBot && target.GetClient()?.GetHabbo() == null) {
            return Task.CompletedTask;
        }

        // Clicking a user or bot fires Click User, with the clicker as the triggering user. A pet only gets its menu.
        if (!target.IsPet) {
            var result = room.GetWired().DispatchClickUser(actor, target);
            openMenu = !result.BlockMenu;
            turn = !result.DoNotRotate;
        }

        // The client sends no LookTo while the room needs this click, so the server turns the clicker.
        if (turn && Rotation.Calculate(actor.X, actor.Y, target.X, target.Y) != actor.RotBody) {
            actor.TurnToward(target.X, target.Y);
        }

        session.Send(new WiredClickUserResponseComposer(virtualId, openMenu,
            room.GetWired().ContextMenu(new(WiredEventKind.ContextMenu) { Actor = actor, TargetUser = target })));

        return Task.CompletedTask;
    }
}
