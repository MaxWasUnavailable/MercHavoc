using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Bases;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Economy;
using MercHavoc.Tests.Reputations;
using MercHavoc.Tests.Worlds;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Encounters;

public class EncounterTests
{
    private const string Dunes = "open-dunes";

    private static readonly World World = WorldFixtures.World();
    private static readonly ContractContent Contracts = ContractFixtures.Content();
    private static readonly EncounterRules Always = new(100, 100, 100, 3, 60);
    private static readonly StartingScenario Scenario = new("test", "Test", "", 1000, [new UnitSpec("Creaker", "mech", 1, [], []), new UnitSpec("Rattler", "mech", 1, [], [])], []);

    // An outfit in the contested dunes on day 10, on the road from there when given a contract.
    private sealed class Outfit
    {
        public Company Company = Company.Found(Scenario, BaseFixtures.Catalog, 5);
        public ContractBook Book = new(7, [], null, Reputation.New(ReputationFixtures.Rules), []);
        public Whereabouts Place = new(World.Sector(Dunes)!);
        public EncounterState State = EncounterState.None;

        public Outfit(string? contractMap = null)
        {
            Company.Advance(9, ContractFixtures.NoUpkeep);
            if (contractMap == null)
                return;
            var contract = ContractFixtures.Contract() with { Map = contractMap, Layout = null };
            Book = new ContractBook(7, [contract], null, Reputation.New(ReputationFixtures.Rules), []);
            Book.Accept(contract.Id);
            Place = new Whereabouts(World.Sector("canyons")!).Following(Book, World, new CalendarDate(9));
        }

        public EncounterSituation Situation => new(Company, Book, Place, State, World.Founding, Contracts, id => $"<{id}>");

        // Everything written and read again.
        public void Reopen()
        {
            var world = WorldDocument.Read(JsonConvert.SerializeObject(WorldDocument.From(Place, State)), World);
            world.Problem.Should().BeNull();
            (Place, State) = (world.Place, world.Encounters);
            Book = ContractsDocument.Read(JsonConvert.SerializeObject(ContractsDocument.From(Book)), ReputationFixtures.Rules).Book!;
            Company = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(Company)), BaseFixtures.Catalog).Company!;
        }

        public void Apply()
        {
            Book.Apply(State.Last!);
            Company.Apply(State.Last!, ContractFixtures.NoUpkeep);
        }
    }

    private static EncounterContent Content(EncounterRules rules, params EncounterEffect[] effects) => new(
    [
        new Encounter("one", "One", null, [EncounterMoment.Travel, EncounterMoment.Arrival, EncounterMoment.Waiting], 1, FactCondition.None,
            [new BriefingLine(FactCondition.None, "Here in {sector}."), new BriefingLine(FactCondition.None, "There in {sector}.")],
            [
                new EncounterChoice("Do it", FactCondition.None, [new EncounterOutcome(1, "Done.", effects), new EncounterOutcome(1, "Done twice.", effects)]),
                new EncounterChoice("Pay", FactCondition.None with { Ranges = new Dictionary<string, IntRange> { ["scrip"] = new(5000, 9000) } }, [new EncounterOutcome(1, "Paid.", [])])
            ])
    ], [new EncounterFlag("helped", "Helped", 20)], rules);

    // 2,000 a month for the two units.
    private static readonly UpkeepRates Dear = new(0, 1000, new Dictionary<string, int>());

    private static WaitingEncounter? Roll(EncounterContent content, Outfit outfit, UpkeepRates? upkeep = null) =>
        content.Roll(outfit.Company.FoundingSeed, outfit.Company.Date, outfit.Situation.Moment, outfit.State, () => outfit.Situation, upkeep ?? ContractFixtures.NoUpkeep);

    private static AnsweredEncounter Answer(Outfit outfit, params EncounterEffect[] effects)
    {
        var content = Content(Always, effects);
        return content.Answer(content.Begin(content.Encounters[0], outfit.Situation), outfit.Situation, 0);
    }

    private static EncounterChange? Resolve(Outfit outfit, EncounterEffect effect) => effect.Resolve(outfit.Situation, new SeededRandom(3));

    [Test]
    public void Roll_ComesUpAtItsChance_NotBeforeTheRest_AndTheSameOneOnlyLater()
    {
        var outfit = new Outfit();

        Roll(Content(EncounterRules.None), outfit).Should().BeNull();
        Roll(Content(Always), outfit)!.Day.Should().Be(new CalendarDate(10));
        outfit.State = outfit.State with { Met = new Dictionary<string, int> { ["other"] = 8 } };
        Roll(Content(Always), outfit).Should().BeNull("another came two days ago");
        outfit.State = outfit.State with { Met = new Dictionary<string, int> { ["one"] = 7 } };
        Roll(Content(Always), outfit).Should().BeNull("it came three days ago itself");
        Roll(Content(Always with { Again = 3 }), outfit).Should().NotBeNull();
    }

    [Test]
    public void Encounter_IsTheSameAfterReopeningAtEveryStep_AndCountsOnce()
    {
        EncounterEffect[] effects =
        [
            new DaysEffect(1), new ScripEffect(500), new StandingEffect("militia", 4), new DamageEffect(0.15), new StockEffect("gun", false, 2),
            new StockEffect("mech", true, 1), new OfferEffect("militia"), new FrontEffect(true), new FlagEffect("helped", true)
        ];
        var content = Content(Always, effects);
        var states = new[] { false, true }.Select(reopens =>
        {
            var outfit = new Outfit();
            var rolled = Roll(content, outfit);
            Reopen();
            Roll(content, outfit).Should().Be(rolled);
            outfit.State = outfit.State with { Waiting = rolled };
            Reopen();
            outfit.State.WaitingOn(outfit.Company.Date).Should().Be(rolled);
            var answered = content.Answer(outfit.State.Waiting!, outfit.Situation, 0);
            (outfit.State, outfit.Place) = (outfit.State.With(answered), outfit.Place.With(answered));
            Reopen();
            outfit.Book.Apply(outfit.State.Last!).Should().BeTrue();
            Reopen();
            outfit.Apply();
            Reopen();
            outfit.Apply();
            return JsonConvert.SerializeObject(new object[] { WorldDocument.From(outfit.Place, outfit.State), ContractsDocument.From(outfit.Book), CompanyDocument.From(outfit.Company) });

            void Reopen()
            {
                if (reopens)
                    outfit.Reopen();
            }
        }).ToList();

        states[1].Should().Be(states[0]);
        var last = new Outfit { State = new Outfit().State.With(Answer(new Outfit(), effects)) };
        last.Apply();
        last.Company.Should().Match<Company>(c => c.Date.Day == 11 && c.Funds == 1500 && c.Stock.Count("gun") == 2 && c.Units.Count(u => u.Condition < 1) == 1);
        last.Book.Reputation.StandingWith("militia").Should().Be(4);
        last.State.WaitingOn(last.Company.Date).Should().BeNull();
    }

    [Test]
    public void View_ShowsOnlyTheChoicesOnOffer_AndNoOtherCanBeMade()
    {
        var outfit = new Outfit();
        var content = Content(Always);
        var waiting = content.Begin(content.Encounters[0], outfit.Situation);

        var view = content.View(waiting, outfit.Situation)!;

        view.Text.Should().EndWith("in Open Dunes.");
        view.Choices.Should().Equal(new EncounterOption(0, "Do it"));
        FluentActions.Invoking(() => content.Answer(waiting, outfit.Situation, 1)).Should().Throw<ArgumentException>();
        content.View(waiting with { Id = "gone" }, outfit.Situation).Should().BeNull();
    }

    [Test]
    public void Effects_KeepToTheirBounds()
    {
        var outfit = new Outfit();
        outfit.Book.Reputation.SetStanding("militia", 1000);
        var cap = outfit.Book.Reputation.StandingWith("militia");
        outfit.Book.Reputation.SetStanding("militia", cap - 1);

        Resolve(outfit, new ScripEffect(-2000))!.Amount.Should().Be(-1000);
        Resolve(outfit, new StandingEffect("militia", 4))!.Amount.Should().Be(1);
        Resolve(outfit, new RepairEffect(0.2)).Should().BeNull("nothing is damaged");
        outfit.Company.RecordHull(1, 0.5);
        outfit.Company.RecordHull(2, 0.9);
        Resolve(outfit, new RepairEffect(0.2))!.Should().Match<EncounterChange>(c => c.Unit == 1 && Math.Abs(c.Hull - 0.7) < 0.001);
        Resolve(outfit, new RepairEffect(0.5))!.Hull.Should().Be(1);
        outfit.Company.RecordHull(2, 0.3);
        Resolve(outfit, new DamageEffect(0.5))!.Should().Match<EncounterChange>(c => c.Unit == 1 && c.Hull == DamageEffect.Least);
        outfit.Company.RecordHull(1, 0.4);
        Resolve(outfit, new DamageEffect(0.5)).Should().BeNull("no unit has more than the least");
        Resolve(outfit, new FrontEffect(false))!.Should().Match<EncounterChange>(c => c.Id == Dunes && c.Side == "hive" && c.Amount == 1);
        outfit.Place = new Whereabouts(World.Start);
        Resolve(outfit, new FrontEffect(true)).Should().BeNull("nobody attacks the canyons");
    }

    [Test]
    public void Changes_ReadAsWhatTheyAreForTheOutfit()
    {
        var outfit = new Outfit();
        outfit.Company.RecordHull(1, 0.5);

        Resolve(outfit, new ScripEffect(500))!.Tone.Should().Be(StatusTone.Good);
        Resolve(outfit, new ScripEffect(-500))!.Tone.Should().Be(StatusTone.Alert);
        Resolve(outfit, new StandingEffect("militia", -4))!.Tone.Should().Be(StatusTone.Alert);
        Resolve(outfit, new RepairEffect(0.2))!.Tone.Should().Be(StatusTone.Good);
        Resolve(outfit, new DamageEffect(0.2))!.Tone.Should().Be(StatusTone.Alert);
        Resolve(outfit, new DaysEffect(1))!.Tone.Should().Be(StatusTone.Alert);
        Resolve(outfit, new StockEffect("mg", false, 2))!.Tone.Should().Be(StatusTone.Good);
        Resolve(outfit, new FrontEffect(true))!.Tone.Should().Be(StatusTone.Normal);
    }

    [Test]
    public void Days_DelayATripWhereItIs_AndPassAtOnceOffTheRoad()
    {
        // Two days from the canyons over the dunes, which the outfit has reached on day 10.
        var outfit = new Outfit("Crossing");
        var answered = Answer(outfit, new DaysEffect(2));
        (outfit.State, outfit.Place) = (outfit.State.With(answered), outfit.Place.With(answered));
        outfit.Apply();
        outfit.Reopen();

        outfit.Company.Date.Day.Should().Be(10);
        var journey = outfit.Place.Journey!;
        journey.Arrives.Day.Should().Be(13);
        journey.DaysInAll.Should().Be(4);
        new[] { 9, 10, 11, 12, 13, 14 }.Select(day => journey.Travelled(new CalendarDate(day))).Should().Equal(0, 1, 1, 1, 2, 2);
        new[] { 9, 10, 11, 12, 13, 14 }.Select(day => journey.DaysLeft(new CalendarDate(day))).Should().Equal(4, 3, 2, 1, 0, 0);
        new[] { 9, 10, 11, 12, 13, 14 }.Select(day => journey.DaysOut(new CalendarDate(day))).Should().Equal(0, 1, 2, 3, 4, 4);
        new[] { 9, 10, 11, 12, 13 }.Select(day => journey.Progress(new CalendarDate(day), 0.5)).Should().Equal(0.5, 1, 1, 1.5, 2);
        journey.DayAfter(1).Day.Should().Be(10);
        new[] { 10, 12, 13, 14 }.Select(day => outfit.Place.MomentOn(new CalendarDate(day)))
            .Should().Equal(EncounterMoment.Travel, EncounterMoment.Travel, EncounterMoment.Arrival, EncounterMoment.Waiting);
        Resolve(new Outfit(), new DaysEffect(2))!.Kind.Should().Be(EncounterChangeKind.Days);
    }

    [TestCase(1, "1 Extra Travel Day")]
    [TestCase(2, "2 Extra Travel Days")]
    public void Days_OnTheRoad_ReadAsExtraTravelDays(int days, string line) =>
        Resolve(new Outfit("Crossing"), new DaysEffect(days))!.Line.Should().Be(line);

    [Test]
    public void Water_HoldsOnlyOnALegOverIt()
    {
        var atSea = new Outfit("Crossing");
        atSea.Place = new Whereabouts(World.Sector("frozen-wastes")!).Following(atSea.Book, World, new CalendarDate(9));

        IsOnWater(atSea).Should().BeTrue();
        IsOnWater(new Outfit("Crossing")).Should().BeFalse("it is on the road");
        IsOnWater(new Outfit { Place = new Whereabouts(World.Sector("frozen-wastes")!) }).Should().BeFalse("it waits in a port");

        static bool IsOnWater(Outfit outfit)
        {
            var facts = outfit.Situation.Facts([]);
            Asks("yes").Matches(facts).Should().Be(!Asks("no").Matches(facts));
            return Asks("yes").Matches(facts);
        }

        static FactCondition Asks(string water) => FactCondition.None with { Values = new Dictionary<string, IReadOnlyList<string>> { ["water"] = [water] } };
    }

    [Test]
    public void Flags_LapseAfterTheirDays()
    {
        var content = Content(Always);
        var state = EncounterState.None.With(Answer(new Outfit(), new FlagEffect("helped", true)));

        state.FlagsOn(new CalendarDate(29), content.Flags).Should().Equal("helped");
        state.FlagsOn(new CalendarDate(30), content.Flags).Should().BeEmpty();
        state.With(Answer(new Outfit(), new FlagEffect("helped", false))).FlagsOn(new CalendarDate(10), content.Flags).Should().BeEmpty();
    }

    [Test]
    public void Front_CountsOnce_TellsTheNews_AndIsCountedAgainInAWarFoughtAgain()
    {
        var state = EncounterState.None.With(Answer(new Outfit(), new FrontEffect(true)));
        var book = new Outfit().Book;
        var dunes = World.Sector(Dunes)!;
        var untouched = War.New(World, 7);
        untouched.PassTo(new CalendarDate(10));
        var war = War.New(World, 7);

        var events = book.CountIn(war, state.Fronts);

        events.Should().ContainSingle(e => e.Kind == WarEventKind.Encounter && e.Day.Day == 10 && e.Sector == dunes);
        war.Of(dunes).Contest!.Front.Should().Be(untouched.Of(dunes).Contest!.Front + 1);
        var stored = WarDocument.Read(JsonConvert.SerializeObject(WarDocument.From(war, News.None())), World, 7).War;
        book.CountIn(stored, state.Fronts).Should().BeEmpty();
        var again = War.New(World, 7);
        again.PassTo(new CalendarDate(1));
        book.CountIn(again, state.Fronts);
        again.Of(dunes).Should().Be(war.Of(dunes));
    }

    [Test]
    public void Offer_WaitsForTheNextBoard_AndIsPostedOnce()
    {
        var book = new Outfit().Book;
        var rules = new BoardRules([new BoardRing(1, 1), new BoardRing(1)], 7);
        var generator = new ContractGenerator(Contracts, Contracts.Templates);
        book.Apply(Answer(new Outfit(), new OfferEffect("militia")));

        book.PostPromised(generator, rules, _ => 1).Should().BeFalse("there is no board");
        book.PostBoard(generator, rules, CalendarDate.First, _ => 1);
        book.PostPromised(generator, rules, _ => 1).Should().BeTrue();

        book.Board.Should().HaveCount(3).And.OnlyHaveUniqueItems(c => c.Id);
        book.Board[2].EmployerId.Should().Be("militia");
        book.PostPromised(generator, rules, _ => 1).Should().BeFalse();
    }

    [Test]
    public void Yard_OpensOnlyAfterTheTow()
    {
        var content = EncounterFileTests.Shipped().Content;
        var world = WorldFixtures.Shipped();
        var contracts = ContractFixtures.Shipped().Content!;
        var outfit = new Outfit();
        var yard = content.Find("hauler-yard")!;
        var trucks = content.Find("trucks-on-the-road")!;

        IsOpen().Should().BeFalse();
        foreach (var (choice, opens) in new[] { (0, true), (1, false), (2, false) })
        {
            outfit.State = EncounterState.None;
            outfit.State = outfit.State.With(content.Answer(content.Begin(trucks, Now()), Now(), choice));
            IsOpen().Should().Be(opens);
        }

        EncounterSituation Now() => outfit.Situation with { Place = new Whereabouts(world.Start), States = world.Founding, Contracts = contracts };
        bool IsOpen() => yard.When.Matches(Now().Facts(content.Flags));
    }

    [Test]
    public void DayByDay_BringsWhatWaitingAtOnceBrings([Values(1, 12, 45, 100)] int days, [Values(1000, 100000)] int funds)
    {
        var upkeep = new UpkeepRates(100, 500, new Dictionary<string, int>());
        var repair = new Core.Units.RepairRates(100, 3, 500, 2, 1, 1);
        var (once, daily) = (Damaged(), Damaged());

        var expected = once.Advance(days, upkeep);
        var passed = daily.AdvanceDaily(days, upkeep, () => false);

        passed.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
        (days < 12 || (passed.Completed.Count == 1 && passed.Installed.Count == 1 && passed.Restock != null)).Should().BeTrue();
        StockFixtures.Market().Restock(daily, 2).Should().Be(StockFixtures.Market().Restock(once, 2));
        JsonConvert.SerializeObject(CompanyDocument.From(daily)).Should().Be(JsonConvert.SerializeObject(CompanyDocument.From(once)));
        var (war, weekly) = (War.New(World, 7), War.New(World, 7));
        var events = war.PassTo(once.Date);
        Enumerable.Range(1, once.Date.Day).SelectMany(day => weekly.PassTo(new CalendarDate(day))).Should().Equal(events);

        Company Damaged()
        {
            var company = Company.Found(Scenario with { StartingFunds = funds }, BaseFixtures.Catalog, 5, StockFixtures.Settings(5));
            StockFixtures.Market().Restock(company, 2);
            company.RecordHull(1, 0.5);
            company.Repair(1, repair).Succeeded.Should().BeTrue();
            company.Install("artillery", "crane").Succeeded.Should().BeTrue();
            return company;
        }
    }

    [Test]
    public void DayByDay_StopsWhereItIsTold()
    {
        var company = new Outfit().Company;

        company.AdvanceDaily(7, ContractFixtures.NoUpkeep, () => company.Date.Day == 12).To.Day.Should().Be(12);
        company.Date.Day.Should().Be(12);
    }

    [Test]
    public void DayByDay_AsksAfterEveryDay_ButTheOneOfABankruptcy()
    {
        var company = new Outfit().Company;
        var asked = new List<int>();

        company.AdvanceDaily(2, Dear, Asks);
        company.AdvanceDaily(30, Dear, Asks).WentBankrupt.Should().BeTrue();

        asked.Should().Equal(Enumerable.Range(11, 20), "day 31 brings the upkeep");

        bool Asks()
        {
            asked.Add(company.Date.Day);
            return false;
        }
    }

    // The first upkeep falls due on day 31, and the funds of 1,000 don't cover it.
    [TestCase(28, 2, true)]
    [TestCase(29, 2, false)]
    [TestCase(29, 1, true)]
    [TestCase(30, 1, false)]
    [TestCase(30, 0, true)]
    public void Roll_LeavesOutWhatCouldCostTheDaysToAnUpkeepTheFundsDontCover(int today, int days, bool comesUp)
    {
        var outfit = new Outfit();
        outfit.Company.Advance(today - 10, Dear);
        EncounterEffect[] effects = days == 0 ? [] : [new DaysEffect(days)];

        (Roll(Content(Always, effects), outfit, Dear) != null).Should().Be(comesUp);
        Roll(Content(Always, effects), outfit).Should().NotBeNull("an upkeep that is covered is no reason");
    }

    [Test]
    public void Waiting_IsNoneOfAnotherDay_NorOnceTheOutfitHasEnded_OrTheContentLacksIt()
    {
        var outfit = new Outfit();
        var content = Content(Always);
        outfit.State = outfit.State with { Waiting = Roll(content, outfit) };

        content.WaitingFor(outfit.Company, outfit.State).Should().Be(outfit.State.Waiting).And.NotBeNull();
        new EncounterContent([], [], Always).WaitingFor(outfit.Company, outfit.State).Should().BeNull();
        var unsaved = outfit.State.Waiting! with { Day = new CalendarDate(11) };
        content.WaitingFor(outfit.Company, outfit.State with { Waiting = unsaved }).Should().BeNull("that day hasn't passed");
        outfit.Company.Retire();
        content.WaitingFor(outfit.Company, outfit.State).Should().BeNull();
    }
}
