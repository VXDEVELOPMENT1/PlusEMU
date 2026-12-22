using System.Collections.Immutable;
using Plus.Communication.Packets.Outgoing.Rooms.Furni.Wired;
using Plus.HabboHotel.Items.Wired.Configuration;
using Plus.HabboHotel.Items.Wired.Runtime;
using Plus.HabboHotel.Items.Wired.Variables;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Instance;

namespace Plus.HabboHotel.Items.Wired.Cinematic;

/// <summary>
/// The cinematic effects and Play Trax Sound. A camera operation goes only to the affected users. Move,
/// follow, zoom, shake, speech, close speech, walk to furni and the Dizzy, Blind and Blur camera effects need the user's camera
/// under Wired control and skip a user without it; other operations do not. Each effect makes offers; when several effects run together,
/// a viewer gets one offer per key.
/// </summary>
internal static class WiredCinematicActions
{
    public const int StopCode = 70;
    private const int ShakeCode = 71, MoveCode = 72, FollowCode = 73, ZoomCode = 74, FxCode = 75, ControlCode = 76, DarknessCode = 79,
        CloseSpeechCode = 86;

    private static int P(WiredConfiguration config, int index) => config.IntParams.Length > index ? config.IntParams[index] : 0;

    public static bool Execute(string name, WiredRuntimeContext context, WiredConfiguration config, Func<string, Item[]> furni,
        Func<string, RoomUser[]> users, Random random)
    {
        var wired = context.Room.GetWired();
        var p = config.IntParams;

        switch (name) {
            case WiredCinematicRules.ControlCamera:
                return Offer(context, Humans(users("viewers")), ControlCode, p,
                    viewer => wired.ControlCamera(viewer, new(p[4], p[6] == 1, p[1] == 1, p[0] == 1, p[5] == 1)));
            case WiredCinematicRules.StopCamera:
                return Offer(context, Humans(users("viewers")), StopCode, p, wired.ReleaseCamera);
            case WiredCinematicRules.CameraShake:
                return Offer(context, Controlled(context, users("viewers")), ShakeCode, p);
            case WiredCinematicRules.ZoomCamera:
                return Offer(context, Controlled(context, users("viewers")), ZoomCode, p);
            case WiredCinematicRules.CameraFx:
                // Camera effects of different types do not compete.
                return Offer(context, p[0] is 2 or 3 or 9 ? Controlled(context, users("viewers")) : Humans(users("viewers")), FxCode, p, key: p[0]);
            case WiredCinematicRules.MoveCamera:
                return OfferTargets(context, users("viewers"), Objects(p[2] == 1, "target", furni, users), random, MoveCode,
                    target => [p[0], p[1], target.X, target.Y, target.Z, target.Category, target.Id]);
            case WiredCinematicRules.FollowObject:
                return OfferTargets(context, users("viewers"), Objects(p[0] == 1, "target", furni, users), random, FollowCode,
                    target => [target.Category, target.Id]);
            case WiredCinematicRules.Darkness:
                return Darkness(context, config, furni, users, random);
            case WiredCinematicRules.Speech:
                return Speech(context, config, furni, users, random);
            case WiredCinematicRules.CloseSpeech:
                return CloseSpeech(context, config, furni, users);
            case WiredCinematicRules.UserWalkToFurni:
                return WalkToFurni(context, furni("target"), users("users"), random);
            case WiredCinematicRules.PlayTraxSound:
                return PlayTrax(context, config, furni, users, random);
            default:
                throw new InvalidOperationException("Action has no executor.");
        }
    }

    private static bool Offer(WiredRuntimeContext context, RoomUser[] viewers, int code, ImmutableArray<int> values, Action<RoomUser>? apply = null,
        int key = 0)
    {
        var wired = context.Room.GetWired();

        foreach (var viewer in viewers) {
            wired.OfferCinematic(viewer, key, () =>
            {
                apply?.Invoke(viewer);
                wired.SendCinematic(context, viewer, new(code, values));
            });
        }

        return viewers.Length > 0;
    }

    private static RoomUser[] Humans(RoomUser[] users) => [.. users.Where(user => !user.IsBot)];

    /// <summary>The users under camera control. An affected user without it logs an error.</summary>
    private static RoomUser[] Controlled(WiredRuntimeContext context, RoomUser[] users)
    {
        var wired = context.Room.GetWired();
        var humans = Humans(users);
        var controlled = humans.Where(wired.IsCameraControlled).ToArray();

        if (controlled.Length < humans.Length) {
            wired.RecordError(WiredErrorKind.CameraNotControlled);
        }

        return controlled;
    }

    private static bool OfferTargets(WiredRuntimeContext context, RoomUser[] viewers, CinematicObject[] targets, Random random, int code,
        Func<CinematicObject, ImmutableArray<int>> values)
    {
        var split = Split(Controlled(context, viewers), targets, random);

        foreach (var (viewer, target) in split) {
            Offer(context, [viewer], code, values(target));
        }

        return split.Length > 0;
    }

    // Each user gets another random target while there are enough targets.
    private static (RoomUser User, T Target)[] Split<T>(RoomUser[] users, T[] targets, Random random)
    {
        random.Shuffle(targets);

        return targets.Length == 0 ? [] : [.. users.Select((user, index) => (user, targets[index % targets.Length]))];
    }

    private readonly record struct CinematicObject(int Category, int Id, int X, int Y, int Z)
    {
        public (int, int) Key => (Category, Id);
    }

    private static CinematicObject[] Objects(bool user, string role, Func<string, Item[]> furni, Func<string, RoomUser[]> users) =>
        user ? [.. users(role).Select(Of)] : [.. furni(role).Select(Of)];

    private static CinematicObject Of(RoomUser user) =>
        new(WiredCinematicRules.AvatarCategory, user.VirtualId, user.X * 1000, user.Y * 1000, (int)Math.Round(user.Z * 1000));

    private static CinematicObject Of(Item item) =>
        new(item.IsWallItem ? WiredCinematicRules.WallFurniCategory : WiredCinematicRules.FloorFurniCategory, unchecked((int)item.Id),
            item.GetX * 1000, item.GetY * 1000, (int)Math.Round(item.GetZ * 1000));

    // [action, darkness option, number, target, radius option, number, target, shape, edge, transition, spotlight is a user]. All viewers
    // get the same random spotlight.
    private static bool Darkness(WiredRuntimeContext context, WiredConfiguration config, Func<string, Item[]> furni, Func<string, RoomUser[]> users,
        Random random)
    {
        var p = config.IntParams;

        if (Amount(context, config, 0, "darkness", p[1], p[2], p[3], random) is not { } amount
            || Amount(context, config, 1, "radius", p[4], p[5], p[6], random) is not { } radius) {
            return false;
        }

        var targets = p[0] != 0 ? [] : Objects(p[10] == 1, "target", furni, users);
        var (category, id) = targets.Length == 0 ? (WiredCinematicRules.AvatarCategory, -1) : targets[random.Next(targets.Length)].Key;

        return Offer(context, Humans(users("viewers")), DarknessCode,
            [p[0], (int)Math.Clamp(amount, 0, 100), (int)Math.Clamp(radius, 1, 25), p[7], p[8], p[9], category, id]);
    }

    /// <summary>A literal, or the variable of the slot read on a random holder. Null when no holder has the variable.</summary>
    private static long? Amount(WiredRuntimeContext context, WiredConfiguration config, int slot, string role, int option, int literal, int target,
        Random random)
    {
        if (option == 0) {
            return literal;
        }

        if (config.VariableIds.Length <= slot) {
            return null;
        }

        using var queries = new WiredVariableQueries(context.Room.GetWired().Variables.Module, WiredVariableRuntimeFrames.Create(context, context.VariableFrame));

        return queries.ReadOperand((WiredVariableTarget)target, config.VariableIds[slot], config.UserSources.GetValueOrDefault(role),
            config.FurniSources.GetValueOrDefault(role), config, random);
    }

    // [speaker is a user, timeout on, timeout ms, reveal, Next on, Next ms, operator, operand option, number, target, right side, mask].
    private static bool Speech(WiredRuntimeContext context, WiredConfiguration config, Func<string, Item[]> furni, Func<string, RoomUser[]> users,
        Random random)
    {
        var wired = context.Room.GetWired();
        var p = config.IntParams;
        var change = SpeechChange(context, config, random);
        var speakers = Objects(p[0] == 1, "speaker", furni, users);
        var (timeout, next) = (p[1] == 1 ? p[2] : 0, p[4] == 1 ? p[5] : -1);
        var viewers = Controlled(context, users("viewers"));

        foreach (var viewer in viewers) {
            foreach (var speaker in speakers) {
                wired.OfferCinematic(viewer, speaker.Key, () =>
                {
                    // A card refused for the card limit uses no speech id and logs an error.
                    if (wired.OpenSpeech(viewer, speaker.Key, timeout, next, change) is not { } speechId) {
                        wired.RecordError(WiredErrorKind.CinematicSpeechLimit);

                        return;
                    }

                    wired.SendCinematic(context, viewer, new(CinematicWiredOperation.SpeechCode,
                        [speaker.Category, speaker.Id, timeout, p[3], next, speechId, p[10]], config.Text));
                });
            }
        }

        return viewers.Length * speakers.Length > 0;
    }

    // What the cards of one run change when they disappear, or null when they change nothing.
    private static CinematicSpeechChange? SpeechChange(WiredRuntimeContext context, WiredConfiguration config, Random random)
    {
        var p = config.IntParams;

        if (config.VariableIds.Length == 0 || WiredVariableAbsent.Is(config.VariableIds[0]) || P(config, 11) == 0
            || !WiredVariableArithmetic.IsSupported(P(config, 6))) {
            return null;
        }

        return new(config.VariableIds[0], p[6], () => Amount(context, config, 1, "operand", p[7], p[8], p[9], random), p[11]);
    }

    private static bool CloseSpeech(WiredRuntimeContext context, WiredConfiguration config, Func<string, Item[]> furni, Func<string, RoomUser[]> users)
    {
        var wired = context.Room.GetWired();
        var viewers = Controlled(context, users("viewers"));
        var speakers = Objects(P(config, 0) == 1, "target", furni, users);

        foreach (var viewer in viewers) {
            foreach (var speaker in speakers) {
                wired.OfferCinematic(viewer, speaker.Key, () =>
                {
                    if (wired.CloseSpeech(viewer, speaker.Key)) {
                        wired.SendCinematic(context, viewer, new(CloseSpeechCode, [speaker.Category, speaker.Id]));
                    }
                });
            }
        }

        return viewers.Length * speakers.Length > 0;
    }

    // A user whose target stands on a blocked tile does not walk.
    private static bool WalkToFurni(WiredRuntimeContext context, Item[] targets, RoomUser[] walkers, Random random)
    {
        var split = Split(Controlled(context, walkers), [.. targets.Where(item => item.IsFloorItem)], random);

        foreach (var (user, target) in split) {
            context.Room.GetWired().OfferCinematic(user, 0, () => user.MoveTo(target.GetX, target.GetY));
        }

        return split.Length > 0;
    }

    // [pack, sample option, sample number, sample target, pack source, audience].
    private static bool PlayTrax(WiredRuntimeContext context, WiredConfiguration config, Func<string, Item[]> furni, Func<string, RoomUser[]> users,
        Random random)
    {
        var p = config.IntParams;
        int[] packs = p[4] == 1 ? [.. furni("pack").Select(item => WiredCinematicRules.TraxPackOf(item.Definition.ItemName)).Where(pack => pack > 0)]
            : HasTraxPack(context.Room, p[0]) ? [p[0]] : [];

        if (packs.Length == 0) {
            if (p[4] == 0) {
                context.Room.GetWired().RecordError(WiredErrorKind.TraxPackNotInRoom);
            }

            return false;
        }

        // Only samples 1 to 9 exist; a variable with another value plays nothing.
        if (Amount(context, config, 0, "sample", p[1], p[2], p[3], random) is not { } index || index is < 1 or > 9) {
            return false;
        }

        var sample = WiredCinematicRules.TraxSampleId(packs[random.Next(packs.Length)], (int)index);
        var listeners = p[5] == 1 ? users("audience") : context.Room.GetRoomUserManager().GetRoomUsers().ToArray();

        foreach (var listener in listeners) {
            listener.GetClient()?.Send(new WiredPlayTraxSoundComposer(context.Room.Id, sample));
        }

        return listeners.Length > 0;
    }

    public static bool HasTraxPack(Room room, int pack) =>
        room.GetRoomItemHandler().GetFloor.Any(item => WiredCinematicRules.TraxPackOf(item.Definition.ItemName) == pack);
}
