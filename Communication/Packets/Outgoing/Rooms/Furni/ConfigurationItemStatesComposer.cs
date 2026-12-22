using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Rooms.Furni;

// The client reads these room-wide switches in this order; the later ones are optional on its side
public sealed class ConfigurationItemStatesComposer(bool chooserDisabled, bool invisibleFurni, bool handItemBlocked = false, bool cameraDisabled = false)
    : IServerPacket
{
    public bool HandItemBlocked => handItemBlocked;
    public bool ChooserDisabled => chooserDisabled;
    public bool InvisibleFurni => invisibleFurni;
    public bool CameraDisabled => cameraDisabled;
    public uint MessageId => ServerPacketHeader.ConfigurationItemStatesComposer;
    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteBool(handItemBlocked);
        packet.WriteBool(chooserDisabled);
        packet.WriteBool(false); // free furni movements
        packet.WriteBool(invisibleFurni);
        // The client skips the fifth flag.
        packet.WriteBool(false);
        packet.WriteBool(cameraDisabled);
    }
}
