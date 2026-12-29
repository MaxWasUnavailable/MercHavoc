using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Bases;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Economy;
using MercHavoc.Tests.Reputations;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Worlds;

public class JourneyTests
{
    private const string Mech = "mech-guid";

    private static readonly World World = WorldFixtures.World();
    private static readonly CalendarDate Today = new(4);

    // Two days from the canyons, over the dunes.
    private static readonly Contract AtCrossing = ContractFixtures.Contract() with { Id = "c-far", Map = "Crossing", Layout = null };

    // Two units and 500 for each a month.
    private static readonly UpkeepRates Upkeep = new(0, 500, new Dictionary<string, int>());

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 1500, [new UnitSpec("Creaker", Mech, 1, [], []), new UnitSpec("Rattler", Mech, 1, [], [])], []);

    private static Sector Sector(string id) => World.Sector(id)!;

    private static ContractBook Accepted(Contract contract)
    {
        var book = new ContractBook(7, [contract], null, Reputation.New(ReputationFixtures.Rules), []);
        book.Accept(contract.Id);
        return book;
    }

    private static Journey Journey() => Core.Worlds.Journey.To(World, Sector("canyons"), AtCrossing, Today)!;

    private static Whereabouts Reopened(Whereabouts place) =>
        WorldDocument.Read(JsonConvert.SerializeObject(WorldDocument.From(place)), World).Place;

    [TestCase(4, 2, "canyons", false)]
    [TestCase(5, 1, "open-dunes", false)]
    [TestCase(6, 0, "fortress-pass", true)]
    [TestCase(9, 0, "fortress-pass", true)]
    public void Trip_IsAsFarAsTheCalendar(int day, int left, string sector, bool arrived)
    {
        var journey = Journey();

        journey.DaysLeft(new CalendarDate(day)).Should().Be(left);
        journey.SectorOn(new CalendarDate(day)).Id.Should().Be(sector);
        journey.HasArrived(new CalendarDate(day)).Should().Be(arrived);
        journey.Arrives.Should().Be(new CalendarDate(6));
    }

    [Test]
    public void Trip_HalfwayOverALongLeg_IsInTheSectorItCameFrom() =>
        World.Way(Sector("fortress-pass"), Sector("frozen-wastes")).SectorAt(1).Id.Should().Be("fortress-pass");

    [Test]
    public void Trip_IsOnTheWater_OnlyBetweenTheShores()
    {
        // Two days over water to the pass, then one over land to the dunes, where the contract is.
        var wastes = Sector("frozen-wastes");
        var trip = Core.Worlds.Journey.To(World, wastes, AtCrossing with { Map = "Dune Gateway" }, Today)!;

        OnWater(new Whereabouts(wastes, trip)).Should().Equal(false, true, false, false, false);
        OnWater(new Whereabouts(wastes, trip.DelayedBy(1, Today))).Should().Equal(false, false, true, false, false);
        OnWater(new Whereabouts(wastes, trip.DelayedBy(1, new CalendarDate(5)))).Should().Equal(false, true, true, false, false);
        OnWater(new Whereabouts(wastes)).Should().NotContain(true);

        IEnumerable<bool> OnWater(Whereabouts place) => Enumerable.Range(Today.Day, 5).Select(day => place.IsOnWater(new CalendarDate(day)));
    }

    [Test]
    public void Trip_WithinTheSector_HasArrivedAtOnce() =>
        Core.Worlds.Journey.To(World, Sector("fortress-pass"), AtCrossing, Today)!.HasArrived(Today).Should().BeTrue();

    [Test]
    public void Following_AnAcceptedContract_SetsOutOnce()
    {
        var book = Accepted(AtCrossing);

        var place = new Whereabouts(Sector("canyons")).Following(book, World, Today);

        place.Journey.Should().BeEquivalentTo(new { ContractId = "c-far", Departed = Today });
        place.Following(book, World, new CalendarDate(5)).Should().BeSameAs(place);
    }

    [TestCase(5, "open-dunes")]
    [TestCase(8, "fortress-pass")]
    public void Following_AContractGivenUp_StaysWhereItWasThatDay_HoweverLateItIsReadAgain(int day, string sector)
    {
        var book = Accepted(AtCrossing);
        var place = new Whereabouts(Sector("canyons")).Following(book, World, Today);
        book.GiveUp(new CalendarDate(day));

        place.Following(book, World, new CalendarDate(20)).Should().Be(new Whereabouts(Sector(sector)));
    }

    [Test]
    public void Document_KeepsTheTrip()
    {
        var place = new Whereabouts(Sector("canyons"), Journey());

        var read = Reopened(place);

        read.Base.Should().BeSameAs(place.Base);
        read.Journey!.DaysLeft(new CalendarDate(5)).Should().Be(1);
        read.Journey.Way.Points.Should().Equal(place.Journey!.Way.Points);
        Reopened(new Whereabouts(Sector("canyons"))).Journey.Should().BeNull();
    }

    [Test]
    public void Stop_WhenAJobIsDoneWhileAnotherUnitWaits()
    {
        Travel(waiting: true).Should().Be(TravelStop.JobDone);
        Travel(waiting: false).Should().Be(TravelStop.None);

        TravelStop Travel(bool waiting)
        {
            var company = Company.Found(Scenario, BaseFixtures.Catalog);
            if (waiting)
                company.RecordSections(2, [new SectionCondition("arm-left", 0.5, 1, [], [], [])]);
            company.Timeline.Schedule(new RepairJob(1, company.Date, company.Date.AddDays(1), []));
            var journey = Core.Worlds.Journey.To(World, Sector("canyons"), AtCrossing, company.Date)!;
            return journey.StopAfter(company.Advance(1, Upkeep), company);
        }
    }

    // The first upkeep of 1000 falls on day 31, the day of arrival.
    [TestCase(1500, false)]
    [TestCase(999, true)]
    public void Trip_ReopenedEveryDay_ChargesAnUpkeepOnItsDayOnce(int funds, bool bankrupt)
    {
        var company = Company.Found(Scenario with { StartingFunds = funds }, BaseFixtures.Catalog);
        company.Advance(28, Upkeep);
        var place = new Whereabouts(Sector("canyons")).Following(Accepted(AtCrossing), World, company.Date);
        var asked = company.BankruptingUpkeep(place.Journey!.DaysLeft(company.Date), Upkeep);
        var stops = new List<TravelStop>();

        while (stops.LastOrDefault() == TravelStop.None)
        {
            stops.Add(place.Journey!.StopAfter(company.Advance(1, Upkeep), company));
            company = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;
            place = Reopened(place);
        }

        stops.Should().Equal(TravelStop.None, bankrupt ? TravelStop.OutfitEnded : TravelStop.Arrived);
        (asked != null).Should().Be(bankrupt);
        company.Date.Should().Be(new CalendarDate(31));
        company.Ledger.Entries.Where(e => e.Kind == LedgerEntryKind.Upkeep).Should().ContainSingle().Which.Date.Should().Be(new CalendarDate(31));
        company.HasEnded.Should().Be(bankrupt);
    }

    // Three days to the dunes: a refit of one day, an installation of two and a restock every three.
    [TestCase(false)]
    [TestCase(true)]
    public void Trip_FinishesARefitAndAnInstallationAndRestocksTheMarketEachOnItsDay(bool reopenedEveryDay)
    {
        const string rocket = "rocket-guid";
        var market = StockFixtures.Market();
        var company = Company.Found(Scenario, BaseFixtures.Catalog, 7, StockFixtures.Settings(3));
        market.Restock(company, 2);
        company.AddStock(rocket, 1);
        company.Refit(1, UnitLoadout.Empty with { Weapons = [new WeaponFit(0, rocket)] }, new RefitRates(1, 0));
        company.Install("artillery", "crane");
        var contract = AtCrossing with { Map = "Dune Gateway" };
        var journey = Core.Worlds.Journey.To(World, Sector("frozen-wastes"), contract, company.Date)!;
        var place = new Whereabouts(Sector("frozen-wastes"), journey);
        var events = new List<string>();

        for (var day = 2; day <= 4; day++)
        {
            var passed = company.Advance(1, Upkeep);
            var restocked = market.Restock(company, 2);
            events.AddRange(passed.Completed.Select(job => $"day {day}: refit of unit {job.UnitId}"));
            events.AddRange(passed.Installed.Select(_ => $"day {day}: installation"));
            if (restocked)
                events.Add($"day {day}: restock {company.Market.RestockNumber}");
            if (!reopenedEveryDay)
                continue;
            company = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;
            place = Reopened(place);
        }

        events.Should().Equal("day 2: refit of unit 1", "day 3: installation", "day 4: restock 2");
        place.Journey!.HasArrived(company.Date).Should().BeTrue();
        company.Timeline.Jobs.Should().BeEmpty();
        company.Base.Installations.Should().BeEmpty();
    }

    // The war's first week step and the board's age of a week both come on day 8, on the way.
    [Test]
    public void Trip_ReopenedEveryDay_MovesTheWarOnceAndKeepsTheBoardUntilTheContractIsOver()
    {
        var other = AtCrossing with { Id = "c-other" };
        var book = new ContractBook(7, [AtCrossing, other], null, Reputation.New(ReputationFixtures.Rules), []);
        book.Accept(AtCrossing.Id);
        var war = WarDocument.Read(null, World, 3).War;
        var untouched = WarDocument.Read(null, World, 3).War;

        for (var day = 7; day <= 9; day++)
        {
            var today = new CalendarDate(day);
            war.PassTo(today);
            war.PassTo(today).Should().BeEmpty();
            war = WarDocument.Read(JsonConvert.SerializeObject(WarDocument.From(war, News.None())), World, 3).War;
            book.Expire(today, 7).Should().BeFalse();
        }

        untouched.PassTo(new CalendarDate(9));
        war.Sectors.Should().BeEquivalentTo(untouched.Sectors);
        war.Week.Should().Be(untouched.Week);
        book.Board.Should().Equal(other);
        book.GiveUp(new CalendarDate(9));
        book.Board.Should().BeEmpty();
    }
}
