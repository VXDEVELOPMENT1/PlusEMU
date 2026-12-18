namespace Plus.HabboHotel.Items.Wired.Ui;

public enum WiredUiStepKind
{
    Show,
    Close,
    Input,
    Result,
    Closed
}

/// <summary>
/// One thing to do for one user, in order: send <see cref="WiredUiStepKind.Show"/>, <see cref="WiredUiStepKind.Close"/> or
/// <see cref="WiredUiStepKind.Result"/>, or fire the UI Input or UI Closed triggers.
/// </summary>
public readonly record struct WiredUiStep(WiredUiStepKind Kind, uint FurniId, WiredUiWindow? Window = null, string Input = "", int RequestId = 0,
    WiredUiInputResult Result = WiredUiInputResult.Accepted);

/// <summary>
/// The Wired UI state of one room: the saved window of each UI furni the room has seen, and the windows each user has open. A user keeps
/// a copy of each open window, so it keeps working after its furni is picked up. The methods decide what to send and which triggers to
/// fire; the caller sends and fires.
/// </summary>
public sealed class WiredUiRoom
{
    private readonly Dictionary<uint, WiredUiWindow> _windows = [];
    private readonly Dictionary<int, List<WiredUiWindow>> _open = [];
    private readonly Dictionary<int, (long Start, int Count)> _inputs = [];
    private readonly HashSet<uint> _pickedUp = [];

    public WiredUiWindow? Window(uint furniId) => _windows.GetValueOrDefault(furniId);

    /// <summary>Reads the furni's window from the store, or its default window when it has none or a stored one of another type.</summary>
    public WiredUiWindow? Load(Item item, IWiredUiWindowStore store)
    {
        var type = WiredUiRules.TypeOf(item.Definition.ItemName);
        var window = store.Load(item.Id) is { } stored && stored.Type == type ? stored : WiredUiRules.DefaultWindow(item.Id, item.Definition.ItemName);

        if (window != null) {
            Remember(window);
        }

        return window;
    }

    public void Remember(WiredUiWindow window)
    {
        _windows[window.FurniId] = window;
        _pickedUp.Remove(window.FurniId);
    }

    /// <summary>The furni left the room: its window is forgotten once no user has it open.</summary>
    public void PickedUp(uint furniId)
    {
        _pickedUp.Add(furniId);
        Release(furniId);
    }

    /// <summary>
    /// Open UI for one user. A window already open stays as it is, and an open window of the same group blocks the new one; with
    /// "Close existing window" on, that window closes first. One Open UI shows at most one window of a group.
    /// </summary>
    public List<WiredUiStep> Open(int user, IEnumerable<WiredUiWindow> windows, bool closeExisting)
    {
        var steps = new List<WiredUiStep>();
        var open = OpenWindows(user);
        var shownGroups = new HashSet<string>(StringComparer.Ordinal);

        foreach (var window in windows) {
            if (!WiredUiRules.CanShow(window) || window.Group.Length > 0 && shownGroups.Contains(window.Group)) {
                continue;
            }

            var blocking = open.Where(other => other.FurniId == window.FurniId || window.Group.Length > 0 && other.Group == window.Group).ToList();

            if (blocking.Count > 0 && !closeExisting) {
                continue;
            }

            foreach (var other in blocking) {
                CloseWindow(steps, open, other);
            }

            steps.Add(new(WiredUiStepKind.Show, window.FurniId, window));
            open.Add(window);

            if (window.Group.Length > 0) {
                shownGroups.Add(window.Group);
            }
        }

        return steps;
    }

    /// <summary>Close UI for one user. With the group option, an open window of a picked window's group closes too, even when the picked one is not open.</summary>
    public List<WiredUiStep> Close(int user, IEnumerable<uint> furniIds, bool sameGroup)
    {
        var steps = new List<WiredUiStep>();
        var open = OpenWindows(user);

        foreach (var furniId in furniIds) {
            var group = sameGroup ? GroupOf(open, furniId) : "";

            foreach (var window in open.Where(window => window.FurniId == furniId || group.Length > 0 && window.Group == group).ToList()) {
                CloseWindow(steps, open, window);
            }
        }

        return steps;
    }

    /// <summary>
    /// An input of a user. A valid button or option closes the window, then fires UI Input, answers 0 and fires UI Closed. A valid key
    /// fires UI Input and answers 0, and the keyboard stays open. Any other input only answers 2. The rate cap counts the inputs of
    /// keyboards and of windows that are not open, and those over it get no answer. A window that closes on input takes one valid input
    /// per show, so its inputs are always answered.
    /// </summary>
    public List<WiredUiStep> Input(int user, uint furniId, int requestId, string input, long now)
    {
        var open = OpenWindows(user);
        var window = open.Find(candidate => candidate.FurniId == furniId);

        if ((window == null || !WiredUiRules.ClosesOnInput(window)) && !Admit(user, now)) {
            return [];
        }

        if (window == null || !WiredUiRules.Accepts(window, input)) {
            return [new(WiredUiStepKind.Result, furniId, Input: input, RequestId: requestId, Result: WiredUiInputResult.Rejected)];
        }

        var steps = new List<WiredUiStep>();
        var closes = WiredUiRules.ClosesOnInput(window);

        if (closes) {
            steps.Add(new(WiredUiStepKind.Close, furniId));
            open.Remove(window);
            Release(furniId);
        }

        steps.Add(new(WiredUiStepKind.Input, furniId, Input: WiredUiRules.FullName(window, input)));
        steps.Add(new(WiredUiStepKind.Result, furniId, Input: input, RequestId: requestId));

        if (closes) {
            steps.Add(new(WiredUiStepKind.Closed, furniId));
        }

        return steps;
    }

    // The client never sends a close of its own; one that comes is taken as the user closing the window, with no input answer.
    public List<WiredUiStep> UserClosed(int user, uint furniId)
    {
        var steps = new List<WiredUiStep>();
        var open = OpenWindows(user);

        if (open.Find(window => window.FurniId == furniId) is { } window) {
            CloseWindow(steps, open, window);
        }

        return steps;
    }

    /// <summary>The user left the room: the windows are dropped without packets or triggers.</summary>
    public void Leave(int user)
    {
        _inputs.Remove(user);

        if (_open.Remove(user, out var open)) {
            foreach (var window in open) {
                Release(window.FurniId);
            }
        }
    }

    /// <summary>Whether the user has the furni's window open, or with <paramref name="sameGroup"/> any window of its non-empty group.</summary>
    public bool IsOpen(int user, uint furniId, bool sameGroup)
    {
        if (!_open.TryGetValue(user, out var open)) {
            return false;
        }

        var group = sameGroup ? GroupOf(open, furniId) : "";

        return open.Exists(window => window.FurniId == furniId || group.Length > 0 && window.Group == group);
    }

    private List<WiredUiWindow> OpenWindows(int user)
    {
        if (!_open.TryGetValue(user, out var open)) {
            _open[user] = open = [];
        }

        return open;
    }

    private string GroupOf(List<WiredUiWindow> open, uint furniId) =>
        (open.Find(window => window.FurniId == furniId) ?? Window(furniId))?.Group ?? "";

    private void CloseWindow(List<WiredUiStep> steps, List<WiredUiWindow> open, WiredUiWindow window)
    {
        open.Remove(window);
        Release(window.FurniId);
        steps.Add(new(WiredUiStepKind.Close, window.FurniId));
        steps.Add(new(WiredUiStepKind.Closed, window.FurniId));
    }

    private void Release(uint furniId)
    {
        if (_pickedUp.Contains(furniId) && !_open.Values.Any(open => open.Exists(window => window.FurniId == furniId))) {
            _pickedUp.Remove(furniId);
            _windows.Remove(furniId);
        }
    }

    private bool Admit(int user, long now)
    {
        var (start, count) = _inputs.TryGetValue(user, out var counted) && now - counted.Start < 1000 ? counted : (now, 0);

        if (count >= WiredUiRules.InputsPerSecond) {
            return false;
        }

        _inputs[user] = (start, count + 1);

        return true;
    }
}
