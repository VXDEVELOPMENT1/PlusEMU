using System.Text.RegularExpressions;
using Plus.HabboHotel.Catalog;
using Plus.HabboHotel.GameClients;
using Plus.HabboHotel.Items;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms.Chat.Commands;
using Plus.HabboHotel.Users.Inventory.Furniture;

namespace Plus.HabboHotel.Users.Grants;

public enum SelfDonationResult
{
    Success = 0,
    NotAllowed = 1,
    Failed = 2
}

public interface ISelfDonationService
{
    Task<SelfDonationResult> Donate(GameClient session, bool isWallItem, int spriteId, string posterId, int amount);
}

/// <summary>
/// The wired sandbox donation tool: a user with <see cref="PermissionKeys.CatalogSelfDonation"/> gives himself furni of one type.
/// Limited edition furni is refused, so its serial numbers stay unique. Every donation goes to the staff log.
/// </summary>
public sealed partial class SelfDonationService(IUserGrantService grants, IItemDataManager itemData, ICatalogManager catalog, ICommandManager commands) : ISelfDonationService
{
    public const int MaxAmount = 500;

    public async Task<SelfDonationResult> Donate(GameClient session, bool isWallItem, int spriteId, string posterId, int amount)
    {
        var habbo = session.GetHabbo();

        if (habbo?.Access?.Can(PermissionKeys.CatalogSelfDonation) != true) {
            return SelfDonationResult.NotAllowed;
        }

        if (amount is < 1 or > MaxAmount) {
            return SelfDonationResult.Failed;
        }

        var type = isWallItem ? ItemType.Wall : ItemType.Floor;
        var definition = itemData.Items.Values.Where(item => item.SpriteId == spriteId && item.Type == type).MinBy(item => item.Id);

        if (definition == null || (definition.IsPoster && !PosterIdPattern().IsMatch(posterId)) || IsLimitedEdition(definition)) {
            return SelfDonationResult.Failed;
        }

        var extraData = definition.IsPoster ? posterId : "";
        var given = 0;

        for (; given < amount; given += GrantBundle.MaxFurnitureAmount) {
            if (!(await grants.GiveFurni(habbo.Id, definition.Id, Math.Min(amount - given, GrantBundle.MaxFurnitureAmount), extraData)).Succeeded) {
                break;
            }
        }

        given = Math.Min(given, amount);

        if (given > 0) {
            commands.LogCommand(habbo.Id, $"SelfDonation {definition.ItemName} x{given}{(definition.IsPoster ? $" poster {posterId}" : "")}", habbo.MachineId);
        }

        return given == amount ? SelfDonationResult.Success : SelfDonationResult.Failed;
    }

    private bool IsLimitedEdition(ItemDefinition definition) =>
        catalog.Pages.Any(page => page.Offers.Values.Any(offer => offer.IsLimited && offer.Products.Any(product => product.Definition?.Id == definition.Id)));

    [GeneratedRegex(@"\A[A-Za-z0-9_]{1,20}\z")]
    private static partial Regex PosterIdPattern();
}
