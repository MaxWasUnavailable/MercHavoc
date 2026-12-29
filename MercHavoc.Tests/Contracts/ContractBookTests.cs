using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Units;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Reputations;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Contracts;

public class ContractBookTests
{
    private static readonly ContractContent Content = ContractFixtures.Content();
    private static readonly ContractGenerator Generator = new(Content, Content.Templates);

    private static ContractBook BookWithAccepted(Contract contract)
    {
        var book = new ContractBook(7, [contract], null, Reputation.New(ReputationFixtures.Rules), []);
        book.Accept(contract.Id);
        return book;
    }

    // The book as it is read again from the document it is saved in.
    private static ContractBook Restarted(ContractBook saved) =>
        ContractsDocument.Read(JsonConvert.SerializeObject(ContractsDocument.From(saved)), ReputationFixtures.Rules).Book!;

    [Test]
    public void PostBoard_FillsAnEmptyBoardOnce()
    {
        var book = ContractBook.New(7, ReputationFixtures.Rules);

        book.PostBoard(Generator, Content.Board, CalendarDate.First, _ => 0).Should().BeTrue();
        var board = book.Board.ToList();
        book.PostBoard(Generator, Content.Board, CalendarDate.First, _ => 0).Should().BeFalse();

        board.Should().HaveCount(4).And.BeEquivalentTo(Generator.GenerateBoard(7, 4, book.Reputation), o => o.WithStrictOrdering());
        book.Board.Should().Equal(board);
    }

    [Test]
    public void Accept_TakesTheContractOffTheBoard()
    {
        var book = ContractBook.New(7, ReputationFixtures.Rules);
        book.PostBoard(Generator, Content.Board, CalendarDate.First, _ => 0);
        var chosen = book.Board[1];

        book.Accept(chosen.Id);

        book.Accepted.Should().Be(chosen);
        book.Board.Should().NotContain(chosen);
        book.Invoking(b => b.Accept(book.Board[0].Id)).Should().Throw<InvalidOperationException>();
    }

    [TestCase(1, 3)]
    [TestCase(2, 3)]
    [TestCase(3, 0)]
    public void LargestDuelOver_IsThatOfTheBoardsDuels_AboveTheSquadLimit(int squadLimit, int size)
    {
        Contract Posted(string id, string? type, int? squadmates) => ContractFixtures.Contract() with { Id = id, Type = type, MaxSquadmates = squadmates };
        var book = new ContractBook(7, [Posted("a", ContractTemplate.DuelType, 1), Posted("b", ContractTemplate.DuelType, 2), Posted("c", null, 3), Posted("d", null, null)],
            null, Reputation.New(ReputationFixtures.Rules), []);

        book.LargestDuelOver(squadLimit).Should().Be(size);
    }

    [Test]
    public void AttachForce_ReplacesTheForceOfABoardContract()
    {
        var book = ContractBook.New(7, ReputationFixtures.Rules);
        book.PostBoard(Generator, Content.Board, CalendarDate.First, _ => 0);
        var chosen = book.Board[1];
        var force = ForceFixtures.Force();

        var attached = book.AttachForce(chosen.Id, force);

        attached.Should().Be(chosen with { Force = force });
        book.Board[1].Should().Be(attached);
        book.AttachForce(chosen.Id, null).Force.Should().BeNull();
        book.Invoking(b => b.AttachForce("missing", null)).Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Replace_PutsAContractInPlaceOfABoardContract()
    {
        var book = ContractBook.New(7, ReputationFixtures.Rules);
        book.PostBoard(Generator, Content.Board, CalendarDate.First, _ => 0);
        var replacement = Generator.Generate(8, 1, book.Reputation)[0] with { Id = "new" };

        book.Replace(book.Board[1].Id, replacement);

        book.Board[1].Should().Be(replacement);
        replacement.Stakes.Should().Be(book.Reputation.StakesOf(replacement, false));
        book.Invoking(b => b.Replace(b.Board[0].Id, replacement)).Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Settle_Success_PaysWithBonusesRaisesStandingAndLetsTheDaysPass()
    {
        var company = ContractFixtures.Company();
        var book = BookWithAccepted(ContractFixtures.Contract());

        var record = book.Settle(new MissionReport(ContractEnding.Completed, 1), company.Date);
        var days = book.ApplyLastTo(company, ContractFixtures.NoUpkeep);

        record.Should().BeEquivalentTo(new { ContractId = "c-1", Ending = ContractEnding.Completed, Pay = 7500, Bonus = 500, StandingChange = 3, Days = 3 });
        book.History.Should().ContainSingle().Which.Should().Be(record);
        book.Reputation.StandingWith("militia").Should().Be(3);
        book.Accepted.Should().BeNull();
        book.Board.Should().BeEmpty();
        company.Ledger.Entries.Last().Should().BeEquivalentTo(new
        {
            Date = CalendarDate.First, Kind = LedgerEntryKind.Contract, Amount = 7500, Reference = "c-1"
        });
        days!.To.Should().Be(new CalendarDate(4));
        company.Date.Should().Be(new CalendarDate(4));
    }

    [TestCase(ContractEnding.UnitLost, "failed, unit lost")]
    [TestCase(ContractEnding.ObjectiveFailed, "failed, objective failed")]
    [TestCase(ContractEnding.TimeLimitExpired, "failed, time ran out")]
    [TestCase(ContractEnding.Withdrawn, "abandoned")]
    public void Settle_Failure_PaysNothingAndCostsStanding(ContractEnding ending, string outcome)
    {
        var company = ContractFixtures.Company();
        var book = BookWithAccepted(ContractFixtures.Contract(600));

        var record = book.Settle(new MissionReport(ending, 1), company.Date);
        book.ApplyLastTo(company, ContractFixtures.NoUpkeep);

        record.Should().BeEquivalentTo(new { Pay = 0, Bonus = 0, StandingChange = -2 });
        book.Reputation.StandingWith("militia").Should().Be(-2);
        company.Funds.Should().Be(10000);
        company.Ledger.Entries.Last().Should().BeEquivalentTo(new
        {
            Kind = LedgerEntryKind.Contract, Amount = 0, Reference = "c-1", Description = $"Contract 'Gateway raid' for Planetary Militia: {outcome}"
        });
        company.Date.Should().Be(new CalendarDate(4));
    }

    [TestCase(ContractEnding.Completed)]
    [TestCase(ContractEnding.ObjectiveFailed)]
    [TestCase(ContractEnding.Withdrawn)]
    public void Preview_IsTheRecordTheSettlementBooks_WithoutSettling(ContractEnding ending)
    {
        var book = BookWithAccepted(ContractFixtures.Contract());
        var report = new MissionReport(ending, 1);

        var preview = book.Preview(report, CalendarDate.First);

        book.Accepted.Should().NotBeNull();
        book.History.Should().BeEmpty();
        book.Reputation.StandingWith("militia").Should().Be(0);
        book.Settle(report, CalendarDate.First).Should().Be(preview);
    }

    [Test]
    public void ApplyLastTo_CompletesJobsDueDuringTheContract()
    {
        var company = ContractFixtures.Company();
        var unit = company.AddUnit("Creaker", "mech-guid");
        company.AddStock("gun-guid", 1);
        company.Refit(unit.Id, UnitLoadout.Empty with { Weapons = [new WeaponFit(0, "gun-guid")] }, new RefitRates(2, 0));
        var book = BookWithAccepted(ContractFixtures.Contract());
        book.Settle(new MissionReport(ContractEnding.Completed, 0), company.Date);

        var days = book.ApplyLastTo(company, ContractFixtures.NoUpkeep);

        days!.Completed.Should().ContainSingle().Which.UnitId.Should().Be(unit.Id);
        company.Timeline.Jobs.Should().BeEmpty();
    }

    [Test]
    public void ApplyLastTo_SkipsAContractTheCompanyAlreadyHas()
    {
        var company = ContractFixtures.Company();
        var book = BookWithAccepted(ContractFixtures.Contract());
        book.Settle(new MissionReport(ContractEnding.Completed, 0), company.Date);
        book.ApplyLastTo(company, ContractFixtures.NoUpkeep);
        var saved = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;

        book.ApplyLastTo(saved, ContractFixtures.NoUpkeep).Should().BeNull();

        saved.Should().BeEquivalentTo(new { Funds = 17000, Date = new CalendarDate(4) });
    }

    [Test]
    public void ApplyLastTo_CatchesUpACompanySavedBeforeTheSettlement()
    {
        var company = ContractFixtures.Company();
        var book = BookWithAccepted(ContractFixtures.Contract());
        book.Settle(new MissionReport(ContractEnding.Completed, 0), company.Date);

        book.ApplyLastTo(company, ContractFixtures.NoUpkeep).Should().NotBeNull();

        company.Should().BeEquivalentTo(new { Funds = 17000, Date = new CalendarDate(4) });
        ContractBook.New(1, ReputationFixtures.Rules).ApplyLastTo(company, ContractFixtures.NoUpkeep).Should().BeNull();
    }

    [Test]
    public void Settle_NextBoardUsesANewSeed()
    {
        var book = BookWithAccepted(ContractFixtures.Contract());

        book.Settle(new MissionReport(ContractEnding.Withdrawn, 0), CalendarDate.First);
        book.PostBoard(Generator, Content.Board, CalendarDate.First, _ => 0);

        book.Seed.Should().NotBe(7);
        book.Board.Should().BeEquivalentTo(Generator.GenerateBoard(book.Seed, 4, book.Reputation), o => o.WithStrictOrdering());
    }

    [Test]
    public void ClearBoard_MovesToTheNextBoardUnlessAContractIsAccepted()
    {
        var book = ContractBook.New(7, ReputationFixtures.Rules);
        book.PostBoard(Generator, Content.Board, CalendarDate.First, _ => 0);

        book.ClearBoard();

        book.Board.Should().BeEmpty();
        book.Seed.Should().NotBe(7);
        BookWithAccepted(ContractFixtures.Contract()).Invoking(b => b.ClearBoard()).Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Expire_ClearsABoardAWeekOld_AlsoAfterARestart()
    {
        var book = ContractBook.New(7, ReputationFixtures.Rules);
        book.PostBoard(Generator, Content.Board, new CalendarDate(3), _ => 0);
        var board = book.Board.ToList();
        var restarted = Restarted(book);

        foreach (var each in new[] { book, restarted })
        {
            each.Expire(new CalendarDate(9), 7).Should().BeFalse();
            each.Board.Should().BeEquivalentTo(board, o => o.WithStrictOrdering());
            each.Expire(new CalendarDate(10), 7).Should().BeTrue();
            each.Expire(new CalendarDate(10), 7).Should().BeFalse();
            each.PostBoard(Generator, Content.Board, new CalendarDate(10), _ => 0).Should().BeTrue();
            each.Posted.Should().Be(new CalendarDate(10));
        }

        book.Board.Should().NotBeEquivalentTo(board);
        restarted.Board.Should().BeEquivalentTo(book.Board, o => o.WithStrictOrdering());
    }

    [Test]
    public void Expire_LeavesABoardAContractIsAcceptedFrom()
    {
        var book = ContractBook.New(7, ReputationFixtures.Rules);
        book.PostBoard(Generator, Content.Board, CalendarDate.First, _ => 0);
        var accepted = book.Accept(book.Board[1].Id);

        book.Expire(new CalendarDate(30), 7).Should().BeFalse();

        book.Accepted.Should().Be(accepted);
        book.Board.Should().HaveCount(3);
    }

    [Test]
    public void Drop_TakesOffersOffTheBoard_NotTheAcceptedContract()
    {
        var offer = ContractFixtures.Contract();
        var book = new ContractBook(7, [offer with { Id = "a" }, offer with { Id = "b", Map = "Lost" }, offer with { Id = "c", Map = "Lost" }],
            null, Reputation.New(ReputationFixtures.Rules), []);
        book.Accept("b");

        book.Drop(c => c.Map == "Lost").Should().BeTrue();
        book.Drop(c => c.Map == "Lost").Should().BeFalse();

        book.Board.Select(c => c.Id).Should().Equal("a");
        book.Accepted!.Id.Should().Be("b");
    }

    [TestCase(ContractEnding.Completed, 3, 4)]
    [TestCase(ContractEnding.Withdrawn, -2, -3)]
    public void Settle_ChangesTheReputationOnce_AlsoAfterARestart(ContractEnding ending, int standing, int notoriety)
    {
        var book = Restarted(new ContractBook(7, [], ContractFixtures.Contract(), ReputationFixtures.Reputation(10), []));

        book.Settle(new MissionReport(ending, 0), CalendarDate.First);
        book = Restarted(book);
        book.ApplyLastTo(ContractFixtures.Company(), ContractFixtures.NoUpkeep).Should().NotBeNull();

        book.Reputation.Should().BeEquivalentTo(new { Notoriety = 10 + notoriety, Standings = new Dictionary<string, int> { ["militia"] = standing } });
        book.History.Should().ContainSingle().Which.Should().BeEquivalentTo(new { StandingChange = standing, NotorietyChange = notoriety });
        book.Invoking(b => b.Settle(new MissionReport(ending, 0), CalendarDate.First)).Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Launch_IsKeptUntilTheContractIsSettled()
    {
        var book = BookWithAccepted(ContractFixtures.Contract());
        Restarted(book).Launched.Should().BeFalse();

        book.Launch();

        Restarted(book).Launched.Should().BeTrue();
        book.Invoking(b => b.GiveUp(CalendarDate.First)).Should().Throw<InvalidOperationException>("its mission was launched");
        book.Settle(new MissionReport(ContractEnding.Withdrawn, 0), CalendarDate.First);
        Restarted(book).Launched.Should().BeFalse();
    }

    [Test]
    public void GiveUp_IsAFailedContractWithoutItsWorkDays()
    {
        var contract = ContractFixtures.Contract();
        var failed = BookWithAccepted(contract).Preview(new MissionReport(ContractEnding.Withdrawn, 0), CalendarDate.First);
        var book = BookWithAccepted(contract);
        var company = ContractFixtures.Company();
        var funds = company.Funds;

        var record = book.GiveUp(company.Date);
        var days = Restarted(book).ApplyLastTo(company, ContractFixtures.NoUpkeep);

        record.Should().Be(failed with { Days = 0 });
        record.StandingChange.Should().BeNegative();
        days!.To.Should().Be(CalendarDate.First);
        company.Funds.Should().Be(funds);
        Restarted(book).ApplyLastTo(company, ContractFixtures.NoUpkeep).Should().BeNull("the ledger has it");
    }

    [Test]
    public void GivenUp_TellsAContractGivenUpFromOneAbandonedInItsMission()
    {
        var givenUp = BookWithAccepted(ContractFixtures.Contract());
        givenUp.GiveUp(CalendarDate.First);
        var abandoned = BookWithAccepted(ContractFixtures.Contract());
        abandoned.Launch();
        Restarted(abandoned).SettleConcluded(CalendarDate.First).GivenUp.Should().BeFalse();

        Restarted(givenUp).History.Single().GivenUp.Should().BeTrue();
    }

    [TestCase(ContractEnding.Completed, true)]
    [TestCase(ContractEnding.UnitLost, false)]
    [TestCase(null, false)]
    public void SettleConcluded_MovesTheFrontByHowTheMissionEnded(ContractEnding? ending, bool completed)
    {
        var book = BookWithAccepted(ContractFixtures.Contract());
        book.Launch();
        if (ending is { } known)
            book.Conclude(new MissionReport(known, 0), MissionOutcome.Unknown);

        var record = Restarted(book).SettleConcluded(CalendarDate.First,
            (contract, success) => success ? new FrontMove("open-dunes", contract.EmployerId, 1) : null);

        record.Ending.Should().Be(ending ?? ContractEnding.Withdrawn);
        record.Front.Should().Be(completed ? new FrontMove("open-dunes", record.EmployerId, 1) : null);
    }

    [Test]
    public void Brief_WritesMissingBriefingsOnly()
    {
        var book = new ContractBook(7, [ContractFixtures.Contract() with { Id = "c-2" }, ContractFixtures.Contract() with { Id = "c-3", Briefing = "Kept." }],
            null, Reputation.New(ReputationFixtures.Rules), []);
        book.Accept("c-3");

        book.Brief(c => $"Briefing of {c.Id}.").Should().BeTrue();

        book.Board.Single().Briefing.Should().Be("Briefing of c-2.");
        book.Accepted!.Briefing.Should().Be("Kept.");
        book.Brief(_ => "Again.").Should().BeFalse();
        ContractBook.New(1, ReputationFixtures.Rules).Brief(_ => null).Should().BeFalse();
    }

    [Test]
    public void Contract_FailureConditionsIncludeTheTimeLimitOnlyWhenSet()
    {
        ContractFixtures.Contract().FailureConditions().Should().NotContain(ContractEnding.TimeLimitExpired)
            .And.Contain([ContractEnding.UnitLost, ContractEnding.ObjectiveFailed, ContractEnding.Withdrawn]);
        ContractFixtures.Contract(600).FailureConditions().Should().Contain(ContractEnding.TimeLimitExpired);
    }
}
