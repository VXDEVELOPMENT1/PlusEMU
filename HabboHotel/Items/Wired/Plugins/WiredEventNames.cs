using Plus.HabboHotel.Items.Wired.Runtime;

namespace Plus.HabboHotel.Items.Wired.Plugins;

/// <summary>The fixed name that a plugin gets for each kind of Wired event. The SDK lists the same names in <c>WiredEventKinds</c>.</summary>
internal static class WiredEventNames
{
    public static string Of(WiredEventKind kind) => kind switch
    {
        WiredEventKind.Enter => "enters_room",
        WiredEventKind.Leave => "leaves_room",
        WiredEventKind.Speech => "says_something",
        WiredEventKind.WalkOn => "walks_on_furni",
        WiredEventKind.WalkOff => "walks_off_furni",
        WiredEventKind.Use => "uses_furni",
        WiredEventKind.StateChanged => "furni_state_changed",
        WiredEventKind.GameStart => "game_starts",
        WiredEventKind.GameEnd => "game_ends",
        WiredEventKind.Collision => "collision",
        WiredEventKind.Score => "score_achieved",
        WiredEventKind.AvatarAction => "performs_action",
        WiredEventKind.ClickFurni => "clicks_furni",
        WiredEventKind.ClickTile => "clicks_tile",
        WiredEventKind.ClickUser => "clicks_avatar",
        WiredEventKind.BotReachedFurni => "bot_reaches_furni",
        WiredEventKind.BotReachedUser => "bot_reaches_avatar",
        WiredEventKind.Counter => "counter_reaches_time",
        WiredEventKind.Signal => "receives_signal",
        WiredEventKind.Variable => "variable_changes",
        WiredEventKind.Periodic => "repeats_periodically",
        WiredEventKind.Elapsed => "at_given_time",
        WiredEventKind.TransactionComplete => "transaction_completes",
        WiredEventKind.TransactionFail => "transaction_fails",
        WiredEventKind.Inspection => "inspection",
        WiredEventKind.RoomInitialized => "room_starts",
        WiredEventKind.LinkMessage => "receives_message",
        WiredEventKind.LinkDataframe => "receives_data",
        WiredEventKind.GroupMembership => "group_membership_changes",
        WiredEventKind.ContextMenu => "clicks_context_menu",
        WiredEventKind.UiInput => "ui_input",
        WiredEventKind.UiClosed => "ui_closed",
        WiredEventKind.CameraSkip => "skips_camera",
        WiredEventKind.Plugin => "plugin_trigger",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A Wired event kind without a name for plugins."),
    };
}
