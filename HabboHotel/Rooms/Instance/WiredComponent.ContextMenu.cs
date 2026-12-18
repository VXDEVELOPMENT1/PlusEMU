using System.Collections.Immutable;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Items.Wired;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Modern.Addons;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Items.Wired.Variables;

namespace Plus.HabboHotel.Rooms.Instance;

/// <summary>The room's Context Menu Item add-ons: the menu each viewer sees on a room unit or furni, and the clicks that fire User Clicks Context Menu.</summary>
public partial class WiredComponent
{
    /// <summary>
    /// The items the viewer (the actor) sees on the menu of the clicked room unit (the target user) or furni (the event item), in
    /// add-on order (stack height, then item id). Disabled items are kept so the client greys them out.
    /// </summary>
    public IReadOnlyList<WiredContextMenuEntry> ContextMenu(WiredRuntimeEvent view) =>
        [.. MenuItems(view, out var context).Select(item => new WiredContextMenuEntry(unchecked((int)BuildersClubItemIds.ToWire(item.Box.Item.Id)),
            MenuText(context!, item.Box, item.Rule.Text), item.Enabled))];

    /// <summary>A click counts only when the item is visible and enabled for the clicker on that target now.</summary>
    public bool ClickContextMenu(WiredRuntimeEvent click, uint itemId) =>
        MenuItems(click, out _).FirstOrDefault(item => item.Enabled && item.Box.Item.Id == itemId) is { Rule: { } rule }
        && Dispatch(click with { Message = rule.ButtonId });

    internal ImmutableArray<WiredContextMenuOption> ContextMenuOptions() => [.. MenuBoxes()
        .Select(box => WiredContextMenuRule.Parse(box.Configuration) is { } rule ? new WiredContextMenuOption(box.Item.Id, rule.ButtonId, rule.UserMenu) : null)
        .OfType<WiredContextMenuOption>()];

    private IEnumerable<IWiredConfiguredItem> MenuBoxes() =>
        ConfiguredBoxes(WiredContextMenuRule.Addon).OrderBy(box => box.Item.GetZ).ThenBy(box => box.Item.Id);

    private List<(IWiredConfiguredItem Box, WiredContextMenuRule Rule, bool Enabled)> MenuItems(WiredRuntimeEvent view, out WiredRuntimeContext? context)
    {
        var items = new List<(IWiredConfiguredItem, WiredContextMenuRule, bool)>();
        context = null;
        var candidates = MenuBoxes().Select(box => (Box: box, Rule: WiredContextMenuRule.Parse(box.Configuration)))
            .Where(pair => pair.Rule is { } rule && (view.TargetUser is { } unit ? rule.Shows(view.Actor!, unit) : view.EventItem is { } furni && rule.Shows(furni)))
            .ToArray();

        if (candidates.Length == 0) {
            return items;
        }

        // The viewer is the triggering user and the clicked furni the triggering furni.
        context = new WiredRuntimeContext(_room, view, _targets, this)
        {
            NowMilliseconds = _engine.NowMilliseconds,
            Triggering = new(view.EventItem is { } item ? [item.Id] : [], [view.Actor!.VirtualId])
        };
        using var queries = new WiredVariableQueries(Variables.Module, WiredVariableRuntimeFrames.Create(context, context.VariableFrame));

        foreach (var (box, rule) in candidates) {
            bool Holds(WiredContextMenuCondition condition) => WiredContextMenuRule.Holds(condition, (target, variable, userSource) =>
                WiredNativeAuxiliaryEditor.TryTarget(target, out var scalar)
                    ? queries.ReadOperand((WiredVariableTarget)scalar, variable, userSource, WiredSources.Trigger, box.Configuration) : null);

            if (rule!.Visibility.All(Holds)) {
                items.Add((box, rule, rule.Enable.All(Holds)));
            }
        }

        return items;
    }

    // The text output add-ons stacked with the item fill their placeholders for the viewer, then the room's global placeholders.
    private string MenuText(WiredRuntimeContext viewer, IWiredConfiguredItem box, string text)
    {
        if (!text.Contains("$(", StringComparison.Ordinal)) {
            return text;
        }

        var context = viewer.Fork(viewer.Event, viewer.Depth);
        context.Triggering = viewer.Triggering;

        try {
            foreach (var output in (_room.GetGameMap()?.GetCoordinatedItems(new(box.Item.GetX, box.Item.GetY)) ?? [])
                         .OrderBy(item => item.GetZ).ThenBy(item => item.Id)
                         .Select(item => TryGet(item.Id, out var found) ? found : null).OfType<IWiredConfiguredItem>()
                         .Where(found => found.Descriptor.CanonicalName.StartsWith("wf_xtra_text_output_", StringComparison.Ordinal))
                         .OfType<IWiredContextualAddon>()) {
                output.Apply(context);
            }

            return context.Policy.FormatText(context, text);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or KeyNotFoundException) {
            return WiredTextPlaceholders.FillTriggerText(context, text);
        }
    }
}
