using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;
using MercHavoc.Tests.Economy;
using MercHavoc.Tests.Variants;

namespace MercHavoc.Tests.Factions;

[Explicit("Reads the game's items from a dump-items output named by " + DumpedMarket.Variable)]
public class ShippedPricesTests
{
    [Test]
    public void ShippedPrices_AreWhatTheMarketSellsTheShippedFactionsVariantsFor()
    {
        var path = DumpedMarket.PathFromEnvironment();
        if (path == null)
            Assert.Ignore($"Set {DumpedMarket.Variable} to the path of a dump-items output (items.json) to check the shipped prices.");

        var book = VariantFixtures.ShippedBook();
        var market = DumpedMarket.Open(path, book);
        var fielded = FactionFile.Parse(FactionFixtures.ShippedFiles(), book.All.Select(v => v.Id).ToList()).Factions!
            .SelectMany(f => f.Units)
            .Select(u => u.Variant)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var sold = fielded.Select(market.FindVariant).OfType<MarketVariant>().ToDictionary(offer => offer.Variant.Id, offer => offer.Price);

        market.Items.Should().NotBeEmpty("the dump holds the game's items");
        FactionFixtures.ShippedPrices.Should().BeEquivalentTo(sold);
    }
}
