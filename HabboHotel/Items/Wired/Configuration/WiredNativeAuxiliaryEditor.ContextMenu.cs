using System.Collections.Immutable;
using Plus.HabboHotel.Items.Wired.Modern.Addons;

namespace Plus.HabboHotel.Items.Wired.Configuration;

/// <summary>The Custom Context Menu boxes: the Context Menu Item add-on and User Clicks Context Menu.</summary>
internal static partial class WiredNativeAuxiliaryEditor
{
    private static IEnumerable<KeyValuePair<string, Spec>> ContextMenu()
    {
        // Each of the 12 variable slots has a furni source (the clicked furni) and a user source (the viewer, or the clicked user).
        ImmutableArray<ImmutableArray<int>> furni = [.. Enumerable.Repeat<ImmutableArray<int>>([WiredSources.Trigger], WiredContextMenuRule.Slots)];
        ImmutableArray<ImmutableArray<int>> users = [.. Enumerable.Repeat<ImmutableArray<int>>([WiredSources.Trigger, WiredSources.ClickedUser], WiredContextMenuRule.Slots)];

        yield return new(WiredContextMenuRule.Addon, new(Sources(furni, users, WiredContextMenuRule.Defaults, WiredContextMenuRule.Slots), n =>
            Shape(n, WiredContextMenuRule.IntCount, WiredContextMenuRule.Slots, WiredContextMenuRule.Slots, WiredContextMenuRule.Slots)
            && WiredContextMenuRule.IsShape(n.OwnedIntParams, n.UserSourceTypes)
                ? Draft(n, [.. n.OwnedIntParams, .. n.UserSourceTypes], n.Text) : null));

        // [menu type (1 user, 0 furni)]; the button id, empty while unconfigured.
        yield return new(WiredContextMenuRule.Trigger, new(Meta(0, 0, [1]), n =>
            Shape(n, 1, 0, 0, 0) && n.OwnedIntParams[0] is 0 or 1 && (n.Text.Length == 0 || WiredContextMenuRule.IsButtonId(n.Text))
                ? Draft(n, n.OwnedIntParams, n.Text) : null));
    }
}
