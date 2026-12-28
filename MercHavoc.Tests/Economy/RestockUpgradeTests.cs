using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Text;
using MercHavoc.Tests.Outfits;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Economy;

/// <summary>The market's restocks as upgrades of the base add offers and shorten the interval.</summary>
public class RestockUpgradeTests
{
    private static readonly UpkeepRates Upkeep = new(0, 0, new Dictionary<string, int>());

    // A slot for each kind of offer, which the pools of units and weapons exceed.
    private static readonly Market Market = StockFixtures.Market(StockFixtures.Rules(units: 1, weapons: 1, modules: 1, pieces: 1));

    // One more unit and weapon with either dish; 7 days between restocks become 6 with the small one and 4 with the large one.
    private static BaseCatalog Catalog(int installDays) => new([
        new BaseSection("comms", "Comms", BaseSectionKind.Modules, null, [
            new BaseEntry("one", "Small dish", 10, installDays, 0, [new MarketOffersEffect(1, 1, 0, 0), new MarketRestockEffect(20)], "one"),
            new BaseEntry("two", "Large dish", 10, installDays, 0, [new MarketOffersEffect(1, 1, 0, 0), new MarketRestockEffect(40)], "two")
        ])
    ]);

    // An outfit on day 1 with its first stock drawn.
    private static Company Founded(int installDays, int restockDays = 7)
    {
        var company = Company.Found(new StartingScenario("test", "Test", "", 1000, [], []), Catalog(installDays), 7, StockFixtures.Settings(restockDays));
        Market.Restock(company, 2);
        return company;
    }

    private static Company Reread(Company company) =>
        CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), Catalog(1)).Company!;

    private static int NextRestock(Company company) => company.Upcoming(Upkeep).OfType<MarketRestock>().Single().Date.Day;

    [TestCase(7, null, 7)]
    [TestCase(7, "one", 6)]
    [TestCase(7, "two", 4)]
    [TestCase(1, "two", 1)]
    [TestCase(30, "one", 24)]
    public void RestockDays_AreTheSettingShortenedByTheBase(int setting, string? fitted, int days)
    {
        var company = Founded(1, setting);
        if (fitted != null)
            company.Fit("comms", fitted);

        company.RestockInterval().Should().Be(days);
    }

    [Test]
    public void EffectsOfSeveralSections_AddUp()
    {
        var entry = new BaseEntry("start", "Start", 0, 0, 0, [new MarketOffersEffect(1, 2, 0, 0), new MarketRestockEffect(60)], "start");
        var outfitBase = new OutfitBase(new BaseCatalog([
            new BaseSection("comms", "Comms", BaseSectionKind.Levels, entry, [entry]), new BaseSection("sensors", "Sensors", BaseSectionKind.Levels, entry, [entry])
        ]));

        outfitBase.AddedOffers[ListingKind.Weapon].Should().Be(4);
        outfitBase.RestockDays(30).Should().Be(1);
    }

    // Restocks come on day 8, 15 and 22 at 7 days, on day 7, 13 and 19 at 6, and on day 5, 9 and 13 at 4. The outfit waits
    // until the dish is done; the stock is that of the restock given, with a weapon per slot.
    [TestCase("two", 3, 1, 1, 5, TestName = "ARestockAfterTheInstallation_ComesAtTheNewInterval")]
    [TestCase("two", 10, 2, 1, 13, TestName = "ARestockBeforeTheInstallation_IsDrawnWithoutTheAddedOffers")]
    [TestCase("two", 8, 2, 2, 9, TestName = "ARestockOnTheInstallationsDay_IsDrawnWithTheAddedOffers")]
    [TestCase("one", 7, 1, 1, 8, TestName = "AShorterInterval_DoesntMoveTheNextRestockBack")]
    public void WaitingForAnInstallation(string dish, int done, int restock, int weapons, int next)
    {
        var company = Founded(done - 1);
        company.Install("comms", dish).Succeeded.Should().BeTrue();

        company.Advance(done - 1, Upkeep);

        NextRestock(company).Should().Be(next);
        Market.Restock(company, 2);
        company.Market.EntriesIn("").Should().Equal(Drawn(company, restock, weapons));
        NextRestock(company).Should().Be(next);
        HubStatus.Market(company)!.Text.Should().Be($"Restock {Formats.DaysLeft(company.Date, new CalendarDate(next))}");
    }

    [Test]
    public void AfterAnInstallation_TheNextRestockHasTheAddedOffers_AndTheNewIntervalFollows()
    {
        var company = Founded(6);
        company.Install("comms", "one");
        company.Advance(6, Upkeep);
        Market.Restock(company, 2).Should().BeFalse("nothing is due on day 7");

        company.WaitUntilNextEvent(Upkeep).To.Should().Be(new CalendarDate(8));

        Market.Restock(company, 2).Should().BeTrue();
        company.Market.EntriesIn("").Should().Equal(Drawn(company, 2, 2));
        NextRestock(company).Should().Be(13);
    }

    [Test]
    public void InstallingWithoutDays_KeepsTheStock_AndMovesTheNextRestockAtOnce()
    {
        var company = Founded(0);

        company.Install("comms", "two");

        NextRestock(company).Should().Be(5);
        Market.Restock(company, 2).Should().BeFalse();
        company.Market.EntriesIn("").Should().Equal(Drawn(company, 1, 1));
    }

    // One wait over several restocks at both intervals, with the outfit saved and read before its stock is drawn, ends as
    // waiting day by day does, whether the installation is done before, on or between restocks, or as the wait ends.
    [Test]
    public void OneLongWait_EndsAsWaitingDayByDay([Values("one", "two")] string dish, [Values(2, 7, 8, 13, 30)] int done, [Values(30, 44)] int until)
    {
        var daily = Founded(done - 1);
        daily.Install("comms", dish);
        var restocks = new List<CalendarDate>();
        while (daily.Date.Day < until)
        {
            if (daily.Advance(1, Upkeep).Restock is { } restock)
                restocks.Add(restock);
            Market.Restock(daily, 2);
        }

        var company = Founded(done - 1);
        company.Install("comms", dish);
        var advance = company.Advance(until - 1, Upkeep);
        company = Reread(company);
        Market.Restock(company, 2);

        advance.Restock.Should().Be(restocks[0]);
        company.Market.Should().BeEquivalentTo(daily.Market, options => options.WithStrictOrdering());
        NextRestock(company).Should().Be(NextRestock(daily));
        restocks.Zip(restocks.Skip(1)).Should().OnlyContain(pair => pair.Second.Day - pair.First.Day <= 7, "no restock is skipped");
    }

    // 7 days, 4 with the large dish: restock 2 on day 5, restock 3 on day 9, and at 7 days again on day 15.
    [Test]
    public void TakingADishDown_KeepsTheStock_AndTheNextRestockIsNewAtTheLongerInterval()
    {
        var company = Founded(1);
        company.Fit("comms", "two");
        company.Advance(8, Upkeep);
        Market.Restock(company, 2);
        var drawn = company.Market.EntriesIn("").ToList();
        drawn.Should().Equal(Drawn(company, 3, 2));

        company.TakeDown("comms").Succeeded.Should().BeTrue();

        NextRestock(company).Should().Be(15);
        Market.Restock(company, 2).Should().BeFalse();
        company.Market.EntriesIn("").Should().Equal(drawn);
        company.Advance(6, Upkeep);
        Market.Restock(company, 2);
        company.Market.EntriesIn("").Should().Equal(Drawn(company, 4, 1));
    }

    // The restock of the day the dish is taken down on came before it, so it still has the dish's offers.
    [TestCase(9, 3, 2)]
    [TestCase(10, 3, 2)]
    public void ARestockWaitingToBeDrawn_KeepsTheOffersOfADishTakenDown(int day, int restock, int weapons)
    {
        var company = Founded(1);
        company.Fit("comms", "two");
        company.Advance(day - 1, Upkeep);
        company.TakeDown("comms");
        company = Reread(company);

        Market.Restock(company, 2).Should().BeTrue();

        company.Market.EntriesIn("").Should().Equal(Drawn(company, restock, weapons));
    }

    [Test]
    public void OneLongWait_AfterADishIsTakenDown_EndsAsWaitingDayByDay([Values(1, 5, 7, 12)] int day)
    {
        Company TakenDown()
        {
            var company = Founded(1);
            company.Fit("comms", "two");
            if (day > 1)
                company.Advance(day - 1, Upkeep);
            Market.Restock(company, 2);
            company.TakeDown("comms");
            return company;
        }

        var daily = TakenDown();
        for (var i = 0; i < 30; i++)
        {
            daily.Advance(1, Upkeep);
            Market.Restock(daily, 2);
        }

        var company = TakenDown();
        company.Advance(30, Upkeep);
        company = Reread(company);
        Market.Restock(company, 2);

        company.Market.Should().BeEquivalentTo(daily.Market, options => options.WithStrictOrdering());
    }

    [Test]
    public void AShorterSetting_LeavesARestockThatIsSooner()
    {
        var company = Founded(1);
        company.Advance(6, Upkeep);
        SettingFixtures.Catalog.Set(company.Settings, Market.RestockDaysSetting, "6");

        Market.Restock(company, 2).Should().BeFalse();

        NextRestock(company).Should().Be(8);
    }

    [Test]
    public void ShippedDishes_ShortenTheDefaultIntervalTo6And4Days()
    {
        var shipped = BaseFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "base.json"))).Catalog!;

        new OutfitBase(shipped).EntryIn("comms").Should().BeNull();
        new[] { "one", "two" }.Select(level => new OutfitBase(shipped, [new KeyValuePair<string, string>("comms", level)]))
            .Select(fitted => (fitted.RestockDays(7), string.Join(" ", fitted.AddedOffers.OrderBy(added => added.Key).Select(added => added.Value))))
            .Should().Equal((6, "1 1 1 1"), (4, "2 3 2 2"));
    }

    private static IReadOnlyList<StockEntry> Drawn(Company company, int restock, int slots) =>
        StockDraw.Offers(Market.Pools(), StockFixtures.Rules(units: slots, weapons: slots, modules: 1, pieces: 1), 2, company.ChassisPieces, company.FoundingSeed, restock);
}
