using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;

/// <summary>
/// [click user wired, n, enabled achievement x n, n, listened input x n, custom input window]. The enabled
/// achievements are what the room's Achievement Enabler add-ons list; Progress Achievement's editor offers them (achievementsInRoom).
/// </summary>
public sealed class WiredEnvironmentComposer(bool hasClickUser, IReadOnlyList<string>? achievements = null) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredEnvironmentComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteBoolean(hasClickUser);
        packet.WriteInteger(achievements?.Count ?? 0);

        foreach (var achievement in achievements ?? []) {
            packet.WriteString(achievement);
        }

        packet.WriteInteger(0);
        packet.WriteBoolean(false);
    }
}
