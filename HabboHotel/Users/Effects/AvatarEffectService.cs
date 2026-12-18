using System.Collections.Immutable;
using Plus.Communication.Packets.Outgoing.Inventory.AvatarEffect;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Rooms.PathFinding;

namespace Plus.HabboHotel.Users.Effects;

// Prepared scalars for the outgoing effect packets; composers only write these values.
public sealed record AvatarEffectActivation(int SpriteId, int Duration, bool Permanent = false);

public sealed record AvatarEffectExpiry(int SpriteId);

public sealed record AvatarEffectEntry(int SpriteId, int Duration, int Quantity, bool Activated, int RemainingSeconds, bool Permanent = false);

public interface IAvatarEffectService
{
    // Looks up, checks and activates against one captured instant; the activation persists before the packet is sent.
    void Activate(GameClient session, int effectId);

    // A negative id or 0 takes the effect off; any other id must be an owned, active effect. Outside a room the choice is kept for the next room entry.
    void Select(GameClient session, int effectId);

    // The full effects list at one captured instant, with remaining time measured against that instant.
    ImmutableArray<AvatarEffectEntry> Capture(Habbo habbo);

    // Adds one of the effect to the effects list, as a purchase does. False when the effects of the player are not loaded.
    bool Give(GameClient session, int effectId, int seconds);
}

public sealed class AvatarEffectService(TimeProvider time, IAvatarEffectStore? store = null, Plus.Database.IDatabase? database = null) : IAvatarEffectService
{
    public void Activate(GameClient session, int effectId)
    {
        var habbo = session.GetHabbo();
        var now = time.GetUtcNow();

        if (habbo.Effects is not { } effects || effects.GetEffectNullableAt(effectId, now, false, true) is not { } effect || effects.HasEffectAt(effectId, now, true)) {
            return;
        }

        effect.Activate(now);
        session.Send(new AvatarEffectActivatedComposer(new AvatarEffectActivation(effect.SpriteId, WireDuration(effect), effect.IsPermanent)));
    }

    public bool Give(GameClient session, int effectId, int seconds)
    {
        var habbo = session.GetHabbo();

        if (habbo.Effects is not { } effects || store == null || database == null) {
            return false;
        }

        lock (habbo.WalletSync) {
            // After the logout save nothing may change the session any more.
            if (habbo.WalletClosed) {
                return false;
            }

            var owned = effects.GetEffectNullable(effectId);
            AvatarEffect? created = null;

            using (var connection = database.Connection()) {
                connection.Open();
                using var transaction = connection.BeginTransaction();

                if (owned != null) {
                    store.AddQuantity(connection, transaction, owned.Id);
                }
                else {
                    created = store.Create(connection, transaction, habbo.Id, effectId, seconds);
                }

                transaction.Commit();
            }

            if (created != null) {
                effects.TryAdd(created);
            }
            else {
                owned!.Quantity++;
            }

            session.Send(new AvatarEffectAddedComposer(effectId, WireDuration(created ?? owned!)));
        }

        return true;
    }

    public void Select(GameClient session, int effectId)
    {
        var selected = effectId < 0 ? 0 : effectId;
        var habbo = session.GetHabbo();

        if (habbo.Effects is not { } effects || selected != 0 && !effects.HasEffectAt(selected, time.GetUtcNow(), true)) {
            return;
        }

        if (habbo.CurrentRoom?.GetRoomUserManager().GetRoomUserByHabbo(habbo.Id) is { } user) {
            if (selected == 0 && EffectFurni.HoldsEffect(user)) {
                return;
            }

            user.ApplyEffect(selected);
            user.RoomEffect = selected;
        }
        else {
            // The room entry puts the kept effect on.
            effects.CurrentEffect = selected;
        }
    }

    public ImmutableArray<AvatarEffectEntry> Capture(Habbo habbo)
    {
        if (habbo.Effects is not { } effects) {
            return [];
        }

        var now = time.GetUtcNow();

        return effects.GetAllEffects
            .Select(effect => new AvatarEffectEntry(effect.SpriteId, WireDuration(effect), effect.Activated ? effect.Quantity - 1 : effect.Quantity,
                effect.Activated, !effect.Activated ? -1 : effect.IsPermanent ? int.MaxValue : ToWire(effect.TimeLeftAt(now)), effect.IsPermanent))
            .ToImmutableArray();
    }

    // Wire fields are 32-bit: values are truncated like the original casts, then held inside [0, int.MaxValue].
    private static int ToWire(double value) => (int)Math.Clamp(value, 0, int.MaxValue);

    // AIR draws a permanent effect's time bar as duration / duration, so it gets the largest duration instead of 0.
    public static int WireDuration(AvatarEffect effect) => effect.IsPermanent ? int.MaxValue : ToWire(effect.Duration);
}
