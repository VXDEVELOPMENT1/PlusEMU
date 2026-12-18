using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Plus.HabboHotel.Items.Wired.Ui;

/// <summary>The window kinds of the data block. Type 4 does not exist.</summary>
public enum WiredUiWindowType : short
{
    Notification = 0,
    Warning = 1,
    Confirmation = 2,
    Keyboard = 3,
    Cutscene = 5
}

/// <summary>The answer of a UI furni save. The client shows it as <c>wired.ui.error.&lt;code&gt;</c>.</summary>
public enum WiredUiSaveResult
{
    Ok = 0,
    TypeMismatch = 1,
    TitleTooLong = 2,
    BodyTooLong = 3,
    ButtonTooLong = 4,
    GroupTooLong = 5,
    NoRights = 6,
    NotInRoom = 7,
    GroupInvalid = 10,
    KeysInvalid = 19,
    CutsceneIdInvalid = 23,
    CutsceneIdTaken = 24,
    CutsceneOptionCount = 25,
    CutsceneOptionIdInvalid = 26,
    CutsceneOptionIdTaken = 27,
    CutsceneOptionTextInvalid = 28
}

/// <summary>The result of a UI input: accepted, or rejected because the window does not take that input now.</summary>
public enum WiredUiInputResult
{
    Accepted = 0,
    Rejected = 2
}

/// <summary>
/// One player-made window: the UI furni it belongs to, its Window Group, its title and the content of its type.
/// An empty text means the client shows its default text.
/// </summary>
public sealed record WiredUiWindow(uint FurniId, string Group, string Title, WiredUiContent Content)
{
    public WiredUiWindowType Type => Content.Type;
}

/// <summary>
/// The part of a window that depends on its type. Each type has its own record, so a window cannot hold fields of another type. Stored
/// as JSON with the window type in <c>$type</c>.
/// </summary>
[JsonPolymorphic]
[JsonDerivedType(typeof(WiredUiNotification), (int)WiredUiWindowType.Notification)]
[JsonDerivedType(typeof(WiredUiWarning), (int)WiredUiWindowType.Warning)]
[JsonDerivedType(typeof(WiredUiConfirmation), (int)WiredUiWindowType.Confirmation)]
[JsonDerivedType(typeof(WiredUiKeyboard), (int)WiredUiWindowType.Keyboard)]
[JsonDerivedType(typeof(WiredUiCutscene), (int)WiredUiWindowType.Cutscene)]
public abstract record WiredUiContent
{
    private protected WiredUiContent(WiredUiWindowType type) => Type = type;

    [JsonIgnore]
    public WiredUiWindowType Type { get; }
}

public sealed record WiredUiNotification(string Body, string Primary) : WiredUiContent(WiredUiWindowType.Notification);

/// <summary>A warning has a second button only when <see cref="Secondary"/> is not null.</summary>
public sealed record WiredUiWarning(string Body, string Primary, string? Secondary) : WiredUiContent(WiredUiWindowType.Warning);

public sealed record WiredUiConfirmation(string Body, string Primary, string Secondary) : WiredUiContent(WiredUiWindowType.Confirmation);

/// <summary>The selected key codes in the order the editor sent them.</summary>
public sealed record WiredUiKeyboard(ImmutableArray<int> Keys, bool BindWasd, bool Repeat) : WiredUiContent(WiredUiWindowType.Keyboard);

/// <summary>The options in the order the editor sent them. An option with an empty id is named by its 1-based position.</summary>
public sealed record WiredUiCutscene(string Id, ImmutableArray<WiredUiCutsceneOption> Options) : WiredUiContent(WiredUiWindowType.Cutscene);

public readonly record struct WiredUiCutsceneOption(string Id, string Text);
