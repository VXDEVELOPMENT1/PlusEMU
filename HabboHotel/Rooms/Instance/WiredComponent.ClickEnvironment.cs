using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Modern.Addons;

namespace Plus.HabboHotel.Rooms.Instance;

public partial class WiredComponent
{
    // Click User triggers and Context Menu Items: while the room has one, the client waits for the click response.
    private readonly HashSet<uint> _clickResponders = [];

    private void UpdateClickEnvironment(uint id, IWiredItem? item = null)
    {
        var hadResponder = _clickResponders.Count != 0;

        if (item is IWiredConfiguredItem { Descriptor.CanonicalName: "wf_trg_click_user" or WiredContextMenuRule.Addon }) {
            _clickResponders.Add(id);
        }
        else {
            _clickResponders.Remove(id);
        }

        if (hadResponder == (_clickResponders.Count != 0)) {
            return;
        }

        PublishEnvironment();
    }

    private void PublishEnvironment()
    {
        // Room unload drops the user manager before it detaches the furni, so nobody is left to tell.
        if (_room.GetRoomUserManager() is not { } users) {
            return;
        }

        var environment = Environment();

        foreach (var viewer in _fxViewers.Keys.Where(viewer => ReferenceEquals(users.GetRoomUserByVirtualId(viewer.VirtualId), viewer))) {
            viewer.GetClient()?.Send(environment);
        }
    }

    private WiredEnvironmentComposer Environment() =>
        new(_clickResponders.Count != 0, EnabledAchievements(), ListenedUiInputs(), UiFurniInRoom().Any());
}
