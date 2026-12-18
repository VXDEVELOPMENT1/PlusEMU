using Plus.Communication.Packets.Outgoing.Inventory.Trading;
using Plus.Communication.Packets;
using Plus.Core;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Users;
using Plus.HabboHotel.Users.Inventory.Furniture;

namespace Plus.HabboHotel.Rooms.Trading;

public interface ITradeRequestService
{
    void Start(GameClient session, int virtualUserId);
    void Accept(GameClient session);
    void Confirm(GameClient session);
    void Modify(GameClient session);
    void Cancel(GameClient session);
    void CancelConfirmation(GameClient session);
    void OfferItem(GameClient session, uint itemId);
    void OfferItems(GameClient session, IReadOnlyList<uint> itemIds);
    void RemoveItem(GameClient session, uint itemId);
}

public sealed class TradeRequestService(ITradingLockService tradingLocks, IPlannedShutdown? plannedShutdown = null) : ITradeRequestService
{
    private const int MaxOfferedItems = 500;
    private const int MaxOfferedLtds = 9;

    private readonly IPlannedShutdown? _plannedShutdown = plannedShutdown;

    public void Start(GameClient session, int userId)
    {
        if (!session.GetHabbo().InRoom) {
            return;
        }

        var room = session.GetHabbo().CurrentRoom;

        if (room == null) {
            return;
        }

        var roomUser = room.GetRoomUserManager().GetRoomUserByHabbo(session.GetHabbo().Id);

        if (roomUser == null) {
            return;
        }

        var targetUser = room.GetRoomUserManager().GetRoomUserByVirtualId(userId);

        if (targetUser == null || targetUser == roomUser) {
            return;
        }

        if (_plannedShutdown?.IsPending == true) {
            session.Send(new TradingErrorComposer(TradingError.HotelDisallowsTrading, targetUser.GetUsername()));

            return;
        }

        var hadLock = session.GetHabbo().TradingLockExpiresAt != null;

        if (tradingLocks.IsLocked(session.GetHabbo())) {
            session.SendNotification("You're currently banned from trading.");

            return;
        }

        if (hadLock) {
            session.SendNotification("Your trading ban has now expired.");
        }

        if (!session.GetHabbo().Access.Can(PermissionKeys.RoomTradeOverride)) {
            if (room.TradeSettings == 0) {
                session.Send(new TradingErrorComposer(TradingError.RoomDisallowsTrading, targetUser.GetUsername()));

                return;
            }

            if (room.TradeSettings == 1 && room.OwnerId != session.GetHabbo().Id) {
                session.Send(new TradingErrorComposer(TradingError.RoomDisallowsTrading, targetUser.GetUsername()));

                return;
            }
        }

        if (roomUser.IsTrading) {
            session.Send(new TradingErrorComposer(TradingError.AlreadyTrading, targetUser.GetUsername()));

            return;
        }

        if (targetUser.IsTrading) {
            session.Send(new TradingErrorComposer(TradingError.PartnerAlreadyTrading, targetUser.GetUsername()));

            return;
        }

        var target = targetUser.GetClient()?.GetHabbo();

        if (target == null || !target.AllowTradingRequests) {
            session.Send(new TradingErrorComposer(TradingError.PartnerUnavailable, targetUser.GetUsername()));

            return;
        }

        if (tradingLocks.IsLocked(target)) {
            session.Send(new TradingErrorComposer(TradingError.PartnerUnavailable, targetUser.GetUsername()));

            return;
        }

        if (!room.GetTrading().StartTrade(roomUser, targetUser, out var trade)) {
            session.SendNotification("An error occured trying to start this trade");

            return;
        }

        if (targetUser.HasStatus("trd")) {
            targetUser.RemoveStatus("trd");
        }

        if (roomUser.HasStatus("trd")) {
            roomUser.RemoveStatus("trd");
        }

        targetUser.SetStatus("trd");
        targetUser.UpdateNeeded = true;
        roomUser.SetStatus("trd");
        roomUser.UpdateNeeded = true;
        trade.SendPacket(new TradingStartComposer(roomUser.UserId, targetUser.UserId));
    }

    public void Accept(GameClient session)
    {
        if (!TryGetRoomUser(session, out var room, out var roomUser, out var habbo)) {
            return;
        }

        if (!room.GetTrading().TryGetTrade(roomUser.TradeId, out var trade)) {
            session.Send(new TradingClosedComposer(habbo.Id));

            return;
        }

        lock (trade.Sync) {
            if (!trade.CanChange || !TryGetTradeUser(trade, roomUser, out var tradeUser)) {
                return;
            }

            tradeUser.HasAccepted = true;
            trade.SendPacket(new TradingAcceptComposer(habbo.Id, true));

            if (trade.AllAccepted) {
                trade.SendPacket(new TradingCompleteComposer());
                trade.CanChange = false;
                trade.RemoveAccepted();
            }
        }
    }

    public void Confirm(GameClient session)
    {
        if (!TryGetRoomUser(session, out var room, out var roomUser, out var habbo)) {
            return;
        }

        if (!room.GetTrading().TryGetTrade(roomUser.TradeId, out var trade)) {
            session.Send(new TradingClosedComposer(habbo.Id));

            return;
        }

        lock (trade.Sync) {
            if (trade.CanChange || !TryGetTradeUser(trade, roomUser, out var tradeUser)) {
                return;
            }

            tradeUser.HasAccepted = true;
            trade.SendPacket(new TradingAcceptComposer(habbo.Id, true));

            if (trade.AllAccepted) {
                trade.Finish();
            }
        }
    }

    public void Modify(GameClient session)
    {
        if (!TryGetRoomUser(session, out var room, out var roomUser, out var habbo)) {
            return;
        }

        if (!room.GetTrading().TryGetTrade(roomUser.TradeId, out var trade)) {
            session.Send(new TradingClosedComposer(habbo.Id));

            return;
        }

        lock (trade.Sync) {
            if (!trade.CanChange || !TryGetTradeUser(trade, roomUser, out var tradeUser)) {
                return;
            }

            tradeUser.HasAccepted = false;
            trade.SendPacket(new TradingAcceptComposer(habbo.Id, false));
        }
    }

    public void Cancel(GameClient session)
    {
        if (!TryGetRoomUser(session, out var room, out var roomUser, out var habbo)) {
            return;
        }

        if (!room.GetTrading().TryGetTrade(roomUser.TradeId, out var trade)) {
            session.Send(new TradingClosedComposer(habbo.Id));

            return;
        }

        lock (trade.Sync) {
            if (!TryGetTradeUser(trade, roomUser, out _)) {
                return;
            }

            trade.EndTrade(habbo.Id);
        }
    }

    public void CancelConfirmation(GameClient session)
    {
        if (!TryGetRoomUser(session, out var room, out var roomUser, out var habbo)) {
            return;
        }

        if (!room.GetTrading().TryGetTrade(roomUser.TradeId, out var trade)) {
            return;
        }

        lock (trade.Sync) {
            if (!TryGetTradeUser(trade, roomUser, out _)) {
                return;
            }

            trade.EndTrade(habbo.Id);
        }
    }

    public void OfferItem(GameClient session, uint itemId) => OfferItems(session, [itemId]);

    // Any refused id refuses the whole list, so a refused offer never changes the trade.
    public void OfferItems(GameClient session, IReadOnlyList<uint> itemIds)
    {
        if (!TryGetRoomUser(session, out var room, out var roomUser, out var habbo)) {
            return;
        }

        if (!roomUser.IsTrading) {
            session.Send(new TradingClosedComposer(habbo.Id));

            return;
        }

        if (!room.GetTrading().TryGetTrade(roomUser.TradeId, out var trade)) {
            session.Send(new TradingClosedComposer(habbo.Id));

            return;
        }

        lock (trade.Sync)
            lock (habbo.InventoryMutationSync) {
                if (!trade.CanChange) {
                    return;
                }

                if (!TryGetTradeUser(trade, roomUser, out var tradeUser)) {
                    return;
                }

                if (itemIds.Count == 0 || tradeUser.OfferedItems.Count + itemIds.Count > MaxOfferedItems) {
                    return;
                }

                var selected = new List<InventoryItem>(itemIds.Count);
                var seen = new HashSet<uint>();

                foreach (var itemId in itemIds) {
                    if (!seen.Add(itemId) || tradeUser.OfferedItems.ContainsKey(itemId)) {
                        return;
                    }

                    var item = habbo.Inventory?.Furniture.GetItem(itemId);

                    if (item == null || !item.Definition.AllowTrade) {
                        return;
                    }

                    selected.Add(item);
                }

                if (tradeUser.OfferedItems.Values.Concat(selected).Count(item => item.UniqueNumber > 0) > MaxOfferedLtds) {
                    return;
                }

                trade.RemoveAccepted();

                foreach (var item in selected) {
                    tradeUser.OfferedItems.Add(item.Id, item);
                }

                trade.SendPacket(new TradingUpdateComposer(TradeOfferSnapshot.Capture(trade)));
            }
    }

    public void RemoveItem(GameClient session, uint itemId)
    {
        if (!TryGetRoomUser(session, out var room, out var roomUser, out var habbo)) {
            return;
        }

        if (!room.GetTrading().TryGetTrade(roomUser.TradeId, out var trade)) {
            session.Send(new TradingClosedComposer(habbo.Id));

            return;
        }

        lock (trade.Sync)
            lock (habbo.InventoryMutationSync) {
                var item = habbo.Inventory?.Furniture.GetItem(itemId);

                if (item == null) {
                    return;
                }

                if (!trade.CanChange) {
                    return;
                }

                if (!TryGetTradeUser(trade, roomUser, out var tradeUser)) {
                    return;
                }

                if (!tradeUser.OfferedItems.ContainsKey(item.Id)) {
                    return;
                }

                trade.RemoveAccepted();
                tradeUser.OfferedItems.Remove(item.Id);
                trade.SendPacket(new TradingUpdateComposer(TradeOfferSnapshot.Capture(trade)));
            }
    }

    private static bool TryGetRoomUser(GameClient session, out Room room, out RoomUser roomUser, out Habbo habbo)
    {
        habbo = session.GetHabbo();
        room = null!;
        roomUser = null!;

        if (!habbo.InRoom || habbo.CurrentRoom is not { } currentRoom) {
            return false;
        }

        var user = currentRoom.GetRoomUserManager().GetRoomUserByHabbo(habbo.Id);

        if (user == null) {
            return false;
        }

        room = currentRoom;
        roomUser = user;

        return true;
    }

    // A stale or foreign actor is refused; it must never act on the other trader's slot.
    private static bool TryGetTradeUser(Trade trade, RoomUser roomUser, out TradeUser tradeUser)
    {
        foreach (var user in trade.Users) {
            if (user?.RoomUser != roomUser || roomUser.TradeId != trade.Id) {
                continue;
            }

            tradeUser = user;

            return true;
        }

        tradeUser = null!;

        return false;
    }
}
