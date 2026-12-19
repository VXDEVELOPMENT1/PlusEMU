using System.Collections.Immutable;
using Plus.HabboHotel.Items.Wired.Modern.Actions;

namespace Plus.HabboHotel.Items.Wired.Configuration;

public sealed record WiredEditorSnapshot(
    uint ItemId, int SpriteId, WiredBoxDescriptor Descriptor, WiredConfiguration Configuration,
    int FurniLimit, ImmutableArray<int> BlockedItems)
{
    public WiredNativeEditorConfiguration? Native { get; init; }

    /// <summary>The room variable catalog hash for forms with variable pickers; null for forms without any.</summary>
    public int? CatalogHash { get; init; }

    /// <summary>The shared variables a reference box may point at; null for every other form.</summary>
    public ImmutableArray<Plus.HabboHotel.Items.Wired.Variables.WiredNativeSharedVariable>? SharedVariables { get; init; }

    /// <summary>Context section 7 for message editors (Show Message, bot talk); null for every other form.</summary>
    public Plus.HabboHotel.Items.Wired.Runtime.WiredTextPlaceholders? TextPlaceholders { get; init; }

    /// <summary>Context section 8 for the Variable Leaderboard add-on; null for every other form.</summary>
    public Plus.HabboHotel.Items.Wired.Leaderboard.WiredLeaderboardContext? Leaderboard { get; init; }

    /// <summary>The variable context entry of a user, furni or room variable box; null for every other form.</summary>
    public Plus.HabboHotel.Items.Wired.Variables.WiredVariableBoxContext? VariableBox { get; init; }

    /// <summary>Editor context 11 of User Clicks Context Menu: the room's Context Menu Items; null for every other form.</summary>
    public ImmutableArray<Modern.Addons.WiredContextMenuOption>? ContextMenuOptions { get; init; }

    /// <summary>Editor context 10 of UI Input: the room's input names; null for every other form.</summary>
    public ImmutableArray<string>? UiInputOptions { get; init; }

    /// <summary>The user sources the stack's trigger adds to every user slot (10 under Bot Reaches User, 11 under Click User).</summary>
    public ImmutableArray<int> TriggerContextSources { get; init; } = [];

    /// <param name="sharedVariablesVisible">False for an editor who may not set a reference up: the list of the owner's other rooms stays empty.</param>
    /// <param name="webApiKeysVisible">False for a viewer who may not modify: the Web API add-on opens without its keys.</param>
    public static WiredEditorSnapshot Capture(IWiredConfiguredItem box, bool sharedVariablesVisible = true, bool webApiKeysVisible = true)
    {
        var configuration = box.Configuration;

        if (!WiredNativeEditorProjection.TryProject(box.Item, box.Descriptor, configuration, out var native)) {
            throw new InvalidDataException("The saved settings have no supported native editor projection.");
        }

        // Pickers need the catalog hash; a failed capture sends the zero request hint, never a successful empty catalog. A reference picks
        // from the shared list only and gets no hash.
        int? hash = WiredNativeEditorProjection.Metadata(box.Descriptor.CanonicalName).VariableDefaults.Length == 0
            || box.Descriptor.CanonicalName == "wf_var_reference" ? null
            : box.Instance.GetWired().Variables.TryCaptureNativeCatalog(out var catalog) && catalog is not null ? catalog.Hash : 0;

        return new(box.Item.Id, box.Item.Definition.SpriteId, box.Descriptor, configuration,
            WiredConfigurationLimits.EditorFurniLimit, [])
        {
            Native = WiredNativeEditorProjection.HotelFrame(box.Descriptor,
                box.Descriptor.CanonicalName == "wf_xtra_var_web_api" && !webApiKeysVisible ? native with { Text = "" } : native),
            CatalogHash = hash,
            SharedVariables = box.Descriptor.CanonicalName == "wf_var_reference"
                ? sharedVariablesVisible
                    ? [.. box.Instance.GetWired().Variables.Module.ListShared().Select(Plus.HabboHotel.Items.Wired.Variables.WiredNativeSharedVariable.Project)]
                    : []
                : null,
            TextPlaceholders = Plus.HabboHotel.Items.Wired.Runtime.WiredTextPlaceholders.Applies(box.Descriptor.CanonicalName)
                ? Plus.HabboHotel.Items.Wired.Runtime.WiredTextPlaceholders.Capture(box) : null,
            Leaderboard = box.Descriptor.CanonicalName == "wf_xtra_var_leaderboard" ? box.Instance.GetWired().LeaderboardContext(box) : null,
            VariableBox = box.Instance.GetWired().VariableBoxContext(box),
            TriggerContextSources = TriggerContext(box),
            ContextMenuOptions = box.Descriptor.CanonicalName == Modern.Addons.WiredContextMenuRule.Trigger
                ? box.Instance.GetWired().ContextMenuOptions() : null,
            UiInputOptions = box.Descriptor.CanonicalName == Ui.WiredUiRules.InputTrigger ? box.Instance.GetWired().UiInputOptions() : null
        };
    }

    public static ImmutableArray<int> TriggerContext(IWiredConfiguredItem box) => WiredNativeEditorProjection.TriggerContextSources(StackBoxNames(box));

    private static IEnumerable<string> StackBoxNames(IWiredConfiguredItem box)
    {
        var room = box.Instance;
        var wired = room.GetWired();

        return room.GetGameMap()?.GetCoordinatedItems(new(box.Item.GetX, box.Item.GetY))
            .Select(item => wired.TryGet(item.Id, out var found) ? found : null).OfType<IWiredConfiguredItem>()
            .Select(found => found.Descriptor.CanonicalName) ?? [];
    }
}
