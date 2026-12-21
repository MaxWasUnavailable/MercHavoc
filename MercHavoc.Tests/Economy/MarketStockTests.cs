using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Economy;

public class MarketStockTests
{
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 30000,
        [new UnitSpec("Creaker", StockFixtures.Mech, 1, [], [])], []);

    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    private static readonly Market Market = StockFixtures.Market();

    private static Company Founded(long seed = 7) => Company.Found(Scenario, seed);

    [Test]
    public void ANewOutfit_DrawsRestockOneOnDayOne()
    {
        var company = Founded();
        company.Market.Due(company.Date).Should().BeTrue();

        Market.Restock(company, 2).Should().BeTrue();

        company.Market.RestockNumber.Should().Be(1);
        company.Market.RestockDay.Should().Be(1);
        company.Market.Entries.Should().Equal(StockDraw.Offers(Market.Pools(), Market.Stock, 2, company.ChassisPieces, 7, 1));
        company.Market.Due(company.Date).Should().BeFalse();
        Market.Restock(company, 2).Should().BeFalse();
    }

    [Test]
    public void Restock_DrawsAnewOnlyOnceARestockHasCome()
    {
        var company = Founded();
        Market.Restock(company, 2);
        company.Advance(6, Upkeep);
        Market.Restock(company, 2).Should().BeFalse("day 7 is before the second restock");

        company.Advance(3, Upkeep);

        company.Market.Due(company.Date).Should().BeTrue();
        Market.Restock(company, 2).Should().BeTrue();
        company.Market.Should().BeEquivalentTo(new { RestockNumber = 2, RestockDay = 8 });
    }

    [Test]
    public void Restock_DrawsTheSameStockForTheSameFoundingSeedAndRestock()
    {
        var first = Founded();
        var second = Founded();
        first.Advance(10, Upkeep);
        second.Advance(12, Upkeep);

        Market.Restock(first, 2);
        Market.Restock(second, 2);

        second.Market.Entries.Should().Equal(first.Market.Entries);
    }

    [Test]
    public void Upcoming_ListsTheNextRestockOnceTheStockIsDrawn_AndWaitStopsThere()
    {
        var company = Founded();
        company.Upcoming(Upkeep).Should().NotContain(e => e is MarketRestock);
        Market.Restock(company, 2);

        company.Upcoming(Upkeep).Should().ContainSingle(e => e is MarketRestock).Which.Date.Should().Be(new CalendarDate(8));
        company.WaitUntilNextEvent(Upkeep).To.Should().Be(new CalendarDate(8));
        company.Upcoming(Upkeep).OfType<MarketRestock>().Single().Date.Should().Be(new CalendarDate(15));
    }

    [Test]
    public void Read_RestoresTheStockWithItsCountsLeft_AndAnUndrawnStockWithoutOne()
    {
        var company = Founded();
        Market.Restock(company, 2);
        var entry = company.Market.Entries[0];
        company.Market.Take(entry, 1);

        var read = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company))).Company!;
        var undrawn = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(Founded()))).Company!;

        read.Market.Should().BeEquivalentTo(company.Market);
        read.Market.Find(StockEntry.Offers, entry.Key)!.Count.Should().Be(entry.Count - 1);
        undrawn.Market.RestockDay.Should().Be(0);
    }
}
