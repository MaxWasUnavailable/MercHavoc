using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Reputations;
using static MercHavoc.Tests.Economy.StockFixtures;

namespace MercHavoc.Tests.Economy;

public class FactionStockTests
{
    internal const string Long = "item:long";

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 30000, [new UnitSpec("Creaker", Mech, 1, [], [])], []);

    // The Badger B-9 carries a Long MG7 (4,500) and fixes its price at 15,000, just above the 14,250 the market pays for it.
    internal static readonly Variant Budget = new("b9", "Badger B-9", null, Mech, UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Long)] },
        [VariantAvailability.Market], 15000);

    // The militia fields the Badger S-1 and B-9 at tier 1 and the G-2 at tier 3, sold only in its stock, and offers Plating.
    internal static readonly Faction Militia = new("militia", "Planetary Militia", "", null, new FactionEmployment(1, 3), new Dictionary<string, FactionRelation>(),
        [Unit("s1", 1), Unit("b9", 1), Unit("g2", 3), Unit("story", 3)], [])
    {
        Market = new FactionMarket(3, [Plate, "nothing"])
    };

    // The market in a sector the militia holds.
    internal static readonly Market Market = new Market(StockFixtures.Items, Pricing, StockFixtures.Variants.Append(Budget), StockFixtures.ItemVariants, Rules(), null, [Militia])
        .At(MarketPlace.Nowhere with { Holder = new Holder("militia", [Militia]) });

    private static CatalogueUnit Unit(string variant, int tier) => new(variant, ForceUnit.OfVariant(variant), 1, tier, ["line"], 0);

    internal static Reputation Standing(int standing) => ReputationFixtures.Reputation(0, 1, ("militia", standing));

    [Test]
    public void FactionStock_PoolsItsCatalogueVariantsOnTheMarket_TheItemVariantsTheyCarry_AndItsOffers()
    {
        var stock = Market.FactionStocks.Should().ContainSingle().Subject;

        stock.Faction.Should().Be(Militia);
        stock.Pool.Select(listing => listing.Key).Should().BeEquivalentTo("variant:s1", "variant:b9", "variant:g2", Long, Plate);
        stock.Exclusive.Should().BeEquivalentTo("variant:g2");
        Market.Problems.Should().Contain("Faction 'militia' offer 'nothing' isn't for sale");
    }

    [Test]
    public void ExclusiveBuilds_AreLeftOutOfTheGeneralPool()
    {
        var units = Market.Pools()[ListingKind.Unit].Select(listing => listing.Key);

        units.Should().Contain("variant:s1").And.NotContain("variant:g2");
    }

    [Test]
    public void Restock_DrawsEachFactionsSlotsFromItsPool_AnExclusiveBuildWeighingMore()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog, 7, Settings());

        Market.Restock(company, 2);

        var stock = Market.FactionStocks[0];
        var expected = StockDraw.Draw(stock.Pool, 4, listing => stock.Exclusive.Contains(listing.Key) ? 2 : 1,
            listing => Market.Stock.Quantity(listing.Kind, listing.Grade), StockDraw.Random(7, 1, "militia"), "militia");
        company.Market.EntriesIn("").Where(entry => entry.List == "militia").Should().Equal(expected).And.HaveCount(4);
        company.Market.EntriesIn("").Should().NotContain(entry => entry.List == StockEntry.Offers && entry.Key == "variant:g2");
    }

    [Test]
    public void FactionPrice_TakesTheDiscountOff_ButNeverBelowWhatTheMarketPays()
    {
        Market.BuyPrice("variant:g2", true).Should().Be(24300);
        Market.BuyPrice(Long, true).Should().Be(4050);
        Market.BuyPrice("variant:b9", true).Should().Be(14250, "15,000 less 10% is below the 14,250 the market pays for the unit and its items");
    }

    // The militia stock has a G-2 and 2 Long MG7s; the general offers 1 Long MG7.
    internal static Company Stocked()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog, 7, Settings());
        company.Ledger.Record(company.Date, LedgerEntryKind.Founding, 100000, "Grant");
        company.Market.Restock(CalendarDate.First, 7, [
            new StockEntry(StockEntry.Offers, Long, ListingKind.Weapon, 1),
            new StockEntry("militia", "variant:g2", ListingKind.Unit, 1),
            new StockEntry("militia", Long, ListingKind.Weapon, 2)
        ]);
        return company;
    }

    [TestCase(4, "Not in stock", Description = "below Trusted the stock isn't shown")]
    [TestCase(5, "Locked", Description = "Trusted shows it locked")]
    public void FactionStock_BelowFavoured_IsntSold(int standing, string refusal)
    {
        var company = Stocked();
        var access = new FactionAccess("militia", Standing(standing));

        Market.Sells(company, "variant:g2", access).Should().BeFalse();
        FluentActions.Invoking(() => Market.BuyVariant(company, "g2", access)).Should().Throw<InvalidOperationException>().WithMessage(refusal);
        company.Units.Should().HaveCount(1);
    }

    [Test]
    public void FactionStock_AtFavoured_IsSoldAtTheDiscount_FromItsOwnEntry()
    {
        var company = Stocked();
        var access = new FactionAccess("militia", Standing(8));

        Market.BuyVariant(company, "g2", access);
        var entry = Market.Buy(company, Long, 2, access);

        entry.Amount.Should().Be(-2 * 4050);
        company.Funds.Should().Be(130000 - 24300 - 8100);
        company.Market.Find("", "militia", Long)!.Count.Should().Be(0);
        Market.Offer(company, Long)!.Count.Should().Be(1, "the general offer is a separate entry");
        FluentActions.Invoking(() => Market.BuyVariant(company, "g2", access)).Should().Throw<InvalidOperationException>().WithMessage("Sold out");
        FluentActions.Invoking(() => Market.BuyVariant(company, "g2")).Should().Throw<InvalidOperationException>().WithMessage("Not in stock");
    }
}
