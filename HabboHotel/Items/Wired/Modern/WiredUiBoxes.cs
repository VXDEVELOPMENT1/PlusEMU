using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Items.Wired.Ui;
using Plus.HabboHotel.Rooms;

namespace Plus.HabboHotel.Items.Wired.Modern;

/// <summary>
/// The runtime of the six Wired UI boxes. Runtime ints: [option] for the effects, [same window group, quantifier] for the conditions.
/// </summary>
public static class WiredUiBoxes
{
    /// <summary>The picked UI furni: the saved picks, which still count after the furni left the room, or the selector's furni.</summary>
    public static uint[] Picks(WiredConfiguration config, Func<Item[]> selected) =>
        config.FurniSources.GetValueOrDefault("items") == WiredSources.Selected ? [.. config.SelectedItems] : [.. selected().Select(item => item.Id)];

    public static bool Execute(string name, WiredRuntimeContext context, WiredConfiguration config, uint[] picks, RoomUser[] users)
    {
        var option = config.IntParams is [1, ..];
        var people = People(users);

        return name == WiredUiRules.OpenAction
            ? context.Room.GetWired().OpenUi(context, people, picks, option) : context.Room.GetWired().CloseUi(context, people, picks, option);
    }

    /// <summary>
    /// Every user must match, and with no users the condition is false. Is Open: the quantifier over the picked windows. Not Open: the
    /// opposite of Is Open with the same quantifier.
    /// </summary>
    public static bool Evaluate(string name, WiredRuntimeContext context, WiredConfiguration config, uint[] picks, RoomUser[] users)
    {
        var people = People(users);

        if (people.Length == 0) {
            return false;
        }

        var sameGroup = config.IntParams is [1, ..];
        var quantifier = config.IntParams.ElementAtOrDefault(1);
        var wired = context.Room.GetWired();

        return people.All(user => WiredRoomOperations.Quantify(picks.Select(furniId => wired.UiIsOpen(user.HabboId, furniId, sameGroup)), quantifier)
            == (name == WiredUiRules.IsOpenCondition));
    }

    // Only users with a client can see a window.
    private static RoomUser[] People(RoomUser[] users) => [.. users.Where(user => user.GetClient() != null)];

    /// <summary>The event is about a picked furni, and UI Input lists the input's full name. Null picks wait for the selectors.</summary>
    public static bool Matches(string name, WiredRuntimeEvent evt, WiredConfiguration config, uint[]? picks) =>
        evt.Actor != null && (picks == null || picks.Contains(evt.SourceId)) && (name != WiredUiRules.InputTrigger || WiredUiRules.Lists(config.Text, evt.Message));
}
