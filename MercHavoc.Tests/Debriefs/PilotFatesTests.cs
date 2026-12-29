using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Pilots;
using MercHavoc.Tests.Reputations;
using MercHavoc.Tests.Squads;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Debriefs;

public class PilotFatesTests
{
    private const int Ann = 1;
    private const int Ben = 2;
    private const string Drop = "drop-guid";

    // Every unit is lost and every item kept, whatever the seed.
    private static readonly DebriefRules Rules = new(new LossRules(0, 0, 0.1, 1, 1), new SalvageRules(3, new Dictionary<string, int>(), 0.3, [], 1),
        new LootTables(new Dictionary<string, IReadOnlyList<LootEntry>> { ["Hound"] = [new LootEntry(new Salvage(SalvageKind.Item, Drop), 1)] }));

    private Company _company = null!;

    [SetUp]
    public void SetUp()
    {
        // The main unit 1 with the squadmates 2, flown by the first pilot, and 3, by the second.
        _company = SquadTests.Outfit();
        _company.AddPilot(PilotSkills.Lowest, PilotFixtures.Book);
        _company.AddPilot(PilotFixtures.Founding, PilotFixtures.Book);
    }

    // The shipped content with these chances of being killed.
    private static PilotBook Book(double completed, double failed) =>
        PilotFixtures.Book with { Rules = PilotFixtures.Book.Rules with { KilledInCompleted = completed, KilledInFailed = failed } };

    private static ContractRecord Record(ContractEnding ending = ContractEnding.Completed, string id = "c-1") =>
        new(id, "Raid", "militia", "Militia", ending, 0, 0, 3, CalendarDate.First);

    private static MissionOutcome Outcome(bool secondDestroyed = false, int? first = Ann, int? second = Ben) =>
        new(1, false, [new SquadmateOutcome(2, true, 0, 0, first), new SquadmateOutcome(3, secondDestroyed, 1, 1, second)], [new CoreKill("Hound")], 100);

    private Debrief Resolve(PilotBook book, ContractEnding ending = ContractEnding.Completed) => Debriefing.Resolve(_company, Record(ending), Outcome(), Rules, book);

    [TestCase(ContractEnding.Completed, PilotFateKind.BailedOut)]
    [TestCase(ContractEnding.UnitLost, PilotFateKind.Killed)]
    [TestCase(ContractEnding.ObjectiveFailed, PilotFateKind.Killed)]
    [TestCase(ContractEnding.TimeLimitExpired, PilotFateKind.Killed)]
    [TestCase(ContractEnding.Withdrawn, PilotFateKind.Killed)]
    public void ThePilotOfADestroyedUnit_RollsByTheChanceOfTheEnding(ContractEnding ending, PilotFateKind fate)
    {
        var debrief = Resolve(Book(completed: 0, failed: 1), ending);

        debrief.Pilots.Select(pilot => (pilot.PilotId, pilot.Unit, pilot.Fate)).Should().Equal((Ann, "#2 Unit", fate), (Ben, "#3 Unit", PilotFateKind.Returned));
        _company.Pilots.Lost.Should().HaveCount(fate == PilotFateKind.Killed ? 1 : 0);
        _company.Pilots.Get(Ben).Contracts.Should().Be(1);
    }

    [TestCase("follows-fire", ContractEnding.Completed, 0.2)]
    [TestCase("follows-fire", ContractEnding.Withdrawn, 0.4)]
    [TestCase("gets-out", ContractEnding.Completed, 0.1)]
    [TestCase("gets-out", ContractEnding.Withdrawn, 0.2)]
    public void TheShareKilled_IsTheContentsChance_HalvedForAPilotWhoGetsOut(string habit, ContractEnding ending, double share)
    {
        var pilot = _company.AddPilot(PilotSkills.Lowest, PilotFixtures.Book with { Habits = new HabitBook([PilotFixtures.Book.Habits.Find(habit)!]) });
        const int contracts = 4000;

        var killed = Enumerable.Range(0, contracts).Count(i =>
            Debriefing.PreviewPilots(_company, Record(ending, $"c-{i}"), Outcome(first: pilot.Id, second: null), PilotFixtures.Book).Single().Fate == PilotFateKind.Killed);

        ((double)killed / contracts).Should().BeApproximately(share, 0.03);
    }

    [Test]
    public void AKilledPilot_LeavesTheRosterTheSeatsAndTheWages_AndIsKeptWithContractsAndLastDay()
    {
        var upkeep = new UpkeepRates(0, 0, new Dictionary<string, int>(), 400);
        var name = _company.Pilots.Get(Ann).Name;
        _company.NextUpkeep(upkeep).Amount.Should().Be(1600);

        var debrief = Resolve(Book(1, 1));

        debrief.Pilots[0].Should().Be(new PilotFate(Ann, name, "#2 Unit", PilotFateKind.Killed));
        _company.Pilots.Pilots.Select(pilot => pilot.Id).Should().Equal(Ben);
        var lost = _company.Pilots.Lost.Should().ContainSingle().Subject;
        lost.Should().BeEquivalentTo(new { Date = CalendarDate.First, Unit = "#2 Unit" });
        lost.Pilot.Should().BeEquivalentTo(new { Name = name, Contracts = 1, SkillPoints = 0 });
        _company.Pilots.FindAny(Ann).Should().Be(lost.Pilot);
        _company.NextUpkeep(upkeep).Amount.Should().Be(1200);
        new Squad(1, [2, 3], new Dictionary<int, int> { [3] = Ann }).OnRoster(_company).Pilots.Should().BeEmpty();
        SquadSlots.Prefill(_company, 4, new Squad(1, [3], new Dictionary<int, int> { [3] = Ann })).PilotAt(1).Should().BeNull();
    }

    [Test]
    public void AUnitRecoveredAsAWreck_WasDestroyedAllTheSame()
    {
        var debrief = Debriefing.Resolve(_company, Record(), Outcome(), Rules with { Losses = Rules.Losses with { RecoveryChanceCompleted = 1 } }, Book(1, 1));

        debrief.Units[1].Fate.Should().Be(UnitFateKind.Recovered);
        debrief.Pilots[0].Fate.Should().Be(PilotFateKind.Killed);
    }

    [Test]
    public void ACompletedContract_EarnsASkillPoint_WhichIsSpentNowOrLater()
    {
        // The first pilot has 1 point and needs one contract, the second has 3 and needs as many.
        var debrief = Resolve(Book(0, 0));

        debrief.Pilots.Select(pilot => pilot.SkillPoint).Should().Equal(true, false);
        _company.Pilots.Get(Ann).SkillPoints.Should().Be(1);
        _company.Pilots.Get(Ben).Progress.Should().Be(1);

        Debriefing.Close(_company, []);
        var later = PilotFixtures.Reloaded(_company);
        later.Improve(Ann, PilotSkill.Piloting).Should().Be(ImproveRefusal.None);
        later.Pilots.Get(Ann).Should().BeEquivalentTo(new { Skills = new PilotSkills(1, 2, 1), SkillPoints = 0 });
    }

    [Test]
    public void AFailedContract_OrADeath_EarnsNoSkillPoint()
    {
        Debriefing.PreviewPilots(_company, Record(ContractEnding.Withdrawn), Outcome(), Book(0, 0)).Should().NotContain(pilot => pilot.SkillPoint);
        Debriefing.PreviewPilots(_company, Record(), Outcome(), Book(1, 1)).Should().NotContain(pilot => pilot.SkillPoint);
    }

    [Test]
    public void ThePilotsRolls_ChangeNoOther()
    {
        var chancy = Rules with { Losses = new LossRules(0.5, 0.5, 0.1, 0.5, 0.5) };

        foreach (var id in Enumerable.Range(0, 20).Select(i => $"c-{i}"))
        {
            var (with, without) = (PilotFixtures.Reloaded(_company), PilotFixtures.Reloaded(_company));
            var debrief = Debriefing.Resolve(with, Record(id: id), Outcome(secondDestroyed: true), chancy, PilotFixtures.Book);

            debrief.Pilots.Should().HaveCount(2);
            (debrief with { Pilots = [] }).Should().BeEquivalentTo(Debriefing.Resolve(without, Record(id: id), Outcome(secondDestroyed: true), chancy));
        }
    }

    [Test]
    public void ASquadWithoutPilots_HasNoFates()
    {
        Debriefing.Resolve(_company, Record(), Outcome(first: null, second: null), Rules, Book(1, 1)).Pilots.Should().BeEmpty();

        _company.Pilots.Pilots.Should().HaveCount(2).And.OnlyContain(pilot => pilot.Contracts == 0);
        JsonConvert.SerializeObject(DebriefDocument.From(_company.Debrief!)).Should().NotContain("Pilots");
    }

    [Test]
    public void AReload_NeitherRollsAgainNorLosesADeath()
    {
        var debrief = Resolve(Book(1, 1));

        var reloaded = PilotFixtures.Reloaded(_company);

        reloaded.Debrief!.Pilots.Should().Equal(debrief.Pilots);
        Debriefing.Resolve(reloaded, Record(), Outcome(), Rules, Book(0, 0)).Pilots.Should().Equal(debrief.Pilots);
        reloaded.Pilots.Lost.Should().ContainSingle();
        reloaded.Pilots.Get(Ben).Contracts.Should().Be(1);
    }

    // The game is closed on the end screen, before the contract is settled, or once it is and the company isn't saved.
    [TestCase(false)]
    [TestCase(true)]
    public void AGameClosedAfterTheMissionEnded_SettlesAsTheEndScreenShowed(bool settled)
    {
        var book = Accepted();
        book.Conclude(new MissionReport(ContractEnding.TimeLimitExpired, 0), Outcome(secondDestroyed: true));
        var shown = Debriefing.PreviewPilots(_company, book.Preview(book.Concluded!.Report, _company.Date), book.Concluded.Outcome, PilotFixtures.Book);
        if (settled)
            book.SettleConcluded(_company.Date);

        book = Restarted(book);
        var record = settled ? book.History.Single() : book.SettleConcluded(_company.Date);
        var debrief = Debriefing.Resolve(PilotFixtures.Reloaded(_company), record, book.OutcomeOf(record), Rules, PilotFixtures.Book);

        record.Ending.Should().Be(ContractEnding.TimeLimitExpired);
        debrief.Pilots.Should().Equal(shown).And.HaveCount(2);
        debrief.Units.Select(unit => unit.Fate).Should().Equal(UnitFateKind.Returned, UnitFateKind.Lost, UnitFateKind.Lost);
    }

    [Test]
    public void AGameClosedDuringTheMission_AbandonsTheContractWithoutTouchingThePilots()
    {
        var book = Restarted(Accepted());

        var record = book.SettleConcluded(_company.Date);
        var debrief = Debriefing.Resolve(_company, record, book.OutcomeOf(record), Rules, Book(1, 1));

        record.Ending.Should().Be(ContractEnding.Withdrawn);
        debrief.Pilots.Should().BeEmpty();
        _company.Pilots.Pilots.Should().HaveCount(2).And.OnlyContain(pilot => pilot.Contracts == 0);
    }

    [Test]
    public void TheNextContract_IsNotSettledByTheLastOnesConclusion()
    {
        var book = Accepted();
        book.Conclude(new MissionReport(ContractEnding.Completed, 0), Outcome());
        var first = book.SettleConcluded(_company.Date);
        var next = ContractFixtures.Contract() with { Id = "c-next" };
        book = new ContractBook(book.Seed, [next], null, book.Reputation, book.History, book.Concluded);
        book.Accept(next.Id);

        book = Restarted(book);

        book.SettleConcluded(_company.Date).Ending.Should().Be(ContractEnding.Withdrawn);
        book.OutcomeOf(first).Should().Be(MissionOutcome.Unknown);
    }

    [Test]
    public void APilotsRoll_IsTheirOwn_InWhateverOrderTheSquadIs()
    {
        // No habit changes a pilot's chance.
        var book = Book(0.5, 0.5) with { Habits = new HabitBook([]) };
        var bothWays = Enumerable.Range(0, 20).Select(i =>
        {
            var outcome = Outcome(secondDestroyed: true);
            var turned = outcome with { Squadmates = outcome.Squadmates.Reverse().ToList() };
            var record = Record(id: $"c-{i}");
            var fates = Debriefing.PreviewPilots(_company, record, outcome, book);
            Debriefing.PreviewPilots(_company, record, turned, book).Should().BeEquivalentTo(fates);
            return fates.Select(pilot => pilot.Fate).Distinct().Count();
        }).ToList();

        bothWays.Should().Contain(2, "two pilots of one contract don't share a roll");
    }

    private static ContractBook Accepted()
    {
        var contract = ContractFixtures.Contract();
        var book = new ContractBook(7, [contract], null, Reputation.New(ReputationFixtures.Rules), []);
        book.Accept(contract.Id);
        return book;
    }

    private static ContractBook Restarted(ContractBook book) =>
        ContractsDocument.Read(JsonConvert.SerializeObject(ContractsDocument.From(book)), ReputationFixtures.Rules).Book!;
}
