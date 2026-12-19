using System.Collections.Concurrent;
using System.Reflection;
using Plus.Communication.Packets.Incoming.Rooms.Connection;
using Plus.Communication.Packets.Outgoing;
using Plus.HabboHotel.Achievements;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms;
using Plus.HabboHotel.Rooms.Instance;
using Plus.HabboHotel.Users;
using Xunit;

namespace Plus.Tests;

// The client answers an accepted doorbell with GoToFlat for the room it rang at.
public partial class PlacedFurniRoomTests
{
    [Fact]
    public void AnAcceptedDoorbellVisitorEntersTheRoom()
    {
        var (visitor, host) = DoorbellRoom();
        visitor.PrepareRoom(RoomId, "");
        Assert.Contains(ServerPacketHeader.DoorbellComposer, _client.Sent);
        Assert.Null(visitor.CurrentRoom);

        Doorbell(host).AnswerDoor(_room, host, "visitor", true);
        Assert.Contains(ServerPacketHeader.FlatAccessibleComposer, _client.Sent);
        _client.Sent.Clear();
        GoToFlat(RoomId);

        Assert.Same(_room, visitor.CurrentRoom);
        Assert.NotNull(_room.GetRoomUserManager().GetRoomUserByHabbo(visitor.Id));
        Assert.Contains(ServerPacketHeader.RoomReadyComposer, _client.Sent);
        Assert.DoesNotContain(ServerPacketHeader.OpenConnectionComposer, _client.Sent);
    }

    [Fact]
    public void AnAcceptedDoorbellVisitorEntersWhenTheRoomUnloadsBeforeGoToFlat()
    {
        var (visitor, host) = DoorbellRoom();
        visitor.PrepareRoom(RoomId, "");
        Doorbell(host).AnswerDoor(_room, host, "visitor", true);
        var unloaded = Proxy<IRoomManager>((method, args) =>
        {
            if (method != nameof(IRoomManager.TryLoadRoom)) {
                return false;
            }

            args[1] = _room;

            return true;
        });
        visitor.SetHotelServices(TestGameClientManager.Empty, unloaded, roomEntry: Entry(), roomData: Proxy<IRoomDataLoader>((_, args) => { args[1] = _room.Data; return true; }));
        _client.Sent.Clear();

        GoToFlat(RoomId);

        Assert.Same(_room, visitor.CurrentRoom);
        Assert.DoesNotContain(ServerPacketHeader.FlatAccessDeniedComposer, _client.Sent);
    }

    [Fact]
    public void GoToFlatBeforeAnAnswerKeepsTheVisitorAtTheDoor()
    {
        var (visitor, _) = DoorbellRoom();
        visitor.PrepareRoom(RoomId, "");

        GoToFlat(RoomId);

        AssertStillOutside(visitor);
    }

    [Fact]
    public void ADeniedVisitorStaysOutside()
    {
        var (visitor, host) = DoorbellRoom();
        visitor.PrepareRoom(RoomId, "");

        Doorbell(host).AnswerDoor(_room, host, "visitor", false);
        GoToFlat(RoomId);

        AssertStillOutside(visitor);
    }

    [Fact]
    public void AnAcceptOpensOnlyTheRoomThatWasRung()
    {
        var (visitor, host) = DoorbellRoom();
        visitor.PrepareRoom(RoomId, "");
        Doorbell(host).AnswerDoor(_room, host, "visitor", true);

        GoToFlat(RoomId + 1);

        AssertStillOutside(visitor);
    }

    [Fact]
    public void AnOwnerCannotLetInAUserWhoDidNotRing()
    {
        var (visitor, host) = DoorbellRoom();
        _client.Sent.Clear();

        Doorbell(host).AnswerDoor(_room, host, "visitor", true);
        Doorbell(host).AnswerDoor(_room, host, "visitor", false);
        GoToFlat(RoomId);

        Assert.Empty(_client.Sent);
        Assert.Null(visitor.CurrentRoom);
    }

    [Fact]
    public void AnAcceptLetsTheVisitorInOnce()
    {
        var (visitor, host) = DoorbellRoom();
        visitor.PrepareRoom(RoomId, "");
        Doorbell(host).AnswerDoor(_room, host, "visitor", true);
        GoToFlat(RoomId);
        Assert.Same(_room, visitor.CurrentRoom);
        _room.GetRoomUserManager().RemoveUserFromRoom(_client, false);

        _client.Sent.Clear();
        visitor.PrepareRoom(RoomId, "");

        Assert.Contains(ServerPacketHeader.DoorbellComposer, _client.Sent);
        Assert.Null(visitor.CurrentRoom);
    }

    [Fact]
    public void AVisitorWhoRingsAnotherRoomLosesTheFirstAnswer()
    {
        var (visitor, host) = DoorbellRoom();
        visitor.PrepareRoom(RoomId, "");
        visitor.PrepareRoom(RoomId + 1, "");
        _client.Sent.Clear();

        Doorbell(host).AnswerDoor(_room, host, "visitor", true);
        GoToFlat(RoomId);

        Assert.DoesNotContain(ServerPacketHeader.FlatAccessibleComposer, _client.Sent);
        Assert.Null(visitor.CurrentRoom);
    }

    private (Habbo Visitor, TestClient Host) DoorbellRoom()
    {
        var visitor = LockedRoomVisitor();
        visitor.Username = "visitor";
        _room.Access = RoomAccess.Doorbell;
        var host = new TestClient();
        host.SetHabbo(new Habbo { Id = 99, Username = "host", CurrentRoom = _room, Access = UserAccess.Empty });
        var hostUser = new RoomUser(99, RoomId, 5, _room, host, TestChatEmotions.Unused, TestRewardProgress.Unused) { UserId = 99, InternalRoomId = 5, X = 2, Y = 2 };
        var users = (ConcurrentDictionary<int, RoomUser>)typeof(RoomUserManager).GetField("_users", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_room.GetRoomUserManager())!;
        users[5] = hostUser;
        _client.Sent.Clear();

        return (visitor, host);
    }

    private RoomModerationService Doorbell(GameClient host) => new(
        Proxy<IAchievementManager>((method, _) => throw new InvalidOperationException(method)),
        Proxy<IGameClientManager>((method, args) => method switch
        {
            "GetClientByUsername" => (string)args[0]! == "visitor" ? _client : null,
            _ => throw new InvalidOperationException(method)
        }));

    private void GoToFlat(uint roomId) => new GoToFlatEvent().Parse(_client, ClientPacket((int)roomId)).GetAwaiter().GetResult();

    private void AssertStillOutside(Habbo visitor)
    {
        Assert.DoesNotContain(ServerPacketHeader.RoomReadyComposer, _client.Sent);
        Assert.Null(visitor.CurrentRoom);
        Assert.Null(_room.GetRoomUserManager().GetRoomUserByHabbo(visitor.Id));
    }
}
