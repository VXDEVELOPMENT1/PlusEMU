using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Chat.Filter;

namespace Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;

/// <summary>[furni id]: the editor asks for the stored window of a UI furni.</summary>
public sealed class WiredUiGetConfigurationEvent : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        room.GetWired().SendUiEditor(session, BuildersClubItemIds.FromWire(packet.ReadUInt()));

        return Task.CompletedTask;
    }
}

/// <summary>The window data block: the editor saves a UI furni. The hotel word filter applies to each line of its texts.</summary>
public sealed class WiredUiUpdateConfigurationEvent(IWordFilterManager wordFilter) : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        room.GetWired().SaveUiWindow(session, packet, text => string.Join('\n', text.Split('\n').Select(Filter)));

        return Task.CompletedTask;
    }

    private string Filter(string line)
    {
        var filtered = wordFilter.CheckMessage(line);

        return filtered == line.TrimEnd(' ') ? line : filtered;
    }
}

/// <summary>[furni id, request id, input name, value]: a user pressed a button or a key of an open window.</summary>
public sealed class WiredUiInputEvent : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        var furniId = BuildersClubItemIds.FromWire(packet.ReadUInt());
        var requestId = packet.ReadInt();
        var input = packet.ReadString();
        packet.ReadString();
        room.GetWired().UiInput(session, furniId, requestId, input);

        return Task.CompletedTask;
    }
}

/// <summary>[furni id]: the user closed a window.</summary>
public sealed class WiredUiCloseEvent : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        room.GetWired().UiUserClosed(session, BuildersClubItemIds.FromWire(packet.ReadUInt()));

        return Task.CompletedTask;
    }
}
