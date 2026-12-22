using System.Text.RegularExpressions;
using Xunit;

namespace Plus.Tests;

public sealed class HabboContentDecember2026Tests
{
    [Fact]
    public void TheFreshInstallHasHabbosNewFurnitureWithItsFurnidata()
    {
        var furniture = Section(FreshInstall(), "furniture");

        Assert.Matches(@"\(\d+,'hygge_c27_sofa','hygge_c27_sofa name','s',2,1,1\.3,0,1,0,19612,", furniture);
        Assert.Matches(@"\(\d+,'clothing_r26_popbottle','clothing_r26_popbottle name','s',.*'purchasable_clothing',.*,'6671',23,", furniture);
        Assert.Matches(@"\(\d+,'hygge_c27_wallpaper1','hygge_c27_wallpaper1 name','i',", furniture);
    }

    [Fact]
    public void TheFreshInstallSellsTheNewDucketFurniAtHabbosPrices()
    {
        var offers = Section(FreshInstall(), "catalog_offers");

        Assert.Contains("(35443,'ducket_c26_birdfeeder',0,150,0,", offers);
        Assert.Contains("(35512,'dia_c26_birdfeeder',0,3,5,", offers);
    }

    [Fact]
    public void SilverOffersAreSoldForTheSameNumberOfDiamonds()
    {
        var offers = Section(FreshInstall(), "catalog_offers");

        Assert.Contains("(35376,'nft_h26_nutbowl',0,65,5,", offers);
        Assert.Contains("(35505,'nft_h26_candycane',0,55,5,", offers);
        Assert.Contains("(35306,'nft_h26_iceskaterack',0,210,5,", offers);
    }

    [Fact]
    public void OfferHabboNoLongerSellsLeaveTheSilverShopForTheStaffPageOfTheirLine()
    {
        var links = Section(FreshInstall(), "catalog_page_offers");
        const int silverShop = 2124008, staffNft2026 = 1700000081;

        foreach (var offer in new[] { 34793, 34993, 34924 }) {
            Assert.DoesNotContain($"({silverShop},{offer},", links);
            Assert.Contains($"({staffNft2026},{offer},", links);
        }
    }

    [Fact]
    public void TheServerFiguredataAcceptsTheNewClothingSets()
    {
        var figuredata = File.ReadAllText(HabbiconPacketTests.Repo("Config/figuredata.xml"));

        foreach (var id in new[] { 6659, 6660, 6661, 6662, 6663, 6664, 6665, 6666, 6667, 6668, 6669, 6670, 6671, 6672, 6673, 6674, 6675, 6676, 6677, 6678, 6679, 6680 }) {
            Assert.Matches($"<set id=\"{id}\" ", figuredata);
        }
    }

    private static string FreshInstall() => File.ReadAllText(HabbiconPacketTests.Repo("Database/FreshInstall.sql"));

    private static string Section(string sql, string table) =>
        string.Concat(Regex.Matches(sql, $@"INSERT INTO `{table}` VALUES\n(.*?);\n", RegexOptions.Singleline).Select(m => m.Groups[1].Value));
}
