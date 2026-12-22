using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items.Wired.Cinematic;

namespace Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;

/// <summary>[room id, count, count x (code, n, n x int, text only for code 80)]: camera, darkness and speech operations for one user.</summary>
public sealed class CinematicWiredComposer(uint roomId, IReadOnlyList<CinematicWiredOperation> operations) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.CinematicWiredComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger((int)roomId);
        packet.WriteInteger(operations.Count);

        foreach (var operation in operations) {
            packet.WriteInteger(operation.Code);
            packet.WriteInteger(operation.Params.Length);

            foreach (var value in operation.Params) {
                packet.WriteInteger(value);
            }

            if (operation.Code == CinematicWiredOperation.SpeechCode) {
                packet.WriteString(operation.Text ?? "");
            }
        }
    }
}

/// <summary>[room id, sample id]: the client plays one Trax sample once.</summary>
public sealed class WiredPlayTraxSoundComposer(uint roomId, int sampleId) : IServerPacket
{
    public uint MessageId => ServerPacketHeader.WiredPlayTraxSoundComposer;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger((int)roomId);
        packet.WriteInteger(sampleId);
    }
}
