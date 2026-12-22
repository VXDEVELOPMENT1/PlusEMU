using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Rooms.Chat;

public class ChatComposer : IServerPacket
{
    private readonly int _virtualId;
    private readonly string _message;
    private readonly int _emotion;
    private readonly int _colour;
    private readonly int _receiverVirtualId;
    private readonly int _trackingId;
    public uint MessageId => ServerPacketHeader.ChatComposer;

    /// <param name="trackingId">The tracking id the speaker's client sent with the chat, for the speaker only. -1 for everyone else.</param>
    public ChatComposer(int virtualId, string message, int emotion, int colour, int receiverVirtualId, int trackingId = RoomChatPacket.NoTrackingId)
    {
        _virtualId = virtualId;
        _message = message;
        _emotion = emotion;
        _colour = colour;
        _receiverVirtualId = receiverVirtualId;
        _trackingId = trackingId;
    }

    public void Compose(IOutgoingPacket packet)
    {
        RoomChatPacket.Write(packet, _virtualId, _message, _emotion, _colour, _receiverVirtualId, trackingId: _trackingId);
    }
}
