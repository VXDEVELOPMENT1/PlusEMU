using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Immutable;

namespace Plus.HabboHotel.Items.Wired.Ui;

/// <summary>The fixed rules of Wired UI: the UI furni, the save checks, the input names and the limits we chose.</summary>
public static class WiredUiRules
{
    public const string InputTrigger = "wf_trg_ui_input";
    public const string ClosedTrigger = "wf_trg_ui_closed";
    public const string IsOpenCondition = "wf_cnd_ui_is_open";
    public const string NotOpenCondition = "wf_cnd_ui_not_open";
    public const string OpenAction = "wf_act_open_ui";
    public const string CloseAction = "wf_act_close_ui";
    public const string RequireUiFurniture = "wiredfurni.error.require_ui_furniture";
    public const string InputsInvalid = "wiredfurni.error.ui.inputs_invalid";

    public const int MaxTitle = 80;
    public const int MaxBody = 2000;
    public const int MaxButton = 40;
    public const int MaxGroup = 64;
    public const int MaxKeyEntries = 41;
    public const int MaxTriggerInputs = 10;
    public const int MaxCutsceneId = 40;
    public const int MaxCutsceneOptions = 20;
    public const int MaxCutsceneOptionText = 120;
    /// <summary>The error report id a cutscene save with more than <see cref="MaxCutsceneOptions"/> options gets instead of a result.</summary>
    public const int TooManyCutsceneOptionsReport = 3134;

    // Our safety cap for keyboard inputs: a held key repeats about 10 times a second, so more than this in one second is dropped without a reply.
    public const int InputsPerSecond = 20;

    public static readonly ImmutableArray<string> UiBoxes = [InputTrigger, ClosedTrigger, IsOpenCondition, NotOpenCondition, OpenAction, CloseAction];

    private static readonly FrozenDictionary<string, WiredUiWindowType> Furni = new Dictionary<string, WiredUiWindowType>
    {
        ["wf_ui_notification"] = WiredUiWindowType.Notification,
        ["wf_ui_warning"] = WiredUiWindowType.Warning,
        ["wf_ui_confirmation"] = WiredUiWindowType.Confirmation,
        ["wf_ui_keyboard"] = WiredUiWindowType.Keyboard,
        ["wf_ui_cutscene_options"] = WiredUiWindowType.Cutscene
    }.ToFrozenDictionary(StringComparer.Ordinal);

    // The 41 keys the keyboard editor offers: 0-9, A-Z without T (it focuses the chat), Enter, Space and the arrows.
    private static readonly FrozenDictionary<int, string> KeyNames = new Dictionary<int, string>
    {
        [13] = "key_enter",
        [32] = "key_space",
        [37] = "key_left",
        [38] = "key_up",
        [39] = "key_right",
        [40] = "key_down"
    }.Concat(Enumerable.Range('0', 10).Select(code => KeyValuePair.Create(code, "key_" + (char)code)))
        .Concat(Enumerable.Range('A', 26).Where(code => code != 'T').Select(code => KeyValuePair.Create(code, "key_" + char.ToLowerInvariant((char)code))))
        .ToFrozenDictionary();

    // With Bind WASD on, these keys send the arrows, so they are no inputs of their own.
    private static readonly FrozenSet<int> Wasd = FrozenSet.Create<int>('W', 'A', 'S', 'D');

    private static readonly ImmutableArray<int> DefaultKeys = [37, 38, 39, 40, 32];

    private static readonly string[] OneButtonInputs = ["close", "primary"];
    private static readonly string[] TwoButtonInputs = ["close", "primary", "secondary"];

    // Window Group and cutscene ids: lower case letters, digits and underscores.
    private static readonly SearchValues<char> NameChars = SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789_");

    public static bool IsUiFurni(Item item) => item.Definition?.InteractionType == InteractionType.WiredUi && TypeOf(item.Definition.ItemName) != null;

    public static WiredUiWindowType? TypeOf(string classname) => Furni.TryGetValue(classname, out var type) ? type : null;

    public static WiredUiWindow? DefaultWindow(uint furniId, string classname) => TypeOf(classname) switch
    {
        WiredUiWindowType.Notification => new(furniId, "", "", new WiredUiNotification("", "")),
        WiredUiWindowType.Warning => new(furniId, "", "", new WiredUiWarning("", "", null)),
        WiredUiWindowType.Confirmation => new(furniId, "", "", new WiredUiConfirmation("", "", "")),
        WiredUiWindowType.Keyboard => new(furniId, "", "", new WiredUiKeyboard(DefaultKeys, true, true)),
        WiredUiWindowType.Cutscene => new(furniId, "", "", new WiredUiCutscene("", [])),
        _ => null
    };

    /// <summary>The answer before the block is read: rights come first, then the furni must be a UI furni of the room.</summary>
    public static WiredUiSaveResult? Admission(bool canModify, bool uiFurniInRoom) =>
        !canModify ? WiredUiSaveResult.NoRights : !uiFurniInRoom ? WiredUiSaveResult.NotInRoom : null;

    /// <summary>
    /// The answer to a save read in the furni's own layout. The checks run in this order: type, title, body, buttons, group length,
    /// group characters, keys, then the cutscene checks in the order of their codes. <paramref name="takenCutsceneIds"/> are the
    /// identifiers of the other cutscene windows in the room.
    /// </summary>
    public static WiredUiSaveResult Check(WiredUiWindowType furniType, short sentType, WiredUiWindow window, IReadOnlyCollection<string>? takenCutsceneIds = null)
    {
        if (sentType != (short)furniType) {
            return WiredUiSaveResult.TypeMismatch;
        }

        if (window.Title.Length > MaxTitle) {
            return WiredUiSaveResult.TitleTooLong;
        }

        if (Body(window.Content) is { Length: > MaxBody }) {
            return WiredUiSaveResult.BodyTooLong;
        }

        if (Buttons(window.Content).Any(button => button.Length > MaxButton)) {
            return WiredUiSaveResult.ButtonTooLong;
        }

        var group = window.Group;

        if (group.Length > MaxGroup) {
            return WiredUiSaveResult.GroupTooLong;
        }

        if (!IsName(group)) {
            return WiredUiSaveResult.GroupInvalid;
        }

        return window.Content switch
        {
            WiredUiKeyboard keyboard when keyboard.Keys.IsEmpty || keyboard.Keys.Distinct().Count() != keyboard.Keys.Length
                || keyboard.Keys.Any(key => !KeyNames.ContainsKey(key)) => WiredUiSaveResult.KeysInvalid,
            WiredUiCutscene cutscene => CheckCutscene(cutscene, takenCutsceneIds ?? []),
            _ => WiredUiSaveResult.Ok
        };
    }

    private static WiredUiSaveResult CheckCutscene(WiredUiCutscene cutscene, IReadOnlyCollection<string> takenIds)
    {
        if (cutscene.Id.Length is 0 or > MaxCutsceneId || !IsName(cutscene.Id)) {
            return WiredUiSaveResult.CutsceneIdInvalid;
        }

        if (takenIds.Contains(cutscene.Id)) {
            return WiredUiSaveResult.CutsceneIdTaken;
        }

        if (cutscene.Options.Length is 0 or > MaxCutsceneOptions) {
            return WiredUiSaveResult.CutsceneOptionCount;
        }

        if (cutscene.Options.Any(option => option.Id.Length > MaxCutsceneId || !IsName(option.Id))) {
            return WiredUiSaveResult.CutsceneOptionIdInvalid;
        }

        if (OptionNames(cutscene).Distinct(StringComparer.Ordinal).Count() != cutscene.Options.Length) {
            return WiredUiSaveResult.CutsceneOptionIdTaken;
        }

        return cutscene.Options.Any(option => option.Text.Length is 0 or > MaxCutsceneOptionText || option.Text.Contains('\n') || option.Text.Contains('\r'))
            ? WiredUiSaveResult.CutsceneOptionTextInvalid : WiredUiSaveResult.Ok;
    }

    private static bool IsName(string text) => !text.AsSpan().ContainsAnyExcept(NameChars);

    // An option with an empty id answers to its 1-based position.
    private static IEnumerable<string> OptionNames(WiredUiCutscene cutscene) =>
        cutscene.Options.Select((option, index) => option.Id.Length == 0 ? (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : option.Id);

    /// <summary>The window as it is stored: its texts through the word filter, its group never filtered.</summary>
    public static WiredUiWindow Stored(WiredUiWindow window, Func<string, string> filter) => window with
    {
        Title = filter(window.Title),
        Content = window.Content switch
        {
            WiredUiNotification notification => new WiredUiNotification(filter(notification.Body), filter(notification.Primary)),
            WiredUiWarning warning => new WiredUiWarning(filter(warning.Body), filter(warning.Primary), warning.Secondary is { } secondary ? filter(secondary) : null),
            WiredUiConfirmation confirmation => new WiredUiConfirmation(filter(confirmation.Body), filter(confirmation.Primary), filter(confirmation.Secondary)),
            WiredUiCutscene cutscene => cutscene with { Options = [.. cutscene.Options.Select(option => option with { Text = filter(option.Text) })] },
            var other => other
        }
    };

    /// <summary>Every window but the keyboard closes on a valid input.</summary>
    public static bool ClosesOnInput(WiredUiWindow window) => window.Type != WiredUiWindowType.Keyboard;

    /// <summary>A cutscene without options has nothing to answer, so Open UI does not show it.</summary>
    public static bool CanShow(WiredUiWindow window) => window.Content is not WiredUiCutscene { Options.IsEmpty: true };

    public static string? CutsceneId(WiredUiWindow window) => window.Content is WiredUiCutscene cutscene ? cutscene.Id : null;

    /// <summary>The short input names a window takes, as the client sends them. A keyboard and a cutscene have no <c>close</c>.</summary>
    public static IEnumerable<string> Inputs(WiredUiWindow window) => window.Content switch
    {
        WiredUiNotification or WiredUiWarning { Secondary: null } => OneButtonInputs,
        WiredUiWarning or WiredUiConfirmation => TwoButtonInputs,
        WiredUiKeyboard keyboard => keyboard.Keys.Where(key => !(keyboard.BindWasd && Wasd.Contains(key)))
            .Select(key => KeyNames.GetValueOrDefault(key)).OfType<string>(),
        WiredUiCutscene cutscene => OptionNames(cutscene),
        _ => []
    };

    public static bool Accepts(WiredUiWindow window, string input) => Inputs(window).Contains(input, StringComparer.Ordinal);

    /// <summary>The full input name a UI Input trigger lists: the window type's prefix, a dot and the short name.</summary>
    public static string FullName(WiredUiWindow window, string input) => window.Content switch
    {
        WiredUiNotification => "notification.",
        WiredUiWarning => "warning.",
        WiredUiConfirmation => "confirmation.",
        WiredUiKeyboard => "keyboard.",
        WiredUiCutscene cutscene => "cutscene." + cutscene.Id + ".",
        _ => ""
    } + input;

    /// <summary>The room's input list: every input of every UI furni in the room, once each, sorted A-Z.</summary>
    public static ImmutableArray<string> RoomInputs(IEnumerable<WiredUiWindow> windows) =>
        [.. windows.SelectMany(window => Inputs(window).Select(input => FullName(window, input))).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>The UI Input trigger takes 1 to 10 different names joined by TAB, each one in the room's input list.</summary>
    public static bool ValidTriggerInputs(string text, IReadOnlyCollection<string> roomInputs)
    {
        var names = TriggerInputs(text);

        return names.Length is > 0 and <= MaxTriggerInputs && names.Distinct(StringComparer.Ordinal).Count() == names.Length
            && names.All(name => roomInputs.Contains(name));
    }

    public static string[] TriggerInputs(string text) => text.Split('\t');

    /// <summary>Whether a UI Input trigger text lists <paramref name="input"/>.</summary>
    public static bool Lists(string triggerText, string input)
    {
        var text = triggerText.AsSpan();

        foreach (var name in text.Split('\t')) {
            if (text[name].SequenceEqual(input)) {
                return true;
            }
        }

        return false;
    }

    // The listened inputs are the union of the names of every UI Input trigger in the room.
    public static ImmutableArray<string> ListenedInputs(IEnumerable<string> triggerTexts) =>
        [.. triggerTexts.SelectMany(TriggerInputs).Where(name => name.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    private static string? Body(WiredUiContent content) => content switch
    {
        WiredUiNotification notification => notification.Body,
        WiredUiWarning warning => warning.Body,
        WiredUiConfirmation confirmation => confirmation.Body,
        _ => null
    };

    private static IEnumerable<string> Buttons(WiredUiContent content) => content switch
    {
        WiredUiNotification notification => [notification.Primary],
        WiredUiWarning warning => warning.Secondary is { } secondary ? [warning.Primary, secondary] : [warning.Primary],
        WiredUiConfirmation confirmation => [confirmation.Primary, confirmation.Secondary],
        _ => []
    };
}
