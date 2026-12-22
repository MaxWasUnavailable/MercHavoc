using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Outfits;

public class CompanyTimelineTests
{
    private const string Mech = "mech-guid";
    private const string Car = "car-guid";
    private const string Gun = "gun-guid";

    // 1000 base + 1500 for the mech + 500 for the car = 3000 a month.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int> { [Mech] = 1500 });

    // Each unit carries a gun, so a refit to an empty loadout is a job.
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 7000,
        [new UnitSpec("Creaker", Mech, 1, [new WeaponFit(0, Gun)], []), new UnitSpec("Pothole", Car, 1, [new WeaponFit(0, Gun)], [])],
        []);

    // The mech's refit completes on day 20, the car's on day 31, the day the first upkeep falls due.
    private static Company WithTwoJobs()
    {
        var company = Company.Found(Scenario, BaseFixtures.Of(berths: 2));
        company.Refit(1, UnitLoadout.Empty, new RefitRates(19, 0));
        company.Refit(2, UnitLoadout.Empty, new RefitRates(30, 0));
        return company;
    }

    [Test]
    public void Upcoming_ListsJobCompletionsAndUpkeepInDateOrder_JobsFirstOnTheSameDay()
    {
        var company = WithTwoJobs();

        var upcoming = company.Upcoming(Upkeep);

        upcoming.Should().SatisfyRespectively(
            first => first.Should().BeOfType<JobCompletion>().Which.Job.UnitId.Should().Be(1),
            second => second.Should().BeOfType<JobCompletion>().Which.Job.UnitId.Should().Be(2),
            third => third.Should().BeOfType<UpkeepDue>().Which.Upkeep.Amount.Should().Be(3000));
        upcoming[0].Date.Should().Be(new CalendarDate(20));
        upcoming[2].Date.Should().Be(new CalendarDate(31));
    }

    [Test]
    public void Advance_CompletesJobsAndChargesUpkeepInDateOrder()
    {
        var company = WithTwoJobs();

        var advance = company.Advance(40, Upkeep);

        advance.To.Should().Be(new CalendarDate(41));
        advance.Completed.Should().SatisfyRespectively(
            first => first.Should().BeEquivalentTo(new { UnitId = 1, Completes = new CalendarDate(20) }),
            second => second.Should().BeEquivalentTo(new { UnitId = 2, Completes = new CalendarDate(31) }));
        advance.Charges.Should().ContainSingle().Which.Date.Should().Be(new CalendarDate(31));
        company.Timeline.Jobs.Should().BeEmpty();
        company.Timeline.JobOf(1).Should().BeNull();
    }

    [Test]
    public void Advance_ShortOfAJob_LeavesTheUnitInWork()
    {
        var company = WithTwoJobs();

        var advance = company.Advance(18, Upkeep);

        advance.Completed.Should().BeEmpty();
        company.Timeline.JobOf(1).Should().NotBeNull();
    }

    [Test]
    public void Advance_IntoBankruptcy_StopsThereWithLaterJobsLeftScheduled()
    {
        var company = Company.Found(Scenario with { StartingFunds = 2000 }, BaseFixtures.Catalog);
        company.Refit(1, UnitLoadout.Empty, new RefitRates(40, 0));

        var advance = company.Advance(60, Upkeep);

        advance.Should().BeEquivalentTo(new { To = new CalendarDate(31), WentBankrupt = true });
        advance.Completed.Should().BeEmpty();
        company.Timeline.Jobs.Should().ContainSingle();
    }

    [Test]
    public void WaitUntilNextEvent_StopsAtTheNextJobCompletion()
    {
        var company = WithTwoJobs();

        var advance = company.WaitUntilNextEvent(Upkeep);

        advance.To.Should().Be(new CalendarDate(20));
        advance.Completed.Should().ContainSingle().Which.UnitId.Should().Be(1);
        advance.Charges.Should().BeEmpty();
        company.Date.Should().Be(new CalendarDate(20));
    }

    [Test]
    public void WaitUntilNextEvent_ResolvesEverythingDueThatDay()
    {
        var company = WithTwoJobs();
        company.WaitUntilNextEvent(Upkeep);

        var advance = company.WaitUntilNextEvent(Upkeep);

        advance.To.Should().Be(new CalendarDate(31));
        advance.Completed.Should().ContainSingle().Which.UnitId.Should().Be(2);
        advance.Charges.Should().ContainSingle().Which.Amount.Should().Be(-3000);
    }

    [Test]
    public void WaitUntilNextEvent_WithoutJobs_StopsAtUpkeep()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.Advance(4, Upkeep);

        var advance = company.WaitUntilNextEvent(Upkeep);

        advance.To.Should().Be(new CalendarDate(31));
        advance.Charges.Should().ContainSingle();
        company.Funds.Should().Be(4000);
    }

    // 7000 Scrip covers the upkeep of 3000 on days 31 and 61, not on day 91.
    [Test]
    public void BankruptingUpkeep_IsTheFirstUpkeepOnTheWayTheFundsDontCover_AsAdvanceCharges()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var bankrupting = company.BankruptingUpkeep(90, Upkeep);

        bankrupting.Should().Be(new UpkeepForecast(new CalendarDate(91), 3000, "base 1,000 + 2 units 2,000", -2000));
        company.Advance(90, Upkeep).Should().BeEquivalentTo(new { To = new CalendarDate(91), WentBankrupt = true });
    }

    [Test]
    public void BankruptingUpkeep_WhenEveryUpkeepOnTheWayIsCovered_IsNull()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        company.BankruptingUpkeep(89, Upkeep).Should().BeNull();
    }

    [Test]
    public void BankruptingUpkeep_WhenAnUpkeepTakesExactlyTheFunds_IsNull()
    {
        var company = Company.Found(Scenario with { StartingFunds = 6000 }, BaseFixtures.Catalog);

        company.BankruptingUpkeep(60, Upkeep).Should().BeNull();
        company.Advance(60, Upkeep).WentBankrupt.Should().BeFalse();
    }

    [Test]
    public void DaysUntilNextEvent_CountsTheDaysWaitUntilNextEventLetsPass()
    {
        var company = WithTwoJobs();

        var days = company.DaysUntilNextEvent(Upkeep);

        days.Should().Be(19);
        company.WaitUntilNextEvent(Upkeep).To.Should().Be(company.Date).And.Be(new CalendarDate(1 + days));
    }
}
