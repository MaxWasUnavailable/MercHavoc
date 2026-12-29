using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Saves;
using MercHavoc.Tests.Economy;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Pilots;

public class HiringTests
{
    private static readonly PilotBook Book = PilotFixtures.Book;
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>(), 400);

    private static Company Outfit(int funds = 50000, long seed = 7, params PilotSkills[] pilots)
    {
        var company = PilotFixtures.Outfit(funds, seed, null, pilots);
        HiringList.Restock(company, Book, 2).Should().BeTrue();
        return company;
    }

    [Test]
    public void TheHiringList_IsTheSameForTheSameSeedAndRestock()
    {
        var company = Outfit();
        var first = company.Pilots.Hiring.Candidates.ToList();

        first.Should().HaveCount(3).And.OnlyHaveUniqueItems(candidate => candidate.Family);
        Outfit().Pilots.Hiring.Candidates.Should().Equal(first);
        Outfit(seed: 8).Pilots.Hiring.Candidates.Should().NotEqual(first);
    }

    [Test]
    public void AReload_ChangesNeitherTheHiringListNorTheHabitsOnOffer()
    {
        var company = Outfit();
        company.Hire(1, Book.Rules);

        var read = PilotFixtures.Reloaded(company);

        HiringList.Restock(read, Book, 8).Should().BeFalse("the list is this restock's, whatever the ceiling is by then");
        read.Pilots.Hiring.Candidates.Should().HaveCount(2).And.Equal(company.Pilots.Hiring.Candidates);
        read.Pilots.Pilots.Single().Profile.Should().Be(company.Pilots.Pilots.Single().Profile);
    }

    [Test]
    public void ANewRestock_BringsANewList()
    {
        var company = Outfit();
        var first = company.Pilots.Hiring.Candidates.ToList();
        company.Advance(7, Upkeep);
        StockFixtures.Market().Restock(company, 2);
        var reloaded = PilotFixtures.Reloaded(company);

        HiringList.Restock(company, Book, 2).Should().BeTrue();
        HiringList.Restock(reloaded, Book, 2).Should().BeTrue();

        company.Pilots.Hiring.RestockNumber.Should().Be(2);
        company.Pilots.Hiring.Candidates.Should().NotEqual(first).And.Equal(reloaded.Pilots.Hiring.Candidates);
    }

    [Test]
    public void Candidates_HaveOneToFourPoints_ByTheWeightsOfTheCeiling()
    {
        var points = Enumerable.Range(1, 300).Select(seed => Outfit(seed: seed)).SelectMany(company => company.Pilots.Hiring.Candidates)
            .GroupBy(candidate => candidate.Skills.Points).ToDictionary(group => group.Key, group => group.Count());

        points.Keys.Should().BeEquivalentTo([1, 2, 3], "nobody with 4 points is for hire at ceiling 2");
        points[1].Should().BeInRange(380, 520);
        Book.Rules.Hire.PointWeightsAt(8).Should().Equal(15, 35, 35, 15);
    }

    [Test]
    public void TheBase_AddsCandidates()
    {
        var dish = new BaseEntry("one", "Dish", 0, 0, 0, [new MarketOffersEffect(0, 0, 0, 0, 2)], "one");
        var company = PilotFixtures.Outfit(baseCatalog: new BaseCatalog([new BaseSection("comms", "Comms", BaseSectionKind.Levels, dish, [dish])]));

        HiringList.Restock(company, Book, 2);

        company.Pilots.Hiring.Candidates.Should().HaveCount(5);
    }

    [Test]
    public void Hire_ChargesTheFee_AndTheCandidateJoins()
    {
        var company = Outfit();
        var candidate = company.Pilots.Hiring.Candidates[0];
        var fee = new[] { 1000, 3000, 8000, 16000 }[candidate.Skills.Points - 1];

        var outcome = company.Hire(0, Book.Rules);

        outcome.Should().BeEquivalentTo(new { Fee = fee, Refusal = HireRefusal.None });
        company.Pilots.Pilots.Should().ContainSingle().Which.Profile.Should().Be(candidate);
        company.Pilots.Hiring.Candidates.Should().HaveCount(2).And.NotContain(candidate);
        company.Ledger.Entries[^1].Should().Be(new LedgerEntry(company.Date, LedgerEntryKind.Hiring, -fee, $"Hired {candidate.Name}"));
    }

    [Test]
    public void Hire_TakesFundsThatJustCoverTheFee_AndIsRefusedOneScripShort()
    {
        var fee = Book.Rules.FeeOf(Outfit().Pilots.Hiring.Candidates[0].Skills);
        var exact = Outfit(fee);
        var company = Outfit(fee - 1);

        exact.Hire(0, Book.Rules).Refusal.Should().Be(HireRefusal.None);
        exact.Funds.Should().Be(0);

        company.Hire(0, Book.Rules).Refusal.Should().Be(HireRefusal.InsufficientFunds);

        company.Pilots.Pilots.Should().BeEmpty();
        company.Pilots.Hiring.Candidates.Should().HaveCount(3);
        company.Invoking(c => c.Hire(3, Book.Rules)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Test]
    public void FoundingPilots_HaveTheScenariosSkills_AndAreTheSameForTheSameSeed()
    {
        var company = Outfit(pilots: [PilotFixtures.Founding, PilotSkills.Lowest]);

        company.Pilots.Pilots.Select(pilot => pilot.Skills).Should().Equal(PilotFixtures.Founding, PilotSkills.Lowest);
        company.Pilots.Pilots.Should().OnlyContain(pilot => Book.Habits.Find(pilot.Profile.Habit) != null);
        company.Pilots.Pilots.Select(pilot => pilot.Profile).Should().Equal(Outfit(pilots: [PilotFixtures.Founding, PilotSkills.Lowest]).Pilots.Pilots.Select(pilot => pilot.Profile));
        company.Pilots.Pilots.Select(pilot => pilot.Profile.Family).Concat(company.Pilots.Hiring.Candidates.Select(candidate => candidate.Family)).Should().OnlyHaveUniqueItems();
    }

    [Test]
    public void Wages_ArePartOfTheUpkeep_AndEndWithADismissal()
    {
        var company = Outfit(pilots: [PilotFixtures.Founding, PilotSkills.Lowest]);

        var due = company.NextUpkeep(Upkeep);
        due.Amount.Should().Be(1000 + 500 + 4 * 400);
        due.Breakdown.Should().Be("base 1,000 + 1 unit 500 + 2 pilots 1,600");

        company.Dismiss(2);

        company.NextUpkeep(Upkeep).Breakdown.Should().Be("base 1,000 + 1 unit 500 + 1 pilot 1,200");
        company.Pilots.Lost.Should().BeEmpty();
        company.Pilots.NextId.Should().Be(3, "ids aren't reused");
    }

    [Test]
    public void ACompanyWithPilots_IsSavedAndReadBack()
    {
        var company = Outfit(pilots: [PilotFixtures.Founding, PilotSkills.Lowest]);
        var flown = company.Pilots.Get(1);
        for (var i = 0; i < 4; i++)
            flown.RecordContract(true, Book.Rules);
        company.Improve(1, PilotSkill.Piloting).Should().Be(ImproveRefusal.None);
        company.Pilots.Lose(2, company.Date, "Creaker");

        var read = PilotFixtures.Reloaded(company);

        read.Pilots.Should().BeEquivalentTo(company.Pilots);
        read.Pilots.Get(1).Should().BeEquivalentTo(new { Skills = new PilotSkills(3, 2, 1), Contracts = 4, Progress = 1, SkillPoints = 0 });
        read.Pilots.Lost.Should().ContainSingle().Which.Unit.Should().Be("Creaker");
    }

    [Test]
    public void AnOutfitWithoutPilots_LoadsWithNone()
    {
        var company = PilotFixtures.Outfit();
        var json = JObject.FromObject(CompanyDocument.From(company));
        json.Should().NotContainKey(nameof(CompanyDocument.Pilots));

        var read = CompanyDocument.Read(json.ToString(), BaseFixtures.Catalog).Company!;

        read.Pilots.Pilots.Should().BeEmpty();
        HiringList.Restock(read, Book, 2).Should().BeTrue();
    }
}
