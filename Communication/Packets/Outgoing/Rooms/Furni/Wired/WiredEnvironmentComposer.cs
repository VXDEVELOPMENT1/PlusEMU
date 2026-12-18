using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;

/// <summary>
/// [click user wired, n, enabled achievement x n, n, listened input x n, custom input window]. The enabled
/// achievements are what the room's Achievement Enabler add-ons list; Progress Achievement's editor offers them (achievementsInRoom).
/// The listened inputs are the names the room's UI Input triggers list, and the room has a custom input window when it has a UI furni.
/// </summary>
public sealed class WiredEnvironmentComposer(bool hasClickUser, IReadOnlyList<string>? achievements = null, IReadOnlyList<string>? listenedInputs = null,
    bool hasCustomInputUi = false) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredEnvironmentComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteBoolean(hasClickUser);
        WriteStrings(packet, achievements ?? []);
        WriteStrings(packet, listenedInputs ?? []);
        packet.WriteBoolean(hasCustomInputUi);
    }

    private static void WriteStrings(IOutgoingPacket packet, IReadOnlyList<string> values)
    {
        packet.WriteInteger(values.Count);

        foreach (var value in values) {
            packet.WriteString(value);
        }
    }
}
