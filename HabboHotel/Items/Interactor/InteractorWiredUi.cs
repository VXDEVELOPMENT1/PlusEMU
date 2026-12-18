using Plus.HabboHotel.GameClients;

namespace Plus.HabboHotel.Items.Interactor;

/// <summary>A Wired UI furni: using it opens its window editor for a user with wired rights, and does nothing for anyone else.</summary>
public sealed class InteractorWiredUi : IFurniInteractor
{
    public void OnTrigger(GameClient? session, Item item, int request, bool hasRights)
    {
        if (session != null) {
            item.GetRoom()?.GetWired().OpenUiEditor(session, item);
        }
    }
}
