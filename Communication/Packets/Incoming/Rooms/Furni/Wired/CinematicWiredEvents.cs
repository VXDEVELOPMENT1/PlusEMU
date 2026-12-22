using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Rooms;

namespace Plus.Communication.Packets.Incoming.Rooms.Furni.Wired;

/// <summary>[room id, speech id, reason]: a cinematic speech card closed for the user (0 Next, 1 timeout, 2 cancel).</summary>
public sealed class CompleteCinematicSpeechEvent : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        var roomId = packet.ReadUInt();
        var speechId = packet.ReadInt();
        var reason = packet.ReadInt();
        room.GetWired().CompleteCinematicSpeech(session, roomId, speechId, reason);

        return Task.CompletedTask;
    }
}

/// <summary>Empty: the user pressed Skip on the cinematic camera.</summary>
public sealed class SkipCinematicCameraEvent : RoomPacketEvent
{
    public override Task Parse(Room room, GameClient session, IIncomingPacket packet)
    {
        room.GetWired().SkipCinematicCamera(session);

        return Task.CompletedTask;
    }
}
