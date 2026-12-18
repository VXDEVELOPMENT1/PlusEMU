using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Messenger.FriendBar;

namespace Plus.Communication.Packets.Outgoing.Sound;

public class SoundSettingsComposer : IServerPacket
{
    private readonly int[] _volumes;
    private readonly bool _chatPreference;
    private readonly bool _invitesStatus;
    private readonly bool _focusPreference;
    private readonly int _friendBarState;
    private readonly WiredAccountPreferences _wired;
    private readonly ChatDisplayPreferences _display;
    private readonly KeyboardLayout _keyboardLayout;

    public uint MessageId => ServerPacketHeader.SoundSettingsComposer;

    public SoundSettingsComposer(IEnumerable<int> volumes, bool chatPreference, bool invitesStatus, bool focusPreference, int friendBarState, WiredAccountPreferences wired, ChatDisplayPreferences display, KeyboardLayout keyboardLayout)
    {
        _volumes = volumes.ToArray();
        _chatPreference = chatPreference;
        _invitesStatus = invitesStatus;
        _focusPreference = focusPreference;
        _friendBarState = friendBarState;
        _wired = wired;
        _display = display;
        _keyboardLayout = keyboardLayout;
    }

    public static SoundSettingsComposer For(Habbo habbo) => new(habbo.ClientVolume, habbo.ChatPreference, habbo.AllowMessengerInvites,
        habbo.FocusPreference, FriendBarStateUtility.GetInt(habbo.FriendbarState), habbo.WiredPreferences, habbo.ChatDisplay, habbo.KeyboardLayout);

    public void Compose(IOutgoingPacket packet)
    {
        // The client reads three volumes, three bools, two ints,
        // three bools, an int and a bool; everything after that is optional.
        for (var index = 0; index < 3; index++) {
            packet.WriteInteger(index < _volumes.Length ? _volumes[index] : 0);
        }

        packet.WriteBoolean(_chatPreference);
        packet.WriteBoolean(_invitesStatus);
        packet.WriteBoolean(_focusPreference);
        packet.WriteInteger(_friendBarState);
        packet.WriteInteger(0);
        packet.WriteBoolean(_wired.MenuButton);
        packet.WriteBoolean(_wired.InspectButton);
        packet.WriteBoolean(_wired.PlayTestMode);
        packet.WriteInteger(0);
        packet.WriteBoolean(_wired.WhisperDisabled);
        packet.WriteBoolean(_wired.ShowAllNotifications);
        packet.WriteString(_wired.UiStyle);
        packet.WriteInteger(_display.ChatSize);
        packet.WriteInteger(_display.ChatMode);
        packet.WriteInteger(_display.BubbleWidth);
        packet.WriteInteger(_display.ScrollSpeed);
        packet.WriteInteger(_display.OnlineIndicator);
        packet.WriteInteger((int)_keyboardLayout);
        // A wired volume below zero leaves the client's own value.
        packet.WriteInteger(_volumes.Length > 3 ? _volumes[3] : -1);
    }
}
