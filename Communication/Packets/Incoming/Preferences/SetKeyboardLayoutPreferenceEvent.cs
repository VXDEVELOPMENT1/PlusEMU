using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users;

namespace Plus.Communication.Packets.Incoming.Preferences;

internal class SetKeyboardLayoutPreferenceEvent(IUserProfileService profiles) : IPacketEvent
{
    public Task Parse(GameClient session, IIncomingPacket packet) =>
        packet.Buffer.Length < sizeof(int) ? Task.CompletedTask : profiles.SetKeyboardLayout(session, packet.ReadInt());
}
