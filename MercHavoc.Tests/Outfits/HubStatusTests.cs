using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Economy;
using MercHavoc.Tests.Pilots;

namespace MercHavoc.Tests.Outfits;

public class HubStatusTests
{
    // 1000 base + 500 for the unit = 1500 a month, first due on day 31.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    private static readonly Market Market = StockFixtures.Market();

    private static Company Outfit(int funds) => Company.Found(new StartingScenario("test", "Test", "", funds,
        [new UnitSpec("Creaker", StockFixtures.Mech, 1, [new WeaponFit(0, StockFixtures.Gun)], [])], []), BaseFixtures.Catalog, 7, StockFixtures.Settings(7));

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
        company.Refit(1, UnitLoadout.Empty, new RefitRates(5, 0));

        HubStatus.Timeline(company, Upkeep).Should().Be(new StatusLine("Next: Day 6"));

        company.WaitUntilNextEvent(Upkeep);

        HubStatus.Timeline(company, Upkeep).Should().Be(new StatusLine("Next: Day 8"));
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
    public void Base_NamesTheSectionDoneNext_AndHasNoneWithoutWork()
    {
        var company = Outfit(7000);
        HubStatus.Base(company).Should().BeNull();

        company.Install("catapults", "three");
        company.Install("engineering", "two");
        HubStatus.Base(company).Should().Be(new StatusLine("Engineering in 4 days"));

        company.Advance(5, Upkeep);
        HubStatus.Base(company).Should().Be(new StatusLine("Catapults tomorrow"));
    }

    [Test]
    public void Pilots_CountsTheSkillPointsToSpend_ElseTheCandidates()
    {
        var company = PilotFixtures.Outfit(pilots: [PilotFixtures.Founding, PilotSkills.Lowest]);
        HubStatus.Pilots(company).Should().BeNull();

        HiringList.Restock(company, PilotFixtures.Book, 2);
        HubStatus.Pilots(company).Should().Be(new StatusLine("3 for hire"));

        company.GrantSkillPoint(1);
        HubStatus.Pilots(company).Should().Be(new StatusLine("1 skill point", StatusTone.Warning));

        company.GrantSkillPoint(2);
        HubStatus.Pilots(company).Should().Be(new StatusLine("2 skill points", StatusTone.Warning));
    }

    [Test]
    public void AnEndedOutfit_HasOnlyItsFunds()
    {
        var company = Stocked(1300);
        company.Advance(26, Upkeep);
        company.Install("catapults", "three");
        company.Advance(4, Upkeep);

        HubStatus.Timeline(company, Upkeep).Should().BeNull();
        HubStatus.Market(company).Should().BeNull();
        HubStatus.Base(company).Should().BeNull();
        HubStatus.Overview(company, Upkeep).Should().Be(new StatusLine("-500 Scrip", StatusTone.Alert));
    }

    [Test]
    public void Pilots_OfAnEndedOutfit_AreNothing()
    {
        var company = PilotFixtures.Outfit(1300, pilots: PilotFixtures.Founding);
        HiringList.Restock(company, PilotFixtures.Book, 2);
        company.GrantSkillPoint(1);
        company.Advance(30, Upkeep);

        company.HasEnded.Should().BeTrue();
        HubStatus.Pilots(company).Should().BeNull();
    }

    [Test]
    public void WithoutUpkeepRates_TheTimelineHasNone_AndTheOverviewShowsTheFunds()
    {
        HubStatus.Timeline(Stocked(250), null).Should().BeNull();
        HubStatus.Overview(Stocked(250), null).Should().Be(new StatusLine("250 Scrip"));
    }
}
