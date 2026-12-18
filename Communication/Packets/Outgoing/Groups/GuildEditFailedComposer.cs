using Plus.HabboHotel.GameClients;
namespace Plus.Communication.Packets.Outgoing.Groups;

/// <summary>Reasons: 0 room is already a homeroom, 1 invalid name, 2 HC needed, 3 membership limit, 4 safety lock.</summary>
public sealed class GuildEditFailedComposer(int reason) : IServerPacket
{
    public const int RoomTaken = 0;
    public const int InvalidName = 1;
    public const int ClubRequired = 2;

    public uint MessageId => ServerPacketHeader.GuildEditFailedComposer;

    public void Compose(IOutgoingPacket packet) => packet.WriteInteger(reason);
}
