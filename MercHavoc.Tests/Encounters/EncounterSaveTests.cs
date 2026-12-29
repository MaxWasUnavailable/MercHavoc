using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Bases;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Reputations;
using MercHavoc.Tests.Worlds;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Encounters;

/// <summary>The four documents of an outfit, written in the order the game writes them, with the game closed between two writes.</summary>
public class EncounterSaveTests
{
    private static readonly World World = WorldFixtures.World();
    private static readonly ContractContent Contracts = ContractFixtures.Content();

    private static readonly EncounterContent Content = new(
    [
        new Encounter("one", "One", null, [EncounterMoment.Travel, EncounterMoment.Arrival, EncounterMoment.Waiting], 1, FactCondition.None,
            [new BriefingLine(FactCondition.None, "Here."), new BriefingLine(FactCondition.None, "There.")],
            [
                new EncounterChoice("Do it", FactCondition.None,
                [
                    new EncounterOutcome(1, "Done.",
                    [
                        new DaysEffect(2), new ScripEffect(500), new StandingEffect("militia", 4), new DamageEffect(0.15), new StockEffect("gun", false, 2),
                        new StockEffect("mech", true, 1), new OfferEffect("militia"), new FrontEffect(true), new FlagEffect("helped", true)
                    ])
                ])
            ])
    ], [new EncounterFlag("helped", "Helped", null)], new EncounterRules(100, 100, 100, 3, 60));

    private sealed class Closed : Exception;

    // The slot's documents and what the game has loaded of them.
    private sealed class Game
    {
        private string _company, _contracts, _war, _world;
        private int _writesLeft = int.MaxValue;
        private Company _loadedCompany = null!;
        private ContractBook _book = null!;
        private War _loadedWar = null!;
        private Whereabouts _place = null!;
        private EncounterState _state = null!;

        public Game(bool onRoad)
        {
            var scenario = new StartingScenario("test", "Test", "", 1000, [new UnitSpec("Creaker", "mech", 1, [], [])], []);
            var company = Company.Found(scenario, BaseFixtures.Catalog, 5);
            company.Advance(9, ContractFixtures.NoUpkeep);
            var book = new ContractBook(7, [], null, Reputation.New(ReputationFixtures.Rules), []);
            var place = new Whereabouts(World.Sector("open-dunes")!);
            if (onRoad)
            {
                var contract = ContractFixtures.Contract() with { Map = "Crossing", Layout = null };
                book = new ContractBook(7, [contract], null, Reputation.New(ReputationFixtures.Rules), []);
                book.Accept(contract.Id);
                place = new Whereabouts(World.Sector("canyons")!).Following(book, World, new CalendarDate(9));
            }

            var war = War.New(World, 7);
            war.PassTo(company.Date);
            _company = JsonConvert.SerializeObject(CompanyDocument.From(company));
            _contracts = JsonConvert.SerializeObject(ContractsDocument.From(book));
            _war = JsonConvert.SerializeObject(WarDocument.From(war, News.None()));
            _world = JsonConvert.SerializeObject(WorldDocument.From(place));
            Load();
        }

        public string Documents => string.Join("\n", _company, _contracts, _war, _world);

        public WaitingEncounter? Waiting => Content.WaitingFor(_loadedCompany, _state);

        public void CloseAfter(int writes) => _writesLeft = writes;

        // Everything read again, as the main menu loads.
        public void Load()
        {
            _writesLeft = int.MaxValue;
            _loadedCompany = CompanyDocument.Read(_company, BaseFixtures.Catalog).Company!;
            _book = ContractsDocument.Read(_contracts, ReputationFixtures.Rules).Book!;
            _loadedWar = WarDocument.Read(_war, World, 7).War;
            var read = WorldDocument.Read(_world, World);
            (_place, _state) = (read.Place, read.Encounters with { Waiting = read.Encounters.WaitingOn(_loadedCompany.Date) });
        }

        private void Write(ref string document, object value)
        {
            var json = JsonConvert.SerializeObject(value);
            if (json == document)
                return;
            if (_writesLeft-- == 0)
                throw new Closed();
            document = json;
        }

        private void CatchUpWar()
        {
            _book.CountIn(_loadedWar, _state.Fronts);
            _loadedWar.PassTo(_loadedCompany.Date);
            Write(ref _war, WarDocument.From(_loadedWar, News.None()));
        }

        // OutfitContracts.Book().
        public void UseContracts()
        {
            _book.Reputation.Recover(_loadedCompany.Date);
            if (_state.Last != null)
                _book.Apply(_state.Last);
            Write(ref _contracts, ContractsDocument.From(_book));
            CatchUpWar();
            _place = _place.Following(_book, World, _loadedCompany.Date);
            Write(ref _world, WorldDocument.From(_place, _state));
            if (_state.Last != null && _loadedCompany.Apply(_state.Last, ContractFixtures.NoUpkeep))
            {
                Write(ref _company, CompanyDocument.From(_loadedCompany));
                CatchUpWar();
            }
        }

        public EncounterSituation Situation() => new(_loadedCompany, _book, _place, _state,
            _loadedWar.Sectors.ToDictionary(s => s.Sector.Id), Contracts, id => id);

        // ActiveOutfit.Pass for one day.
        public WaitingEncounter? PassADay()
        {
            WaitingEncounter? met = null;
            _loadedCompany.AdvanceDaily(1, ContractFixtures.NoUpkeep, () => (met = Content.Roll(_loadedCompany.FoundingSeed, _loadedCompany.Date,
                _place.MomentOn(_loadedCompany.Date), _state, () =>
                {
                    UseContracts();
                    return Situation();
                }, ContractFixtures.NoUpkeep)) != null);
            _state = _state with { Waiting = met };
            Write(ref _world, WorldDocument.From(_place, _state));
            UseContracts();
            Write(ref _company, CompanyDocument.From(_loadedCompany));
            return met;
        }

        // OutfitEncounters.Answer.
        public void Answer()
        {
            var answered = Content.Answer(_state.Waiting!, Situation(), 0);
            (_place, _state) = (_place.With(answered), _state.With(answered));
            Write(ref _world, WorldDocument.From(_place, _state));
            UseContracts();
        }
    }

    private static bool Run(Game game, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Closed)
        {
            return false;
        }
    }

    [Test]
    public void Roll_OfTheSameSeedAndDay_IsTheSameEveryTime()
    {
        var content = new EncounterContent([Content.Encounters[0], Content.Encounters[0] with { Id = "two" }], Content.Flags,
            new EncounterRules(50, 50, 50, 3, 60));
        var game = new Game(false);

        var first = Rolls();

        Rolls().Should().Equal(first);
        first.Select(rolled => rolled?.Id).Distinct().Should().BeEquivalentTo([null, "one", "two"]);

        List<WaitingEncounter?> Rolls() => Enumerable.Range(0, 40).Select(seed => content.Roll(seed, new CalendarDate(10), EncounterMoment.Waiting,
            EncounterState.None, game.Situation, ContractFixtures.NoUpkeep)).ToList();
    }

    [Test]
    public void ComingUp_ClosedAfterAnyWrite_RollsTheSameOne_AndWaits([Values] bool onRoad)
    {
        var whole = new Game(onRoad);
        var expected = whole.PassADay();
        expected.Should().NotBeNull();

        var writes = 0;
        for (;; writes++)
        {
            var game = new Game(onRoad);
            game.CloseAfter(writes);
            var finished = Run(game, () => game.PassADay());
            game.Load();
            if (game.Waiting == null)
                game.PassADay().Should().Be(expected, $"closed after {writes} write(s)");
            game.Waiting.Should().Be(expected);
            game.Documents.Should().Be(whole.Documents, $"closed after {writes} write(s)");
            if (finished)
                break;
        }

        writes.Should().BeGreaterThan(1);
    }

    [Test]
    public void Answering_ClosedAfterAnyWrite_CountsEveryEffectOnce([Values] bool onRoad)
    {
        Game Met()
        {
            var game = new Game(onRoad);
            game.PassADay().Should().NotBeNull();
            game.Load();
            return game;
        }

        var whole = Met();
        whole.Answer();
        whole.Load();
        whole.UseContracts();

        var writes = 0;
        for (;; writes++)
        {
            var game = Met();
            game.CloseAfter(writes);
            var finished = Run(game, game.Answer);
            game.Load();
            if (game.Waiting != null)
                game.Answer();
            game.UseContracts();
            game.Load();
            game.UseContracts();
            game.Documents.Should().Be(whole.Documents, $"closed after {writes} write(s)");
            if (finished)
                break;
        }

        writes.Should().BeGreaterThanOrEqualTo(onRoad ? 3 : 4);
    }
}
