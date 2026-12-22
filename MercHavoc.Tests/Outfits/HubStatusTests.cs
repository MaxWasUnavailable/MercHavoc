using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Economy;

namespace MercHavoc.Tests.Outfits;

public class HubStatusTests
{
    // 1000 base + 500 for the unit = 1500 a month, first due on day 31.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    private static readonly Market Market = StockFixtures.Market();

    private static Company Outfit(int funds) => Company.Found(new StartingScenario("test", "Test", "", funds,
        [new UnitSpec("Creaker", StockFixtures.Mech, 1, [new WeaponFit(0, StockFixtures.Gun)], [])], []), 7, StockFixtures.Settings(7));

    private static Company Stocked(int funds)
    {
        var company = Outfit(funds);
        Market.Restock(company, 2);
        return company;
    }

    [Test]
    public void Timeline_NamesTheDayOfTheNextEvent_AndMovesOnWithAWait()
    {
        var company = Stocked(7000);
        company.Refit(1, UnitLoadout.Empty, new RefitRates(5, 0), new EngineeringBay(1));

        HubStatus.Timeline(company, Upkeep).Should().Be(new StatusLine("Next: day 6"));

        company.WaitUntilNextEvent(Upkeep);

        HubStatus.Timeline(company, Upkeep).Should().Be(new StatusLine("Next: day 8"));
    }

    [Test]
    public void Overview_ShowsTheFunds_OrTheShortfallAtTheNextUpkeep()
    {
        HubStatus.Overview(Outfit(1500), Upkeep).Should().Be(new StatusLine("1,500 Scrip"));
        HubStatus.Overview(Outfit(250), Upkeep).Should().Be(new StatusLine("1,250 Scrip short", StatusTone.Alert));
    }

    [Test]
    public void Market_CountsTheDaysToTheRestock_AndStartsOverAfterIt()
    {
        var company = Stocked(7000);

        HubStatus.Market(company).Should().Be(new StatusLine("Restock in 7 days"));

        company.Advance(6, Upkeep);
        HubStatus.Market(company).Should().Be(new StatusLine("Restock tomorrow"));

        company.Advance(1, Upkeep);
        Market.Restock(company, 2);
        HubStatus.Market(company).Should().Be(new StatusLine("Restock in 7 days"));
    }

    [Test]
    public void Market_WithoutADrawnStock_HasNone() => HubStatus.Market(Outfit(7000)).Should().BeNull();

    [Test]
    public void AnEndedOutfit_HasOnlyItsFunds()
    {
        var company = Stocked(1000);
        company.Advance(30, Upkeep);

        HubStatus.Timeline(company, Upkeep).Should().BeNull();
        HubStatus.Market(company).Should().BeNull();
        HubStatus.Overview(company, Upkeep).Should().Be(new StatusLine("-500 Scrip", StatusTone.Alert));
    }

    [Test]
    public void WithoutUpkeepRates_TheTimelineHasNone_AndTheOverviewShowsTheFunds()
    {
        HubStatus.Timeline(Stocked(250), null).Should().BeNull();
        HubStatus.Overview(Stocked(250), null).Should().Be(new StatusLine("250 Scrip"));
    }
}
