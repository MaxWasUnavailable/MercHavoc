using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Variants;

namespace MercHavoc.Tests.Economy;

public class ShippedStockTests
{
    [TestCase("tt-boom-b0")]
    [TestCase("tuv-r0")]
    public void ShippedBasics_NameVariantsSoldOnTheMarket(string id) =>
        VariantFixtures.ShippedBook().Find(id)!.AppearsIn(VariantAvailability.Market).Should().BeTrue();

    [Test]
    public void ShippedFactionStocks_AreTheMilitiaUeeAndCoalitions_WithTheirHeavyMarketBuildsExclusive()
    {
        var book = VariantFixtures.ShippedBook();
        var stocks = FactionFixtures.ShippedFactions().Where(faction => faction.Market != null).ToList();

        stocks.Select(faction => faction.Id).Should().BeEquivalentTo("militia", "uee", "coalition");
        stocks.ToDictionary(faction => faction.Id, faction => faction.Units.Count(unit =>
                unit.Variant is { } id && unit.Tier >= faction.Market!.ExclusiveFromTier && book.Find(id)!.AppearsIn(VariantAvailability.Market)))
            .Should().Equal(new System.Collections.Generic.Dictionary<string, int> { ["militia"] = 11, ["uee"] = 13, ["coalition"] = 8 });
    }

    [Test]
    [Explicit("Reads the game's items from a dump-items output named by " + DumpedMarket.Variable)]
    public void ShippedStock_SellsEveryBasicAndOffersEachKindAtEachGrade()
    {
        var path = DumpedMarket.PathFromEnvironment();
        if (path == null)
            Assert.Ignore($"Set {DumpedMarket.Variable} to the path of a dump-items output (items.json) to check the shipped stock.");
        var market = DumpedMarket.Open(path!, VariantFixtures.ShippedBook());

        var pools = market.Pools();
        foreach (var pool in pools)
            TestContext.Out.WriteLine($"{pool.Key}: {pool.Value.Count} listings, by grade " +
                                      string.Join(" / ", Enumerable.Range(1, StockRules.Grades).Select(grade => pool.Value.Count(listing => listing.Grade == grade))));

        market.Problems.Should().NotContain(problem => problem.StartsWith("Basic"));
        market.Basics.Should().HaveCount(12);
        pools.Should().AllSatisfy(pool => pool.Value.Select(listing => listing.Grade).Distinct().Should().HaveCount(StockRules.Grades, $"{pool.Key} has every grade"));
    }
}
