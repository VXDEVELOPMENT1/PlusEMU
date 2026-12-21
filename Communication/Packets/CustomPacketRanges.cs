using Plus.HabboHotel.Items.Wired;

namespace Plus.Communication.Packets;

public enum PacketRangeDirection
{
    ClientToServer,
    ServerToClient
}

public sealed record CustomPacketRange(string Name, PacketRangeDirection Direction, uint Start, uint End, string Feature)
{
    public bool Contains(uint id) => id >= Start && id <= End;
}

public sealed record ReservedClientPacket(string RendererConstant, uint Id, string Reason);

/// <summary>
/// Header ids that are not official. Every non-placeholder id below 65000 in
/// <see cref="Incoming.ClientPacketHeader"/> and <see cref="Outgoing.ServerPacketHeader"/> that the client does not
/// register belongs to one of these ranges. The same ranges are the custom entries of Volt-Renderer
/// protocol/packet-field-contracts.json (registry.ranges). None of them holds an official id.
/// </summary>
public static class CustomPacketRanges
{
    /// <summary>Ids of 65000 and above are placeholders for packets the client build does not carry.</summary>
    public const uint PlaceholderStart = 65000;

    public static readonly IReadOnlyList<CustomPacketRange> All =
    [
        new("client_extensions_client", PacketRangeDirection.ClientToServer, 4080, 4099, "client_extensions"),
        new("messenger_client", PacketRangeDirection.ClientToServer, 4900, 4999, "messenger"),
        new("room_extras_client", PacketRangeDirection.ClientToServer, 6200, 6299, "room_extras"),
        new("custom_features_client", PacketRangeDirection.ClientToServer, 9300, 9399, "custom_features"),
        new("custom_features_high_client", PacketRangeDirection.ClientToServer, 9400, 9499, "custom_features"),
        new("catalog_tools_client", PacketRangeDirection.ClientToServer, 10000, 10099, "catalog_tools"),
        new("reward_track_tools_client", PacketRangeDirection.ClientToServer, 10100, 10199, "reward_track_tools"),
        new("unreleased_habbo_client", PacketRangeDirection.ClientToServer, UnreleasedHabboFeatures.PacketRangeStart, UnreleasedHabboFeatures.PacketRangeEnd,
            UnreleasedHabboFeatures.PacketRangeFeature),
        new("client_extensions_server", PacketRangeDirection.ServerToClient, 4050, 4099, "client_extensions"),
        new("messenger_server", PacketRangeDirection.ServerToClient, 4900, 4999, "messenger"),
        new("room_tools_server", PacketRangeDirection.ServerToClient, 5100, 5199, "room_tools"),
        new("room_extras_server", PacketRangeDirection.ServerToClient, 5200, 5299, "room_extras"),
        new("custom_features_server", PacketRangeDirection.ServerToClient, 9300, 9399, "custom_features"),
        new("custom_features_high_server", PacketRangeDirection.ServerToClient, 9400, 9499, "custom_features"),
        new("unreleased_habbo_server", PacketRangeDirection.ServerToClient, UnreleasedHabboFeatures.PacketRangeStart, UnreleasedHabboFeatures.PacketRangeEnd,
            UnreleasedHabboFeatures.PacketRangeFeature)
    ];

    /// <summary>
    /// Custom ids Volt-Renderer can send that this server does not handle yet. They stay reserved so no other incoming
    /// header takes them; the packets are dropped until the feature exists here.
    /// </summary>
    public static readonly IReadOnlyList<ReservedClientPacket> ReservedClientPackets =
    [
        new("WIRED_ARRAY_INSPECTION_REQUEST", 10034, "Array variable inspection; not implemented."),
        new("WIRED_ARRAY_INSPECTION_UPDATE", 10035, "Array variable inspection edit; not implemented.")
    ];

    public static CustomPacketRange? Find(PacketRangeDirection direction, uint id) =>
        All.FirstOrDefault(range => range.Direction == direction && range.Contains(id));
}
