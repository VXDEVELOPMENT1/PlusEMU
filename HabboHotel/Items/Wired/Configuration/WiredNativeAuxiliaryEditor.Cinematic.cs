using System.Collections.Immutable;
using Plus.HabboHotel.Items.Wired.Cinematic;

namespace Plus.HabboHotel.Items.Wired.Configuration;

/// <summary>
/// The cinematic boxes, the user effect boxes and Play Trax Sound. User selection 0 is the affected users of a camera box. A merged
/// furni-or-user picker takes one furni slot and one user slot, and a value-or-variable stores its target as the scalar target.
/// </summary>
internal static partial class WiredNativeAuxiliaryEditor
{
    private static bool Flag(int value) => value is 0 or 1;

    private static bool Flags(ImmutableArray<int> p, params int[] indexes) => indexes.All(index => Flag(p[index]));

    private static Spec Viewers(ImmutableArray<int> defaults, Func<ImmutableArray<int>, bool> valid) =>
        new(Sources([], [TargetUsers], defaults), n => Shape(n, defaults.Length, 0, 1, 0) && n.Text.Length == 0 && valid(n.OwnedIntParams)
            ? Roles(Draft(n, n.OwnedIntParams), [], [("viewers", n.UserSourceTypes[0])]) : null);

    // The boxes with a variable picker also offer the furni snapshot source.
    private static readonly ImmutableArray<int> VariableFurni = [0, 100, 101, 200, 201];

    // A camera target, a speaker or a spotlight: [furni 0, user 1], with the affected users in user slot 0. A wall furni may be the
    // object of all but Move Camera.
    private static Spec ViewersAndObject(ImmutableArray<int> defaults, bool wall, Func<ImmutableArray<int>, bool> valid) =>
        new(Sources([TargetFurni], [TargetUsers, TargetUsers], defaults) with { FurniDefaults = [WiredSources.Selected], AllowWall = wall }, n =>
            Shape(n, defaults.Length, 1, 2, 0) && n.Text.Length == 0 && valid(n.OwnedIntParams)
                ? Roles(Draft(n, n.OwnedIntParams), [("target", n.FurniSourceTypes[0])],
                    [("viewers", n.UserSourceTypes[0]), ("target", n.UserSourceTypes[1])])
                : null);

    private static bool FxDuration(int type, int duration) => duration == 0 ? WiredCinematicRules.FxCanStay(type) : In(duration, 1000, 60000);

    private static bool SpeechText(string text) => text.Length <= WiredNativeEditorProjection.ShowMessageMaxCharacters && text.Count(c => c == '\n') < 8;

    private static IEnumerable<KeyValuePair<string, Spec>> CinematicBoxes()
    {
        // [allow walking, chat bar, allow zoom, zoom x100, zoom ms, furni use, allow skip, keep speech, click users, click furni].
        yield return new(WiredCinematicRules.ControlCamera, Viewers([0, 0, 0, 200, 800, 0, 1, 0, 0, 0], p =>
            Flags(p, 0, 1, 2, 5, 6, 7, 8, 9) && In(p[3], 50, 1600) && In(p[4], 0, 20000) && (p[1] == 0 || p[7] == 1)));
        // [zoom back ms, stop the effects that need no control].
        yield return new(WiredCinematicRules.StopCamera, Viewers([800, 1], p => In(p[0], 0, 20000) && Flag(p[1])));
        // [duration ms, strength px].
        yield return new(WiredCinematicRules.CameraShake, Viewers([1000, 8], p => In(p[0], 0, 60000) && In(p[1], 1, 20)));
        // [duration ms, zoom x100].
        yield return new(WiredCinematicRules.ZoomCamera, Viewers([800, 200], p => In(p[0], 0, 20000) && In(p[1], 50, 1600)));
        // [type, duration ms (0 stays active), strength, shake]. There is no type 7.
        yield return new(WiredCinematicRules.CameraFx, Viewers([0, 1000, 50, 0], p =>
            p[0] is >= 0 and <= 9 and not 7 && FxDuration(p[0], p[1]) && In(p[2], 0, 100) && Flag(p[3])));
        // [duration ms, easing (0 linear, 1 to 4), target is a user].
        yield return new(WiredCinematicRules.MoveCamera, ViewersAndObject([800, 1, 0], false, p =>
            In(p[0], 100, 20000) && In(p[1], 0, 4) && Flag(p[2])));
        // [target is a user].
        yield return new(WiredCinematicRules.FollowObject, ViewersAndObject([0], true, p => Flag(p[0])));
        // [speaker is a user].
        yield return new(WiredCinematicRules.CloseSpeech, ViewersAndObject([1], true, p => Flag(p[0])));

        // [action, darkness option, number, target, radius option, number, target, shape, edge, transition, spotlight is a user];
        // merged pickers [furni 0, user 1] darkness holder, [furni 1, user 2] radius holder, [furni 2, user 3] spotlight.
        yield return new(WiredCinematicRules.Darkness, new(Sources([VariableFurni, VariableFurni, VariableFurni],
            [TargetUsers, TargetUsers, TargetUsers, TargetUsers], [0, 0, 90, -20, 0, 6, -20, 3, 2, 0, 1], 2) with
        {
            FurniDefaults = [0, 0, 100],
            AllowWall = true
        }, n =>
        {
            var p = n.OwnedIntParams;

            return Shape(n, 11, 3, 4, 2) && n.Text.Length == 0 && Flag(p[0]) && ValueOrVariable(p[1], p[3]) && (p[1] == 1 || In(p[2], 0, 100))
                && ValueOrVariable(p[4], p[6]) && (p[4] == 1 || In(p[5], 1, 25)) && In(p[7], 0, 3) && In(p[8], 0, 2) && Flags(p, 9, 10)
                && TryTarget(p[3], out var darkness) && TryTarget(p[6], out var radius)
                ? Roles(Draft(n, [p[0], p[1], p[2], darkness, p[4], p[5], radius, p[7], p[8], p[9], p[10]]),
                    [("darkness", n.FurniSourceTypes[0]), ("radius", n.FurniSourceTypes[1]), ("target", n.FurniSourceTypes[2])],
                    [("viewers", n.UserSourceTypes[0]), ("darkness", n.UserSourceTypes[1]), ("radius", n.UserSourceTypes[2]),
                        ("target", n.UserSourceTypes[3])])
                : null;
        }));

        // [speaker is a user, timeout on, timeout ms, reveal, Next on, Next ms, operator, operand option, number, target, right side,
        // completion mask]; the text; variables [user variable to change, operand variable]. Merged pickers [furni 0, user 1] speakers
        // and [furni 1, user 2] operand holder; user slot 0 is the affected users.
        yield return new(WiredCinematicRules.Speech, new(Sources([VariableFurni, VariableFurni], [TargetUsers, TargetUsers, TargetUsers],
            [1, 0, 3000, 1, 1, 1000, 1, 0, 1, 1, 0, 3], 2) with
        {
            FurniDefaults = [WiredSources.Selected, WiredSources.Trigger],
            AllowWall = true
        }, n =>
        {
            var p = n.OwnedIntParams;

            return Shape(n, 12, 2, 3, 2) && SpeechText(n.Text) && Flags(p, 0, 1, 3, 4, 10) && In(p[2], 1000, 60000) && In(p[5], 0, 60000)
                && Wired.Variables.WiredVariableArithmetic.IsSupported(p[6]) && ValueOrVariable(p[7], p[9]) && In(p[11], 0, 31) && TryTarget(p[9], out var operand)
                ? Roles(Draft(n, [p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8], operand, p[10], p[11]], n.Text),
                    [("speaker", n.FurniSourceTypes[0]), ("operand", n.FurniSourceTypes[1])],
                    [("viewers", n.UserSourceTypes[0]), ("speaker", n.UserSourceTypes[1]), ("operand", n.UserSourceTypes[2])])
                : null;
        }));

        // No fields: the target furni and the moving users.
        yield return new(WiredCinematicRules.UserWalkToFurni, new(Sources([TargetFurni], [TargetUsers], []) with { FurniDefaults = [WiredSources.Selected] },
            n => Shape(n, 0, 1, 1, 0) && n.Text.Length == 0
                ? Roles(Draft(n, []), [("target", n.FurniSourceTypes[0])], [("users", n.UserSourceTypes[0])]) : null));

        // [pack, sample option, sample number, sample target, pack source (0 the pack, 1 the picked Trax furni), audience (0 all, 1 chosen)];
        // furni slot 0 is the Trax furni, user slot 0 the audience and merged [furni 1, user 1] the sample holder.
        yield return new(WiredCinematicRules.PlayTraxSound, new(Sources([VariableFurni, VariableFurni], [TargetUsers, TargetUsers],
            [80, 0, 1, -20, 0, 0], 1) with
        { FurniDefaults = [WiredSources.Selected, WiredSources.Trigger] }, n =>
        {
            var p = n.OwnedIntParams;

            return Shape(n, 6, 2, 2, 1) && n.Text.Length == 0 && ValueOrVariable(p[1], p[3]) && Flags(p, 4, 5) && TryTarget(p[3], out var sample)
                ? Roles(Draft(n, [p[0], p[1], p[2], sample, p[4], p[5]]), [("pack", n.FurniSourceTypes[0]), ("sample", n.FurniSourceTypes[1])],
                    [("audience", n.UserSourceTypes[0]), ("sample", n.UserSourceTypes[1])])
                : null;
        }));

        // No fields; the quantifier counts the users. Habbo stores quantifier 2 as well and inverts the negative box's labels.
        foreach (var name in new[] { WiredCinematicRules.CameraControlled, WiredCinematicRules.NoCameraControl }) {
            yield return new(name, new(Sources([], [TargetUsers], []) with { QuantifierType = 2, Invert = name == WiredCinematicRules.NoCameraControl }, n =>
                Shape(n, 0, 0, 1, 0) && n.Text.Length == 0 && n.Quantifier is null or (>= 0 and <= 2)
                    ? Roles(Draft(n, [n.Quantifier ?? 0]), [], [("users", n.UserSourceTypes[0])]) : null));
        }

        yield return new(WiredCinematicRules.SkipCameraTrigger, new(Sources([], [], []), n =>
            Shape(n, 0, 0, 0, 0) && n.Text.Length == 0 ? Draft(n, []) : null));
    }
}
