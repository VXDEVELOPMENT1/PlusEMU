namespace Plus.Plugin;

/// <summary>The values of <see cref="WiredEventInfo.Kind"/>: the kind of event that started a Wired stack. These names stay the same in every version.</summary>
public static class WiredEventKinds
{
    public const string EntersRoom = "enters_room";
    public const string LeavesRoom = "leaves_room";
    public const string SaysSomething = "says_something";
    public const string WalksOnFurni = "walks_on_furni";
    public const string WalksOffFurni = "walks_off_furni";
    public const string UsesFurni = "uses_furni";
    public const string FurniStateChanged = "furni_state_changed";
    public const string GameStarts = "game_starts";
    public const string GameEnds = "game_ends";
    public const string Collision = "collision";
    public const string ScoreAchieved = "score_achieved";
    public const string PerformsAction = "performs_action";
    public const string ClicksFurni = "clicks_furni";
    public const string ClicksTile = "clicks_tile";
    public const string ClicksAvatar = "clicks_avatar";
    public const string BotReachesFurni = "bot_reaches_furni";
    public const string BotReachesAvatar = "bot_reaches_avatar";
    public const string CounterReachesTime = "counter_reaches_time";
    public const string ReceivesSignal = "receives_signal";
    public const string VariableChanges = "variable_changes";
    public const string RepeatsPeriodically = "repeats_periodically";
    public const string AtGivenTime = "at_given_time";
    public const string TransactionCompletes = "transaction_completes";
    public const string TransactionFails = "transaction_fails";
    public const string Inspection = "inspection";
    public const string RoomStarts = "room_starts";
    public const string ReceivesMessage = "receives_message";
    public const string ReceivesData = "receives_data";
    public const string GroupMembershipChanges = "group_membership_changes";
    public const string ClicksContextMenu = "clicks_context_menu";
    public const string UiInput = "ui_input";
    public const string UiClosed = "ui_closed";
    public const string SkipsCamera = "skips_camera";

    /// <summary>A trigger of a plugin started the stack. <see cref="WiredEventInfo.PluginTrigger"/> holds its name.</summary>
    public const string PluginTrigger = "plugin_trigger";
}
