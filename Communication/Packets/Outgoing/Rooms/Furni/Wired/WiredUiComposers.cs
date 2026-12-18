using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired.Ui;

namespace Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;

/// <summary>[furni id]: the client opens the UI furni editor and asks for the window.</summary>
public sealed class WiredUiOpenConfigurationComposer(uint furniId) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredUiOpenConfigurationComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteUInteger(BuildersClubItemIds.ToWire(furniId));
}

/// <summary>The stored window of a UI furni, for its editor.</summary>
public sealed class WiredUiConfigurationComposer(WiredUiWindow window) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredUiConfigurationComposer;

    public void Compose(IOutgoingPacket packet) => WiredUiWindowCodec.Write(packet, window);
}

/// <summary>[furni id, result code].</summary>
public sealed class WiredUiUpdateResultComposer(uint furniId, WiredUiSaveResult result) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredUiUpdateResultComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteUInteger(BuildersClubItemIds.ToWire(furniId));
        packet.WriteInteger((int)result);
    }
}

/// <summary>Shows a window to one user.</summary>
public sealed class WiredUiShowComposer(WiredUiWindow window) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredUiShowComposer;

    public void Compose(IOutgoingPacket packet) => WiredUiWindowCodec.Write(packet, window);
}

/// <summary>[furni id]: closes the window of that furni.</summary>
public sealed class WiredUiCloseComposer(uint furniId) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredUiCloseComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteUInteger(BuildersClubItemIds.ToWire(furniId));
}

/// <summary>[furni id, request id, input name, result, value].</summary>
public sealed class WiredUiInputResultComposer(uint furniId, int requestId, string input, WiredUiInputResult result, string value) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredUiInputResultComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteUInteger(BuildersClubItemIds.ToWire(furniId));
        packet.WriteInteger(requestId);
        packet.WriteString(input);
        packet.WriteInteger((int)result);
        packet.WriteString(value);
    }
}
