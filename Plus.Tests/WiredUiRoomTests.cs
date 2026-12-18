using Plus.HabboHotel.Items.Wired.Ui;
using Xunit;

namespace Plus.Tests;

public sealed class WiredUiRoomTests
{
    private static readonly WiredUiWindow Note = new(951, "", "", new WiredUiNotification("", ""));

    [Fact]
    public void APickedUpWindowIsForgottenWhenNobodyHasItOpen()
    {
        var room = new WiredUiRoom();
        room.Remember(Note);

        room.PickedUp(Note.FurniId);

        Assert.Null(room.Window(Note.FurniId));
    }

    [Fact]
    public void APickedUpWindowIsForgottenWhenItsLastUserClosesIt()
    {
        var room = new WiredUiRoom();
        room.Remember(Note);
        room.Open(1, [Note], false);
        room.Open(2, [Note], false);

        room.PickedUp(Note.FurniId);
        Assert.Same(Note, room.Window(Note.FurniId));

        room.UserClosed(1, Note.FurniId);
        Assert.Same(Note, room.Window(Note.FurniId));

        room.Input(2, Note.FurniId, 1, "primary", 0);
        Assert.Null(room.Window(Note.FurniId));
    }

    [Fact]
    public void APickedUpWindowIsForgottenWhenItsLastUserLeaves()
    {
        var room = new WiredUiRoom();
        room.Remember(Note);
        room.Open(1, [Note], false);

        room.PickedUp(Note.FurniId);
        room.Leave(1);

        Assert.Null(room.Window(Note.FurniId));
    }

    [Fact]
    public void AWindowPlacedAgainIsKept()
    {
        var room = new WiredUiRoom();
        room.Remember(Note);
        room.Open(1, [Note], false);
        room.PickedUp(Note.FurniId);

        room.Remember(Note);
        room.Leave(1);

        Assert.Same(Note, room.Window(Note.FurniId));
    }
}
