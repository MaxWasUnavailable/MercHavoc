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
        var book = VariantFixtures.ShippedBook();
        var market = DumpedMarket.Open(DumpPath(), book);
        var fielded = FactionFile.Parse(FactionFixtures.ShippedFiles(), book.All.Select(v => v.Id).ToList()).Factions!
            .SelectMany(f => f.Units)
            .Select(u => u.Variant)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var sold = fielded.Select(market.FindVariant).OfType<MarketVariant>().ToDictionary(offer => offer.Variant.Id, offer => offer.Price);

        market.Items.Should().NotBeEmpty("the dump holds the game's items");
        FactionFixtures.ShippedPrices.Should().BeEquivalentTo(sold);
    }

    [TestCase("e2176bc1-37c9-4681-b3f6-a71fb782a27a", 14000, TestName = "ShippedPrices_FixTheCompactShield")]
    [TestCase("529558b6-2c4f-4ec2-871d-7acf85dc2453", 24000, TestName = "ShippedPrices_FixTheShieldGenerator")]
    public void ShippedPrices_FixTheShieldModules(string item, int price)
    {
        var market = DumpedMarket.Open(DumpPath(), VariantFixtures.ShippedBook());

        market.Items.Should().ContainSingle(offer => offer.Item == item).Which.Price.Should().Be(price);
    }

    private static string DumpPath()
    {
        var path = DumpedMarket.PathFromEnvironment();
        if (path == null)
            Assert.Ignore($"Set {DumpedMarket.Variable} to the path of a dump-items output (items.json) to check the shipped prices.");
        return path!;
    }
}
