using System.Collections.Immutable;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Variables;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Games.Teams;

namespace Plus.HabboHotel.Items.Wired.Modern.Addons;

/// <summary>One item of a context menu as one viewer sees it; the text has its placeholders filled.</summary>
public sealed record WiredContextMenuEntry(int ItemId, string Text, bool Enabled);

/// <summary>One Context Menu Item of the room, as the click trigger's editor lists it.</summary>
public sealed record WiredContextMenuOption(uint ItemId, string ButtonId, bool UserMenu);

/// <summary>
/// A visibility or enable condition. Mode 0 exists, 1 absent, 2 matches. Targets are 0 furni, 1 user, -10 global. The user source
/// 0 reads the viewer, 11 the clicked user.
/// </summary>
public sealed record WiredContextMenuCondition(int Mode, int Target, int Comparison, bool ReferenceIsVariable, int Number, int ReferenceTarget,
    string Variable, string Reference, int UserSource, int ReferenceUserSource);

/// <summary>
/// The settings of a Context Menu Item. Text: button id TAB button text. Ints: menu type (1 user, 0 furni); visibility 1, enable 1,
/// visibility 2, enable 2, visibility 3, enable 3 (7 ints each: enabled, mode, target, comparison, reference option, number,
/// reference target); floor, wall, users, pets, bots, user scope, pet scope; then the 12 user sources. Variables: per condition its
/// variable and its reference.
/// </summary>
public sealed record WiredContextMenuRule(string ButtonId, string Text, ImmutableArray<int> Ints, ImmutableArray<string> Variables)
{
    public const string Addon = "wf_xtra_context_menu_item";
    public const string Trigger = "wf_trg_click_context_menu";
    public const int IntCount = 50;
    public const int Slots = 12;
    private const int Restrictions = 43;
    private const string InvalidId = "wiredfurni.error.context_menu.invalid_id";
    private const string InvalidText = "wiredfurni.error.context_menu.invalid_text";
    private const string InvalidPredicate = "wiredfurni.error.context_menu.invalid_predicate";
    private const string InvalidReference = "wiredfurni.params.variables.reference_value.invalid";

    public static ImmutableArray<int> Defaults { get; } =
        [1, .. Enumerable.Repeat<int[]>([0, 0, 1, 1, 0, 0, -10], 6).SelectMany(condition => condition), 1, 1, 1, 1, 1, 0, 0];

    public bool UserMenu => Ints[0] == 1;

    public static bool IsButtonId(string id) => id.Length is > 0 and <= 32 && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    /// <summary>The ints and user sources an editor save may hold; the text and the variables are checked on save.</summary>
    public static bool IsShape(ImmutableArray<int> p, ImmutableArray<int> userSources) =>
        p.Length == IntCount && p[0] is 0 or 1 && userSources.All(source => source is WiredSources.Trigger or WiredSources.ClickedUser)
        && Enumerable.Range(0, 6).Select(slot => 1 + 7 * slot).All(at => p[at] is 0 or 1 && p[at + 1] is >= 0 and <= 2 && p[at + 2] is -10 or 0 or 1
            && p[at + 3] is >= 0 and <= 5 && p[at + 4] is 0 or 1 && p[at + 6] is -10 or 0 or 1)
        && Enumerable.Range(Restrictions, 5).All(at => p[at] is 0 or 1) && p[48] is >= 0 and <= 4 && p[49] is >= 0 and <= 2;

    /// <summary>The item of an active add-on; null for an add-on without a button id.</summary>
    public static WiredContextMenuRule? Parse(WiredConfiguration config)
    {
        var (id, text) = Split(config.Text);

        return config.IntParams.Length == IntCount + Slots && config.VariableIds.Length == Slots && IsButtonId(id)
            ? new(id, text, config.IntParams, config.VariableIds) : null;
    }

    /// <summary>The localization key Habbo refuses the save with, or null.</summary>
    public static string? Refusal(WiredNativeEditorConfiguration native, IReadOnlyCollection<WiredNativeVariable> catalog)
    {
        var (id, text) = Split(native.Text);

        if (id.Length > 0 && !IsButtonId(id)) {
            return InvalidId;
        }

        if (id.Length > 0 && text.Trim().Length == 0 || text.Length > 100 || text.IndexOfAny(['\t', '\r', '\n']) >= 0) {
            return InvalidText;
        }

        if (native.OwnedIntParams.Length != IntCount || native.VariableIds.Length != Slots || native.UserSourceTypes.Length != Slots) {
            return null;
        }

        var rule = new WiredContextMenuRule(id, text, [.. native.OwnedIntParams, .. native.UserSourceTypes], native.VariableIds);
        WiredNativeVariable? Find(string variable, int target) => catalog.FirstOrDefault(found => found.Id == variable && found.Target == target);

        foreach (var condition in rule.Conditions(0).Concat(rule.Conditions(1))) {
            if (Find(condition.Variable, condition.Target) is not { RequiresExecutionContext: false } variable || condition.Mode == 2 && !variable.HasValue) {
                return InvalidPredicate;
            }

            if (condition is { Mode: 2, ReferenceIsVariable: true }
                && Find(condition.Reference, condition.ReferenceTarget) is not { RequiresExecutionContext: false, HasValue: true }) {
                return InvalidReference;
            }
        }

        return null;
    }

    public IEnumerable<WiredContextMenuCondition> Visibility => Conditions(0);

    public IEnumerable<WiredContextMenuCondition> Enable => Conditions(1);

    public bool Shows(RoomUser viewer, RoomUser unit)
    {
        if (!UserMenu) {
            return false;
        }

        if (unit.IsPet) {
            return Ints[46] == 1 && Ints[49] switch
            {
                0 => true,
                1 => unit.PetData?.OwnerId == viewer.HabboId,
                _ => unit.PetData?.OwnerId != viewer.HabboId
            };
        }

        if (unit.IsBot) {
            return Ints[47] == 1;
        }

        var self = ReferenceEquals(unit, viewer);

        return Ints[45] == 1 && Ints[48] switch
        {
            0 => true,
            1 => viewer.Team != Team.None && unit.Team == viewer.Team,
            2 => !self,
            3 => self,
            _ => unit.Team != Team.None && unit.Team != viewer.Team
        };
    }

    public bool Shows(Item furni) => !UserMenu && Ints[furni.IsWallItem ? 44 : Restrictions] == 1;

    /// <summary>Whether the condition holds. read gives a value by target, variable id and user source, or null when the holder has none.</summary>
    public static bool Holds(WiredContextMenuCondition condition, Func<int, string, int, long?> read)
    {
        var value = read(condition.Target, condition.Variable, condition.UserSource);

        return condition.Mode switch
        {
            0 => value != null,
            1 => value == null,
            _ => value is { } held && (condition.ReferenceIsVariable
                ? read(condition.ReferenceTarget, condition.Reference, condition.ReferenceUserSource) : condition.Number) is { } reference
                && condition.Comparison switch
                {
                    0 => held < reference,
                    1 => held == reference,
                    2 => held > reference,
                    3 => held <= reference,
                    4 => held != reference,
                    _ => held >= reference
                }
        };
    }

    private static (string Id, string Text) Split(string text)
    {
        var parts = text.Split('\t', 2);

        return (parts[0], parts.Length == 2 ? parts[1] : "");
    }

    // Kind 0 is visibility, 1 enable; the condition slots alternate between them.
    private IEnumerable<WiredContextMenuCondition> Conditions(int kind) => Enumerable.Range(0, 3).Select(index => 2 * index + kind)
        .Where(slot => Ints[1 + 7 * slot] == 1).Select(slot =>
        {
            var at = 1 + 7 * slot;

            return new WiredContextMenuCondition(Ints[at + 1], Ints[at + 2], Ints[at + 3], Ints[at + 4] == 1, Ints[at + 5], Ints[at + 6],
                Variables[2 * slot], Variables[2 * slot + 1], Ints[IntCount + 2 * slot], Ints[IntCount + 2 * slot + 1]);
        });
}
