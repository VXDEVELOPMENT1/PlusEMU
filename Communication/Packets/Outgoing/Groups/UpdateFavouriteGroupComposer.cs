using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Groups;

namespace Plus.Communication.Packets.Outgoing.Groups;

public class UpdateFavouriteGroupComposer : IServerPacket
{
    private readonly FavouriteGroupSnapshot _snapshot;
    public uint MessageId => ServerPacketHeader.UpdateFavouriteGroupComposer;

    public UpdateFavouriteGroupComposer(FavouriteGroupSnapshot snapshot) => _snapshot = snapshot;

    public void Compose(IOutgoingPacket packet)
    {
        packet.WriteInteger(_snapshot.VirtualId);
        packet.WriteInteger(_snapshot.GroupId);
        packet.WriteInteger(_snapshot.Status);
        packet.WriteString(_snapshot.Name);
    }
}
