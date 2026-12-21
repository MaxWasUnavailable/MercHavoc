using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using static MercHavoc.Tests.Economy.StockFixtures;

namespace MercHavoc.Tests.Economy;

public class ShelfTests
{
    private static readonly Market Market = FactionStockTests.Market;

    private static Company Stocked() => FactionStockTests.Stocked();

    private static Core.Reputations.Reputation Standing(int standing) => FactionStockTests.Standing(standing);

    [Test]
    public void OffersShelf_ListsTheGeneralOffersStillOffered_WithTheirCounts_SoldOutAtNone()
    {
        var company = Stocked();
        company.Market.Restock(CalendarDate.First, 7, [
            new StockEntry(StockEntry.Offers, FactionStockTests.Long, ListingKind.Weapon, 1),
            new StockEntry(StockEntry.Offers, "variant:g2", ListingKind.Unit, 1),
            new StockEntry(StockEntry.Offers, "gone", ListingKind.Weapon, 2),
            new StockEntry("militia", Gun, ListingKind.Weapon, 2)
        ]);

        Market.Buy(company, FactionStockTests.Long, 1);

        Market.OffersShelf(company).Should().Equal(
            new ShelfEntry(StockEntry.Offers, FactionStockTests.Long, ListingKind.Weapon, 4500, 4500, 0, ShelfState.SoldOut),
            new ShelfEntry(StockEntry.Offers, "variant:g2", ListingKind.Unit, 27000, 27000, 1, ShelfState.ForSale));
    }

    [Test]
    public void BasicsShelf_ListsTheBasics_WithoutCounts()
    {
        var market = StockFixtures.Market(Rules([Gun, "variant:s1"]));

        market.BasicsShelf().Should().Equal(
            new ShelfEntry(ShelfEntry.Basics, Gun, ListingKind.Weapon, 1500, 1500, null, ShelfState.ForSale),
            new ShelfEntry(ShelfEntry.Basics, "variant:s1", ListingKind.Unit, 24000, 24000, null, ShelfState.ForSale));
    }

    [TestCase(4, null, Description = "below Trusted the stock isn't shown")]
    [TestCase(5, ShelfState.Locked, Description = "Trusted shows it locked")]
    [TestCase(8, ShelfState.ForSale, Description = "Favoured opens it")]
    public void FactionShelves_ShowAFactionsStockFromTrusted_AtItsDiscount_LockedBelowFavoured(int standing, ShelfState? state)
    {
        var shelves = Market.FactionShelves(Stocked(), Standing(standing));

        if (state is not { } shown)
        {
            shelves.Should().BeEmpty();
            return;
        }

        var shelf = shelves.Should().ContainSingle().Subject;
        shelf.Faction.Should().Be(FactionStockTests.Militia);
        shelf.Entries.Should().Equal(
            new ShelfEntry("militia", "variant:g2", ListingKind.Unit, 24300, 27000, 1, shown),
            new ShelfEntry("militia", FactionStockTests.Long, ListingKind.Weapon, 4050, 4500, 2, shown));
        shelf.Entries[0].DiscountPercent.Should().Be(10);
        shelf.Entries[0].FactionId.Should().Be("militia");
    }

    [Test]
    public void FactionShelves_MarkAnEntryWithNoneLeft_SoldOut()
    {
        var company = Stocked();
        var reputation = Standing(8);

        Market.BuyVariant(company, "g2", new FactionAccess("militia", reputation));

        Market.FactionShelves(company, reputation)[0].Entries[0].State.Should().Be(ShelfState.SoldOut);
    }

    [Test]
    public void FactionShelves_LeaveOutEntriesNoLongerInTheFactionsPool_AndStocksWithoutEntries()
    {
        var company = Stocked();
        company.Market.Restock(CalendarDate.First, 7, [new StockEntry("militia", "gone", ListingKind.Weapon, 2)]);

        Market.FactionShelves(company, Standing(8)).Should().BeEmpty();
    }
}
