using System.Collections.Immutable;
using Plus.HabboHotel.Items.Wired.Ui;

namespace Plus.HabboHotel.Items.Wired.Configuration;

/// <summary>The six Wired UI boxes. Each picks UI furni, from the pick list or the selector.</summary>
internal static partial class WiredNativeAuxiliaryEditor
{
    private static ImmutableArray<int> UiFurni => [100, 200];

    private static IEnumerable<KeyValuePair<string, Spec>> WiredUi()
    {
        // The text: the listened input names joined by TAB. The room's input list is checked on save.
        yield return new(WiredUiRules.InputTrigger, new(Sources([UiFurni], [], []), n =>
            Shape(n, 0, 1, 0, 0) ? Roles(Draft(n, [], n.Text), [("items", n.FurniSourceTypes[0])], []) : null));
        yield return new(WiredUiRules.ClosedTrigger, new(Sources([UiFurni], [], []), n =>
            Shape(n, 0, 1, 0, 0) && n.Text.Length == 0 ? Roles(Draft(n, []), [("items", n.FurniSourceTypes[0])], []) : null));

        // [same window group 0/1]; the quantifier counts the picked windows.
        foreach (var name in new[] { WiredUiRules.IsOpenCondition, WiredUiRules.NotOpenCondition }) {
            yield return new(name, new(Sources([UiFurni], [TargetUsers], [0]) with { QuantifierType = 1 }, n =>
                Shape(n, 1, 1, 1, 0) && n.Text.Length == 0 && n.OwnedIntParams[0] is 0 or 1 && n.Quantifier is null or 0 or 1
                    ? Roles(Draft(n, [n.OwnedIntParams[0], n.Quantifier ?? 0]), [("items", n.FurniSourceTypes[0])], [("users", n.UserSourceTypes[0])])
                    : null));
        }

        // [close existing window 0/1] for Open UI, [close the window group 0/1] for Close UI.
        foreach (var name in new[] { WiredUiRules.OpenAction, WiredUiRules.CloseAction }) {
            yield return new(name, new(Sources([UiFurni], [TargetUsers], [0]), n =>
                Shape(n, 1, 1, 1, 0) && n.Text.Length == 0 && n.OwnedIntParams[0] is 0 or 1
                    ? Roles(Draft(n, n.OwnedIntParams), [("items", n.FurniSourceTypes[0])], [("users", n.UserSourceTypes[0])]) : null));
        }
    }
}
