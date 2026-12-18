namespace Plus.HabboHotel.Items.Wired.Ui;

/// <summary>The saved window of each UI furni.</summary>
public interface IWiredUiWindowStore
{
    WiredUiWindow? Load(uint itemId);
    void Save(WiredUiWindow window, string classname);
}
