using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Packets.Outgoing.Rooms.Chat;

/// <summary>
/// Chat, shout and whisper share one parser: user id, text, gesture, style, links, tracking id, the receiver room index, the bubble
/// width, hideUsername, the location and the speech indicator colour. A public chat echoes the tracking id its speaker's client sent
/// to the speaker only; everything else sends -1. The receiver is the viewing client's own room index, and the width, the location
/// and the indicator are -1 without an override.
/// </summary>
internal static class RoomChatPacket
{
    public const int NoBubbleWidth = -1;
    public const int NoTrackingId = -1;
    private const int NoSpeechIndicator = -1;

    public static void Write(IOutgoingPacket packet, int virtualId, string message, int gesture, int style, int receiverVirtualId,
        int bubbleWidth = NoBubbleWidth, bool hideUsername = false, (int X, int Y)? location = null, int? speechIndicator = null,
        int trackingId = NoTrackingId)
    {
        packet.WriteInteger(virtualId);
        packet.WriteString(message);
        packet.WriteInteger(gesture);
        packet.WriteInteger(style);
        packet.WriteInteger(0);
        packet.WriteInteger(trackingId);
        packet.WriteInteger(receiverVirtualId);
        packet.WriteInteger(bubbleWidth);
        packet.WriteBoolean(hideUsername);
        var (x, y) = location ?? (-1, -1);
        packet.WriteInteger(x);
        packet.WriteInteger(y);
        packet.WriteInteger(speechIndicator ?? NoSpeechIndicator);
    }
}
